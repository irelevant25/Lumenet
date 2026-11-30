using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text.Json;

namespace DmxBox.Server.Guard;

/// <summary>
/// The guard a desk program can have beside it, in a process of its own (the same program started with
/// <see cref="Argument"/>): it starts the desk program again when it stops in a crash (an exit code other
/// than 0; on a Raspberry Pi systemd does that, see linux/lumenet.service), and asks it every second
/// whether it answers (/api/alive). A desk program that does not answer for <see cref="GuardWatch.Patience"/>
/// gets a countdown of <see cref="GuardWatch.Countdown"/>, after which the guard ends it and it starts again;
/// the page on the PC shows the countdown and moves it (Keep waiting, Restart now) through the guard's own
/// small server on 127.0.0.1, with a token only the desk's pages learn (see <see cref="GuardInfo"/>).
/// </summary>
internal static class DeskGuard
{
    /// <summary>The argument that starts the program as the guard.</summary>
    public const string Argument = "--guard";

    // At most this many restarts in this time: a desk program that crashes as it starts is not started for ever.
    private const int MaxRestarts = 3;
    private static readonly TimeSpan RestartWindow = TimeSpan.FromMinutes(2);

    private static readonly TimeSpan Every = TimeSpan.FromSeconds(1);
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>True when the program was started as the guard.</summary>
    /// <param name="args">The command line.</param>
    public static bool IsGuard(string[] args)
    {
        return args.Any(arg => string.Equals(arg, Argument, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Starts a guard beside the desk program that runs now, with the same program file, and gives
    /// <paramref name="info"/> its port.
    /// </summary>
    /// <param name="info">The guard as the desk program knows it: its token, and the port once it runs.</param>
    /// <param name="deskAddress">Where the desk program answers, "http://localhost:5080".</param>
    /// <param name="deskArgs">The desk program's command line, to start it again with.</param>
    /// <param name="restartsDesk">True when the guard starts the desk program again itself (Lumenet.exe); false where systemd does.</param>
    /// <param name="folder">Where the guard keeps its few files: the restarts, and its log.</param>
    /// <param name="log">Where a guard that cannot start is told about.</param>
    /// <returns>True if the guard started.</returns>
    public static bool Start(GuardInfo info, string deskAddress, string[] deskArgs, bool restartsDesk, string folder, ILogger log)
    {
        string? program = Environment.ProcessPath;
        if (program is null || Path.GetFileNameWithoutExtension(program).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
            return false;   // started by "dotnet run": no program file to start again

        int port = FreePort();
        var start = new ProcessStartInfo(program)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        start.ArgumentList.Add(Argument);
        start.ArgumentList.Add($"--Guard:Pid={Environment.ProcessId}");
        start.ArgumentList.Add($"--Guard:Desk={deskAddress}");
        start.ArgumentList.Add($"--Guard:Port={port}");
        start.ArgumentList.Add($"--Guard:Token={info.Token}");
        start.ArgumentList.Add($"--Guard:RestartsDesk={restartsDesk}");
        start.ArgumentList.Add($"--Guard:Folder={folder}");
        start.ArgumentList.Add($"--Guard:Args={Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(deskArgs))}");
        try
        {
            using Process? guard = Process.Start(start);
            if (guard is null)
                return false;
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
        {
            log.LogWarning("The guard that restarts the desk program cannot start: {Reason}", e.Message);
            return false;
        }

        info.Port = port;
        log.LogInformation("A guard watches the desk program: it restarts it after a crash, and after it stops answering.");
        return true;
    }

    /// <summary>The guard itself, until the desk program it watches has ended (and was started again, after a crash).</summary>
    /// <param name="args">The command line the desk program gave it.</param>
    /// <returns>The exit code: always 0.</returns>
    public static int Run(string[] args)
    {
        IConfiguration settings = new ConfigurationBuilder().AddCommandLine([.. args.Where(arg => !IsGuard([arg]))]).Build();
        string logFile = Path.Combine(settings["Guard:Folder"] ?? AppContext.BaseDirectory, "guard.log");
        try
        {
            return Watch(settings, logFile);
        }
        catch (Exception e)
        {
            // whatever went wrong, the guard tells it and ends; the desk program runs on without it
            Note(logFile, $"The guard failed: {e}");
            return 0;
        }
    }

    // The guard itself, as Run says.
    private static int Watch(IConfiguration settings, string logFile)
    {
        int pid = settings.GetValue<int>("Guard:Pid");
        string desk = settings["Guard:Desk"] ?? "http://localhost:5080";
        int port = settings.GetValue<int>("Guard:Port");
        string token = settings["Guard:Token"] ?? "";
        bool restartsDesk = settings.GetValue("Guard:RestartsDesk", true);
        string folder = settings["Guard:Folder"] ?? AppContext.BaseDirectory;
        string[] deskArgs = ArgsOf(settings["Guard:Args"]);

        Process watched;
        try
        {
            watched = Process.GetProcessById(pid);

            // Its handle now, while it lives: without one, its exit code cannot be read once it ended.
            _ = watched.Handle;
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return 0;   // it ended before the guard began, or it cannot be watched
        }

        var clock = Stopwatch.StartNew();
        var watch = new GuardWatch();
        WebApplication api = Api(port, token, watch, () => clock.Elapsed);
        api.Start();

        using var http = new HttpClient { Timeout = Every };
        try
        {
            TimeSpan nextAsk = TimeSpan.Zero;
            while (!watched.WaitForExit(250))
            {
                TimeSpan now = clock.Elapsed;
                if (now >= nextAsk)
                {
                    nextAsk = now + Every;
                    if (Answers(http, desk))
                        watch.Answered();
                    else
                        watch.Silent(clock.Elapsed);
                }

                if (watch.TakeRestart(clock.Elapsed))
                {
                    Note(logFile, "The desk program did not answer: it is ended, to start again.");
                    try
                    {
                        watched.Kill();
                    }
                    catch (Exception e) when (e is InvalidOperationException or Win32Exception)
                    {
                        // it ended by itself just then
                    }
                }
            }
        }
        finally
        {
            api.StopAsync().GetAwaiter().GetResult();
        }

        int code;
        try
        {
            code = watched.ExitCode;
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception)
        {
            // How it ended cannot be told: rather not start it again after an Exit that was meant.
            Note(logFile, $"The desk program ended, and how cannot be read ({e.Message}): it is not started again.");
            return 0;
        }

        if (code == 0 || !restartsDesk)
            return 0;   // quit as it should be; or systemd starts it again

        // a restart asked for by hand always comes; one after a crash or a countdown that ran out, so many times only
        if (!watch.ByHand && !RestartAllowed(Path.Combine(folder, "guard-restarts.json")))
        {
            Note(logFile, $"The desk program stopped (exit code {code}) and is not started again: it stopped {MaxRestarts} times within {RestartWindow.TotalMinutes} minutes.");
            return 0;
        }

        Note(logFile, $"The desk program stopped (exit code {code}): it starts again.");
        // the guard runs the same program file as the desk program it watched
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        foreach (string arg in deskArgs.Where(arg => !arg.StartsWith("--Tray:OpenPage", StringComparison.OrdinalIgnoreCase)))
            start.ArgumentList.Add(arg);
        start.ArgumentList.Add("--Tray:OpenPage=false");   // the page that was open finds it again by itself
        try
        {
            Process.Start(start)?.Dispose();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
        {
            Note(logFile, $"The desk program could not be started again: {e.Message}");
        }

        return 0;
    }

    /// <summary>
    /// The guard's small server on 127.0.0.1: GET /guard says how the desk program is ("answering", "silent",
    /// "countdown" with the seconds left, "restarting"); POST /guard/wait (Keep waiting) and POST
    /// /guard/restart (Restart now) with the token. Pages on this PC only (localhost, 127.0.0.1) read it.
    /// </summary>
    /// <param name="port">Its port.</param>
    /// <param name="token">The token the POSTs need.</param>
    /// <param name="watch">What the guard knows of the desk program.</param>
    /// <param name="now">The guard's clock.</param>
    internal static WebApplication Api(int port, string token, GuardWatch watch, Func<TimeSpan> now)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = [] });
        builder.Configuration.Sources.Clear();   // none of the desk program's settings: they name its port
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel => kestrel.Listen(IPAddress.Loopback, port));
        WebApplication app = builder.Build();

        app.Use(async (context, next) =>
        {
            // the pages of the desk program on this PC may read it, whatever their port
            string origin = context.Request.Headers.Origin.ToString();
            if (Uri.TryCreate(origin, UriKind.Absolute, out Uri? from) && from.IsLoopback)
            {
                context.Response.Headers.AccessControlAllowOrigin = origin;
                context.Response.Headers.Vary = "Origin";
            }

            await next(context);
        });

        bool Allowed(HttpRequest request) =>
            CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(request.Query["token"].ToString()),
                System.Text.Encoding.UTF8.GetBytes(token));

        app.MapGet("/guard", () => Results.Json(watch.StateAt(now()), Json));
        app.MapPost("/guard/wait", (HttpRequest request) =>
        {
            if (!Allowed(request))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            watch.KeepWaiting();
            return Results.Json(watch.StateAt(now()), Json);
        });
        app.MapPost("/guard/restart", (HttpRequest request) =>
        {
            if (!Allowed(request))
                return Results.StatusCode(StatusCodes.Status403Forbidden);

            watch.RestartNow(now());
            return Results.Json(watch.StateAt(now()), Json);
        });
        return app;
    }

    // True when the desk program answers /api/alive within a second.
    private static bool Answers(HttpClient http, string desk)
    {
        try
        {
            using HttpResponseMessage answer = http.GetAsync(desk.TrimEnd('/') + "/api/alive").GetAwaiter().GetResult();
            return answer.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or OperationCanceledException)
        {
            return false;
        }
    }

    // A restart now is one more within the window: false once it would be one too many. Kept in a small file.
    private static bool RestartAllowed(string file)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        List<DateTimeOffset> recent = [];
        try
        {
            if (File.Exists(file))
                recent = JsonSerializer.Deserialize<List<DateTimeOffset>>(File.ReadAllText(file)) ?? [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            recent = [];
        }

        recent.RemoveAll(time => now - time > RestartWindow);
        if (recent.Count >= MaxRestarts)
            return false;

        recent.Add(now);
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(recent));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // no note: it may restart once more than it should
        }

        return true;
    }

    private static string[] ArgsOf(string? encoded)
    {
        try
        {
            return encoded is null ? [] : JsonSerializer.Deserialize<string[]>(Convert.FromBase64String(encoded)) ?? [];
        }
        catch (Exception e) when (e is FormatException or JsonException)
        {
            return [];
        }
    }

    private static void Note(string file, string line)
    {
        try
        {
            File.AppendAllText(file, $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // nowhere to tell it
        }
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}

/// <summary>
/// The guard as the desk program knows it: the token its POSTs need, made at the start, and its port once it
/// runs; /api/alive gives both to the pages of the desk program (on the PC they reach the guard).
/// </summary>
internal sealed class GuardInfo
{
    /// <summary>The guard's port; null while the desk program has none (run.cmd, a test desk).</summary>
    public int? Port { get; set; }

    /// <summary>The token of Keep waiting and Restart now.</summary>
    public string Token { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
}
