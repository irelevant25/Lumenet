namespace DmxBox.Tests.Api;

/// <summary>
/// A page that stops reading its connection (a tablet's tab in the background, a frozen browser) holds
/// up no other page: the hub sends to every page without waiting for one that does not read, and lets
/// such a page go after a while, so that what waits for it stays small (DeskHubLifetimeManager).
/// </summary>
public sealed class SlowPageTests
{
    [Fact]
    public async Task APageThatStopsReadingHoldsUpNoOtherPage()
    {
        await using TestServer server = await TestServer.StartAsync();
        await using HubClient asleep = await HubClient.ConnectAsync(server.HubAddress);   // greeted, and never read again
        await using HubClient ui = await server.ConnectAsync();

        // Notes of 150,000 characters go to every page: a few of them fill all that the connection of the
        // page asleep can hold on the way (SignalR's buffer, the server's and the system's).
        for (int round = 1; round <= 30; round++)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            await ui.InvokeAsync("SetNotes", $"{round} {new string('x', 150_000)}");
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"Call {round} took {watch.Elapsed.TotalSeconds:0.0} s.");
        }
    }

    [Fact]
    public async Task APageThatTakesInNothingIsLetGo()
    {
        await using TestServer server = await TestServer.StartAsync("--Hub:LetGoAfter=1");
        await using HubClient asleep = await HubClient.ConnectAsync(server.HubAddress);
        await using HubClient ui = await server.ConnectAsync();

        // More than the connection of the page asleep can hold on the way, so that its pings wait behind it.
        for (int round = 1; round <= 30; round++)
            await ui.InvokeAsync("SetNotes", $"{round} {new string('x', 150_000)}");

        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!LetGo(server) && watch.Elapsed < TimeSpan.FromSeconds(10))
            await Task.Delay(100);

        Assert.True(LetGo(server), "The page asleep was not let go.");
        await ui.InvokeAsync("SetNotes", "The page that reads goes on.");   // and is not let go itself
        Assert.Single(server.Log.Entries, entry => entry.Message.Contains("was let go", StringComparison.Ordinal));
    }

    private static bool LetGo(TestServer server)
    {
        return server.Log.Entries.Any(entry => entry.Message.StartsWith("A page took in nothing for 1 s and was let go", StringComparison.Ordinal));
    }
}
