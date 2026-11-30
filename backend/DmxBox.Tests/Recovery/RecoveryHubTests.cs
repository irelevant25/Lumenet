using System.Text.Json;

namespace DmxBox.Tests.Recovery;

/// <summary>
/// The start and the way back through the hub, with the whole desk program: the start options (set on the
/// PC, heard by its pages), Go to cue, and a show that stopped: a second desk program on the same folders
/// holds the output, every page sees the show waiting, and Continue brings it back for every page.
/// </summary>
public sealed class RecoveryHubTests : IDisposable
{
    private readonly DirectoryInfo _shared = Directory.CreateTempSubdirectory("lumenet-test-shared-");

    /// <summary>Deletes the folders the desk programs shared.</summary>
    public void Dispose()
    {
        try
        {
            _shared.Delete(recursive: true);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // A leftover folder in the temp directory is harmless. It must not fail a test.
        }
    }

    private string[] SharedFolders =>
    [
        $"--Projects:Folder={Path.Combine(_shared.FullName, "projects")}",
        $"--Autosave:File={Path.Combine(_shared.FullName, "data", "autosave.json")}",
    ];

    private string StateFile => Path.Combine(_shared.FullName, "data", ShowRecovery.FileName);

    private static object ChannelStep(int channel) => new { target = "channel", number = channel, value = 255, up = 0, wait = 0, down = 0 };

    // The next message of that name, passing over the others; within ten seconds.
    private static async Task<HubMessage> UntilAsync(HubClient ui, string name)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        while (true)
        {
            Task<HubMessage> next = ui.NextMessageAsync();
            if (await Task.WhenAny(next, Task.Delay(Timeout.Infinite, timeout.Token)) != next)
                throw new TimeoutException($"No {name} came.");

            HubMessage message = await next;
            if (message.Name == name)
                return message;
        }
    }

    [Fact]
    public async Task TheStartOptionsAreSetOnThePcAndItsPagesHearOfIt()
    {
        await using TestServer server = await TestServer.StartAsync(SharedFolders);
        await using HubClient ui = await server.ConnectAsync();
        await using HubClient other = await server.ConnectAsync();

        Assert.Equal("""{"openLastProject":true,"afterCrash":"ask","soundFade":1}""", (await ui.InvokeAsync("GetStartOptions")).GetRawText());
        string set = (await ui.InvokeAsync("SetStartOptions", new { openLastProject = false, afterCrash = "continue", soundFade = -1 })).GetRawText();
        Assert.Equal("""{"openLastProject":false,"afterCrash":"continue","soundFade":-1}""", set);
        Assert.Equal($"[{set}]", "[" + string.Join(",", (await UntilAsync(other, "StartOptionsChanged")).Arguments.Select(argument => argument.GetRawText())) + "]");
        await Assert.ThrowsAsync<HubCallException>(() => ui.InvokeAsync("SetStartOptions", new { openLastProject = true, afterCrash = "pray", soundFade = 1 }));
        Assert.Null((await ui.InvokeAsync("GetRecovery")).ValueKind is JsonValueKind.Null ? null : "an offer");
    }

    [Fact]
    public async Task GoToCueTakesTheStackLiveAtThatCueForEveryPage()
    {
        await using TestServer server = await TestServer.StartAsync(SharedFolders);
        await using HubClient ui = await server.ConnectAsync();
        await using HubClient other = await server.ConnectAsync();
        await ui.InvokeAsync("AddStackStep", ChannelStep(1));
        int second = (await ui.InvokeAsync("AddStackStep", ChannelStep(2))).GetInt32();

        await ui.InvokeAsync("StackGoTo", second);
        JsonElement desk = (await UntilAsync(other, "DeskChanged")).Arguments[0];
        Assert.Equal(0, desk.GetProperty("channels")[0].GetInt32());
        JsonElement stack = (await ui.InvokeAsync("GetPlayback")).GetProperty("stack");
        Assert.True(stack.GetProperty("live").GetBoolean());
        Assert.Equal(second, stack.GetProperty("currentId").GetInt32());
    }

    [Fact]
    public async Task AShowThatStoppedWaitsWithTheOutputHeldAndContinuesForEveryPage()
    {
        string kept;
        await using (TestServer first = await TestServer.StartAsync(SharedFolders))
        {
            await using HubClient ui = await first.ConnectAsync();
            await ui.InvokeAsync("AddStackStep", ChannelStep(1));
            await ui.InvokeAsync("AddStackStep", ChannelStep(2));
            await ui.InvokeAsync("SaveProject", "Show");
            await ui.InvokeAsync("SetStackLive", true);
            await ui.InvokeAsync("StackPlay");
            await Wait.UntilAsync(() => File.Exists(StateFile) && File.ReadAllText(StateFile).Contains("\"current\":\"2.0\"", StringComparison.Ordinal), "The show was not kept at cue 2.0.");
            kept = File.ReadAllText(StateFile);
        }

        Assert.False(File.Exists(StateFile));   // quit as it should be: the kept show goes
        File.WriteAllText(StateFile, kept);    // as a crash would have left it

        await using TestServer second = await TestServer.StartAsync(SharedFolders);
        await using HubClient page = await second.ConnectAsync();
        await using HubClient other = await second.ConnectAsync();
        JsonElement offer = await page.InvokeAsync("GetRecovery");
        Assert.Equal(("Show", "2.0"), (offer.GetProperty("project").GetString(), offer.GetProperty("cue").GetString()));
        Assert.Equal("Show", (await page.InvokeAsync("Hello")).GetProperty("project").GetProperty("name").GetString());   // the last project opened at the start
        second.Box.PlugIn();
        for (int round = 0; !(await page.InvokeAsync("GetBoxes")).GetRawText().Contains("\"connected\":true", StringComparison.Ordinal); round++)
        {
            Assert.True(round < 500, "The box was not found.");
            await Task.Delay(10);
        }

        await Task.Delay(300);
        Assert.DoesNotContain("levels", second.Box.Calls);   // held: the box got nothing

        await page.InvokeAsync("ContinueShow");
        Assert.Equal(JsonValueKind.Null, (await UntilAsync(other, "RecoveryChanged")).Arguments[0].ValueKind);
        Assert.Equal(JsonValueKind.Null, (await page.InvokeAsync("GetRecovery")).ValueKind);
        JsonElement stack = (await page.InvokeAsync("GetPlayback")).GetProperty("stack");
        Assert.True(stack.GetProperty("live").GetBoolean());
        // the box had power all along (longer than since the show was kept): it gets the same look at once
        await Wait.UntilAsync(() => second.Box.Levels[1] == 255, "The box did not get the show back.");
    }
}
