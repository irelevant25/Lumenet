namespace DmxBox.Tests.Api;

/// <summary>
/// A page that stops reading its connection (a tablet's tab in the background, a frozen browser) holds
/// up no other page: the hub sends to every page without waiting for one that does not read (see the
/// mapping of the hub in Program.cs).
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
}
