using System.Collections.Concurrent;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Protocol;

namespace DmxBox.Server.Api;

/// <summary>
/// Hands the hub's messages to the pages without waiting for any of them, and lets a page go that takes
/// in nothing for a while.
/// </summary>
/// <remarks>
/// <para>
/// SignalR's own manager finishes a send to all pages only when every page has taken it in, and a page
/// may leave only 64 KB unread before its sends wait. So a page that stopped reading (a tablet's tab in the
/// background, a frozen browser) held up every call of every page that tells the others something, and
/// the playback of all of them: 9 s in a test.
/// </para>
/// <para>
/// Here a send hands its message to every page at once and returns: a page that does not read gets it in
/// turn, in order, once it reads. Every second each page is sent a ping behind what it has; a page whose
/// ping has waited longer than <see cref="LetGoAfter"/> is let go, so that what waits for it stays small
/// (at most that long of messages). The page connects again by itself and takes the whole desk anew. (In a
/// test the server closed a page that read nothing at all after about 9 s by itself; the watch is the bound
/// that holds in any case, also for a page that reads a trickle and falls ever further behind.)
/// </para>
/// </remarks>
internal sealed class DeskHubLifetimeManager : DefaultHubLifetimeManager<DeskHub>, IDisposable
{
    /// <summary>How long a page may take in nothing before it is let go, unless the setting "Hub:LetGoAfter" (in seconds) says otherwise.</summary>
    public static readonly TimeSpan DefaultLetGoAfter = TimeSpan.FromSeconds(10);

    private readonly ConcurrentDictionary<string, Page> _pages = new();
    private readonly ILogger<DeskHubLifetimeManager> _logger;
    private readonly CancellationTokenSource _stop = new();

    public DeskHubLifetimeManager(
        ILogger<DefaultHubLifetimeManager<DeskHub>> baseLogger, ILogger<DeskHubLifetimeManager> logger, IConfiguration settings)
        : base(baseLogger)
    {
        _logger = logger;
        LetGoAfter = TimeSpan.FromSeconds(Math.Max(1, settings.GetValue("Hub:LetGoAfter", DefaultLetGoAfter.TotalSeconds)));
        _ = WatchAsync(_stop.Token);
    }

    /// <summary>How long a page may take in nothing before it is let go.</summary>
    public TimeSpan LetGoAfter { get; }

    public override async Task OnConnectedAsync(HubConnectionContext connection)
    {
        _pages[connection.ConnectionId] = new Page(connection);
        await base.OnConnectedAsync(connection);
    }

    public override async Task OnDisconnectedAsync(HubConnectionContext connection)
    {
        _pages.TryRemove(connection.ConnectionId, out _);
        await base.OnDisconnectedAsync(connection);
    }

    public override Task SendAllAsync(string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendAllAsync(methodName, args, cancellationToken));
    }

    public override Task SendAllExceptAsync(
        string methodName, object?[] args, IReadOnlyList<string> excludedConnectionIds, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendAllExceptAsync(methodName, args, excludedConnectionIds, cancellationToken));
    }

    public override Task SendConnectionAsync(
        string connectionId, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendConnectionAsync(connectionId, methodName, args, cancellationToken));
    }

    public override Task SendConnectionsAsync(
        IReadOnlyList<string> connectionIds, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendConnectionsAsync(connectionIds, methodName, args, cancellationToken));
    }

    public override Task SendGroupAsync(string groupName, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendGroupAsync(groupName, methodName, args, cancellationToken));
    }

    public override Task SendGroupExceptAsync(
        string groupName, string methodName, object?[] args, IReadOnlyList<string> excludedConnectionIds,
        CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendGroupExceptAsync(groupName, methodName, args, excludedConnectionIds, cancellationToken));
    }

    public override Task SendGroupsAsync(
        IReadOnlyList<string> groupNames, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendGroupsAsync(groupNames, methodName, args, cancellationToken));
    }

    public override Task SendUserAsync(string userId, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendUserAsync(userId, methodName, args, cancellationToken));
    }

    public override Task SendUsersAsync(
        IReadOnlyList<string> userIds, string methodName, object?[] args, CancellationToken cancellationToken = default)
    {
        return Unwaited(base.SendUsersAsync(userIds, methodName, args, cancellationToken));
    }

    /// <summary>Stops the watch over the pages.</summary>
    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
    }

    // A send that waits for no page. The message is handed to every page already (SignalR writes to each in
    // turn, and to each in the order of the sends); what is left is a page that has not taken it in yet.
    private Task Unwaited(Task sending)
    {
        if (sending.IsCompleted)
            return sending;

        sending.ContinueWith(
            task => _logger.LogDebug(task.Exception, "A message could not be handed to a page."),
            CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        return Task.CompletedTask;
    }

    private async Task WatchAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                foreach (Page page in _pages.Values)
                    page.Check(LetGoAfter, _logger);
            }
        }
        catch (OperationCanceledException)
        {
            // the program stops
        }
    }

    // A page as the watch sees it: the ping sent to it last, until it has taken it in.
    private sealed class Page(HubConnectionContext connection)
    {
        private Task? _ping;
        private long _pingSent;
        private bool _letGo;

        public void Check(TimeSpan letGoAfter, ILogger logger)
        {
            long now = Environment.TickCount64;
            if (_ping is { IsCompleted: false })
            {
                if (!_letGo && now - _pingSent > letGoAfter.TotalMilliseconds)
                {
                    _letGo = true;
                    logger.LogInformation(
                        "A page took in nothing for {Seconds} s and was let go; it connects again once it reads.", letGoAfter.TotalSeconds);
                    connection.Abort();
                }

                return;
            }

            ValueTask write = connection.WriteAsync(PingMessage.Instance);
            if (write.IsCompletedSuccessfully)
            {
                write.GetAwaiter().GetResult();
                _ping = null;
            }
            else
            {
                _ping = write.AsTask();
            }

            _pingSent = now;
        }
    }
}
