using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using DmxBox.Server.Guard;
using Microsoft.AspNetCore.Builder;

namespace DmxBox.Tests.Guard;

/// <summary>
/// The guard of the desk program: its countdown (3 s of silence, then 7 s, Keep waiting +10 s, Restart now),
/// its small server on 127.0.0.1 with the token its keys need and the pages of this PC only, and the
/// desk program's /api/alive that it asks.
/// </summary>
public sealed class GuardTests
{
    private static TimeSpan At(double seconds) => TimeSpan.FromSeconds(seconds);

    [Fact]
    public void ThreeSecondsOfSilenceStartASevenSecondCountdownWhichTheDeskProgramEndsByAnswering()
    {
        var watch = new GuardWatch();
        Assert.Equal(new GuardState(GuardState.Answering, null), watch.StateAt(At(0)));

        watch.Silent(At(10));
        watch.Silent(At(12));
        Assert.Equal(GuardState.Silent, watch.StateAt(At(12)).State);
        watch.Silent(At(13));
        Assert.Equal(new GuardState(GuardState.Countdown, 7), watch.StateAt(At(13)));
        Assert.Equal(new GuardState(GuardState.Countdown, 4), watch.StateAt(At(16.5)));   // 3.5 s left: shown as 4
        Assert.False(watch.TakeRestart(At(19.9)));

        watch.Answered();   // it answers again: all is well
        Assert.Equal(new GuardState(GuardState.Answering, null), watch.StateAt(At(20)));
        Assert.False(watch.TakeRestart(At(30)));
    }

    [Fact]
    public void KeepWaitingAddsTenSecondsEveryTimeAndRestartNowIsDueAtOnce()
    {
        var watch = new GuardWatch();
        Assert.False(watch.KeepWaiting());       // nothing runs
        Assert.False(watch.RestartNow(At(0)));   // it answers

        watch.Silent(At(0));
        watch.Silent(At(3));
        Assert.True(watch.KeepWaiting());
        Assert.True(watch.KeepWaiting());
        Assert.Equal(new GuardState(GuardState.Countdown, 27), watch.StateAt(At(3)));
        Assert.False(watch.TakeRestart(At(29.9)));
        Assert.True(watch.TakeRestart(At(30)));
        Assert.False(watch.ByHand);              // the countdown ran out: it counts toward a crash loop
        Assert.Equal(new GuardState(GuardState.Restarting, null), watch.StateAt(At(30)));
        watch.Answered();                        // too late: it is being restarted
        Assert.Equal(GuardState.Restarting, watch.StateAt(At(31)).State);

        var other = new GuardWatch();
        other.Silent(At(0));
        Assert.True(other.RestartNow(At(1)));    // also before the countdown
        Assert.True(other.TakeRestart(At(1)));
        Assert.True(other.ByHand);               // asked for by hand: it always comes
        Assert.False(other.TakeRestart(At(2)));  // once
    }

    [Fact]
    public async Task TheGuardsServerSaysTheStateAndItsKeysNeedTheTokenAndOnlyThisPcsPagesReadIt()
    {
        int port = FreePort();
        var watch = new GuardWatch();
        TimeSpan now = At(0);
        await using WebApplication api = DeskGuard.Api(port, "secret", watch, () => now);
        await api.StartAsync();
        using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };

        Assert.Equal("""{"state":"answering","secondsLeft":null}""", await http.GetStringAsync("/guard"));

        watch.Silent(At(0));
        now = At(3);
        watch.Silent(now);
        Assert.Equal(HttpStatusCode.Forbidden, (await http.PostAsync("/guard/wait?token=guess", null)).StatusCode);
        using HttpResponseMessage waited = await http.PostAsync("/guard/wait?token=secret", null);
        Assert.Equal("""{"state":"countdown","secondsLeft":17}""", await waited.Content.ReadAsStringAsync());

        using var fromPage = new HttpRequestMessage(HttpMethod.Get, "/guard");
        fromPage.Headers.Add("Origin", "http://localhost:5080");
        using HttpResponseMessage read = await http.SendAsync(fromPage);
        Assert.Equal("http://localhost:5080", read.Headers.GetValues("Access-Control-Allow-Origin").Single());

        using var fromElsewhere = new HttpRequestMessage(HttpMethod.Get, "/guard");
        fromElsewhere.Headers.Add("Origin", "https://example.com");
        using HttpResponseMessage refused = await http.SendAsync(fromElsewhere);
        Assert.False(refused.Headers.Contains("Access-Control-Allow-Origin"));

        using HttpResponseMessage restart = await http.PostAsync("/guard/restart?token=secret", null);
        Assert.True(watch.TakeRestart(now));
        await api.StopAsync();
    }

    [Fact]
    public async Task TheDeskProgramSaysItIsAliveAndWhereItsGuardIs()
    {
        await using TestServer server = await TestServer.StartAsync();
        using var http = new HttpClient { BaseAddress = server.Address };
        using HttpResponseMessage answer = await http.GetAsync("/api/alive");
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal("""{"alive":true,"guard":null}""", await answer.Content.ReadAsStringAsync());
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
