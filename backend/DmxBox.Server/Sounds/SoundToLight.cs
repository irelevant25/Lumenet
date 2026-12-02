using System.Diagnostics;
using Microsoft.AspNetCore.SignalR;

namespace DmxBox.Server.Sounds;

/// <summary>What a sound input (or output) of the console's Sound to light controls hears now, for the pages.</summary>
/// <param name="Input">
/// The input as the console names it: empty for the PC's default recording device; an output as "output:"
/// and its name, "output:" alone for the PC's default output.
/// </param>
/// <param name="Name">The name the PC gives it, "Microphone (Realtek(R) Audio)"; empty while it is not there.</param>
/// <param name="On">True while its beats and its tempo play the desk: pressing its Sound to light switches it.</param>
/// <param name="State"><see cref="SoundToLight.Listening"/>, <see cref="SoundToLight.Missing"/> or <see cref="SoundToLight.Failed"/>.</param>
/// <param name="Problem">Why it is not heard, in words; null while it is.</param>
/// <param name="Level">The loudness of the whole sound, 0 (-60 dBFS or less) to 1 (0 dBFS).</param>
/// <param name="Bass">The lows, 0 to 1, against the loudest band of the last seconds.</param>
/// <param name="Mid">The middles, the same way.</param>
/// <param name="Treble">The highs, the same way.</param>
/// <param name="Bands">
/// The sound from low to high in 32 bands (40 Hz to 16 kHz), each 0 to 1 against the loudest of them, for a
/// Sound to light that shows more bars; empty while it is not heard.
/// </param>
/// <param name="Beats">The beats heard since it was opened: a page lights its lamp when the count goes up.</param>
/// <param name="Bpm">The tempo heard, in beats per minute; null until the beats agree on one.</param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record SoundInputView(
    string Input,
    string Name,
    bool On,
    string State,
    string? Problem,
    double Level,
    double Bass,
    double Mid,
    double Treble,
    double[] Bands,
    long Beats,
    int? Bpm);

/// <summary>Sound to light now: the sound inputs that the console's Sound to light controls hear, in the order of the console.</summary>
/// <param name="Inputs">Each input once, also one that is not there.</param>
/// <remarks>Public only because <see cref="IDeskClient"/> has to be.</remarks>
public sealed record SoundToLightView(SoundInputView[] Inputs);

/// <summary>A sound input or output of the PC, for the settings of a Sound to light.</summary>
/// <param name="Name">Its name, as the PC gives it.</param>
/// <param name="Default">True for the PC's default recording device, or its default output.</param>
/// <param name="Output">True for an output: a Sound to light hears what the PC plays on it.</param>
/// <remarks>Public only because the hub has to be.</remarks>
public sealed record SoundInputChoice(string Name, bool Default, bool Output);

/// <summary>
/// Where sound to light goes: the pages, and the flashes of the buttons of the beat. The desk program's
/// goes through the hub and the page that presses the keys; the tests' writes it down.
/// </summary>
internal interface ISoundToLightOut
{
    /// <summary>What the inputs hear changed: every page gets it.</summary>
    void Changed(SoundToLightView view);

    /// <summary>The music set the tempo of the rate: every page gets it.</summary>
    void RateChanged(double bpm);

    /// <summary>A button of the beat flashes on the page that presses the keys.</summary>
    /// <returns>That page; null when there is no page on the PC.</returns>
    string? FlashDown(int control);

    /// <summary>The flash of a button is over, on the page that flashed it.</summary>
    void FlashUp(string page, int control);
}

/// <summary>
/// Sound to light: the desk hears the sound inputs that the console's Sound to light controls name (an
/// empty name is the PC's default recording device), or what the PC plays on the outputs they name (see
/// <see cref="SoundSource"/>), and those that effects follow (<see cref="Effect.Follows"/>), each once,
/// while the project has them.
/// It looks at the console four times a second, and tries an input that is not there, or failed, again
/// every two seconds.
/// <list type="bullet">
/// <item>Each input is heard by a <see cref="BeatTracker"/>: its bars, its beats and its tempo go to every
/// page (<see cref="SoundToLightView"/>), up to 15 times a second and at once on each beat; its level,
/// lows, middles, highs and beats go to the desk for the effects that follow it, as often as it hears.</item>
/// <item>While it is on, its beats flash the lit buttons of the beat that follow a Sound to light of it, on
/// every beat, every 2nd or every 4th: on the page that presses the keys, down on the beat and up a quarter
/// of a beat later.</item>
/// <item>Its tempo sets the rate's while RATE is lit, when it changes and on every 4th beat (so that a RATE
/// lit later takes it): the tempo of the first Sound to light of the console whose tempo counts and whose
/// input is on and has a tempo.</item>
/// </list>
/// Pressing a Sound to light switches its input off and on; the key Sound to light switches every one.
/// Off, an input is still heard and its bars move, but its beats and its tempo play nothing. Nothing of
/// the sound is kept.
/// </summary>
/// <remarks>Thread-safe: each input tells what it hears on a thread of its own.</remarks>
internal sealed class SoundToLight : BackgroundService
{
    /// <summary>The input is heard.</summary>
    public const string Listening = "listening";

    /// <summary>The input is not on this PC now: it is looked for again every two seconds.</summary>
    public const string Missing = "missing";

    /// <summary>The input is there but cannot be heard (another program has it, or it stopped): tried again every two seconds.</summary>
    public const string Failed = "failed";

    /// <summary>How long a flash lasts while the tempo is not known yet, in seconds; with it, a quarter of a beat.</summary>
    public const double FlashWithoutTempo = 0.12;

    private static readonly TimeSpan LookEvery = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan RetryEvery = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TellEvery = TimeSpan.FromMilliseconds(66);

    private readonly ISoundCapture _capture;
    private readonly Desk _desk;
    private readonly ISoundToLightOut _out;
    private readonly ILogger? _log;
    private readonly Func<TimeSpan> _now;
    private readonly Lock _lock = new();
    private readonly Lock _looking = new();
    private readonly List<Input> _inputs = [];
    private readonly HashSet<string> _off = new(StringComparer.Ordinal);

    /// <summary>Sound to light for a desk.</summary>
    /// <param name="capture">The sound inputs: the PC's, the simulated ones, or the tests' pretend ones.</param>
    /// <param name="desk">The desk: its console, its buttons of the beat that are lit, its rate.</param>
    /// <param name="output">Where the views and the flashes go.</param>
    /// <param name="log">Where an input heard, or one that cannot be, is written down.</param>
    /// <param name="now">The time that has passed, for the tries again and the views a second; the tests set it by hand.</param>
    public SoundToLight(ISoundCapture capture, Desk desk, ISoundToLightOut output, ILogger? log = null, Func<TimeSpan>? now = null)
    {
        _capture = capture;
        _desk = desk;
        _out = output;
        _log = log;
        if (now is null)
        {
            var clock = Stopwatch.StartNew();
            now = () => clock.Elapsed;
        }

        _now = now;
    }

    /// <summary>The inputs that the console names, each with what it hears now.</summary>
    public SoundToLightView View
    {
        get
        {
            lock (_lock)
            {
                return new SoundToLightView([.. _inputs.Select(ViewOf)]);
            }
        }
    }

    /// <summary>The sound inputs of the PC now, then its outputs, for the settings of a Sound to light.</summary>
    public SoundInputChoice[] Choices()
    {
        string? input = _capture.DefaultInput();
        string? output = _capture.DefaultOutput();
        return
        [
            .. _capture.Inputs().Select(name => new SoundInputChoice(name, name == input, Output: false)),
            .. _capture.Outputs().Select(name => new SoundInputChoice(name, name == output, Output: true)),
        ];
    }

    /// <summary>Switches an input on or off, as pressing its Sound to light does. Off, a flash that is on ends at once.</summary>
    /// <param name="input">The input (or output) as the console names it (empty for the PC's default recording device).</param>
    /// <param name="on">True for on.</param>
    public void SetOn(string input, bool on)
    {
        Switch([(input ?? "").Trim()], on);
    }

    /// <summary>Switches every input the console names on or off: the key Sound to light.</summary>
    /// <param name="on">True for on.</param>
    public void SetAllOn(bool on)
    {
        string[] keys;
        lock (_lock)
        {
            keys = [.. _inputs.Select(input => input.Key)];
        }

        Switch(keys, on);
    }

    /// <summary>
    /// Looks at the console: the inputs it names now are heard (an input that is not there, or failed, is
    /// tried again every two seconds), those it no longer names are closed. The desk program does it four
    /// times a second; the tests call it.
    /// </summary>
    public void Look()
    {
        lock (_looking)
        {
            // The inputs the console's Sound to light controls name, and those the effects follow.
            ConsolePlan plan = _desk.ConsolePlan;
            string[] wanted = [.. plan.SoundToLights.Select(music => music.Input).Concat(_desk.FollowedInputs()).Distinct(StringComparer.Ordinal)];
            TimeSpan now = _now();
            var closed = new List<Input>();
            var tried = new List<Input>();
            bool changed;
            lock (_lock)
            {
                foreach (Input gone in _inputs.Where(input => !wanted.Contains(input.Key, StringComparer.Ordinal)))
                {
                    gone.Closed = true;
                    closed.Add(gone);
                }

                Input[] ordered = [.. wanted.Select(key => _inputs.FirstOrDefault(input => input.Key == key) ?? new Input(key))];
                changed = !ordered.SequenceEqual(_inputs);
                _inputs.Clear();
                _inputs.AddRange(ordered);
                _off.RemoveWhere(key => !wanted.Contains(key, StringComparer.Ordinal));

                foreach (Input input in ordered.Where(input => input.Session is null && (input.TriedAt is not { } at || now - at >= RetryEvery)))
                {
                    input.TriedAt = now;
                    tried.Add(input);
                }
            }

            foreach (Input input in closed)
                Close(input);
            foreach (Input input in tried)
                changed |= Open(input);
            if (changed)
                _out.Changed(View);
        }
    }

    /// <inheritdoc />
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken);
        CloseAll();
    }

    /// <inheritdoc />
    public override void Dispose()
    {
        CloseAll();
        base.Dispose();
    }

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                Look();
            }
            catch (Exception e) when (e is DeskException or InvalidOperationException or IOException)
            {
                _log?.LogWarning("Sound to light: {Reason}", e.Message);
            }

            try
            {
                await Task.Delay(LookEvery, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    // Without the lock: tries to hear an input, or an output. True when its state changed.
    private bool Open(Input input)
    {
        SoundSource source = SoundSource.Of(input.Key);
        string? name = source.IsDefault ? (source.Output ? _capture.DefaultOutput() : _capture.DefaultInput())
            : (source.Output ? _capture.Outputs() : _capture.Inputs()).Contains(source.Name, StringComparer.Ordinal) ? source.Name
            : null;
        if (name is null)
        {
            return Mark(input, "", Missing, !source.IsDefault ? $"\"{source.Name}\" is not on this PC now."
                : source.Output ? "This PC has no sound output now."
                : "This PC has no sound input now: plug in a microphone or a sound card with a line in.");
        }

        int generation;
        lock (_lock)
        {
            if (input.Closed)
                return false;
            generation = ++input.Generation;
        }

        IDisposable session;
        try
        {
            session = _capture.Start(source with { Name = name }, (samples, rate) => Hear(input, generation, samples, rate), reason => Stopped(input, generation, reason));
        }
        catch (InvalidOperationException e)
        {
            return Mark(input, name, Failed, e.Message);
        }

        bool kept;
        lock (_lock)
        {
            kept = !input.Closed && generation == input.Generation;
            if (kept)
            {
                input.Session = session;
                input.Name = name;
                input.State = Listening;
                input.Problem = null;
            }
        }

        if (!kept)
        {
            session.Dispose();
            return false;
        }

        if (source.Output)
            _log?.LogInformation("Sound to light hears what the PC plays on \"{Output}\".", name);
        else
            _log?.LogInformation("Sound to light hears \"{Input}\".", name);
        return true;
    }

    // Without the lock: an input that cannot be heard now. True when that is news.
    private bool Mark(Input input, string name, string state, string problem)
    {
        lock (_lock)
        {
            if (input.Closed || (input.State == state && input.Problem == problem))
                return false;

            input.Name = name;
            input.State = state;
            input.Problem = problem;
            input.Tracker = null;
        }

        _log?.LogInformation("Sound to light: {Problem}", problem);
        return true;
    }

    // The sound of an input as it comes, on the input's own thread.
    private void Hear(Input input, int generation, ReadOnlySpan<float> samples, int rate)
    {
        var beats = new List<long>(1);
        int? tempo = null;
        var ended = new List<Flash>();
        bool on;
        bool tell;
        double until;
        (double Level, double Bass, double Mid, double Treble) bands;
        lock (_lock)
        {
            if (input.Closed || generation != input.Generation || rate < 8000)
                return;

            if (input.Tracker is null || input.Tracker.Rate != rate)
            {
                input.Tracker = new BeatTracker(rate);   // another rate starts afresh: the flashes on end now
                ended.AddRange(input.Held);
                input.Held.Clear();
            }

            BeatTracker tracker = input.Tracker;
            tracker.Beat = beats.Add;
            tracker.TempoChanged = changed => tempo = changed;
            tracker.Feed(samples);
            bands = (tracker.Level, tracker.Bass, tracker.Mid, tracker.Treble);

            on = !_off.Contains(input.Key);
            for (int index = input.Held.Count - 1; index >= 0; index--)
            {
                if (!on || input.Held[index].Until <= tracker.Seconds)
                {
                    ended.Add(input.Held[index]);
                    input.Held.RemoveAt(index);
                }
            }

            // On every 4th beat the tempo again, so that a RATE lit later takes it.
            if (tempo is null && tracker.Bpm is { } current && beats.Any(count => count % 4 == 0))
                tempo = current;

            until = tracker.Seconds + (tracker.Bpm is { } beat ? Math.Clamp(60.0 / beat / 4, 0.08, 0.2) : FlashWithoutTempo);
            TimeSpan now = _now();
            tell = beats.Count > 0 || tempo is not null || input.ToldAt is not { } told || now - told >= TellEvery;
            if (tell)
                input.ToldAt = now;
        }

        // The effects that follow this input hear it, also while its Sound to light is off.
        _desk.HearSound(input.Key, bands.Level, bands.Bass, bands.Mid, bands.Treble, beats.Count > 0);
        foreach (Flash flash in ended)
            _out.FlashUp(flash.Page, flash.Control);
        if (on && beats.Count > 0)
            FlashFor(input, generation, beats, until);
        if (on && tempo is { } heard && Leads(input) && _desk.SetRateTempo(heard) is { } set)
            _out.RateChanged(set);
        if (tell)
            _out.Changed(View);
    }

    // Without the lock: the lit buttons of the beat that follow a Sound to light of this input, and whose
    // beat this is, flash; a flash of one that is still on ends first.
    private void FlashFor(Input input, int generation, List<long> beats, double until)
    {
        ConsolePlan plan = _desk.ConsolePlan;
        HashSet<int> lit = [.. _desk.GetConsoleBeats()];
        int[] due = [.. plan.Controls
            .Where(button => button is { Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat }
                && lit.Contains(button.Id)
                && plan.SoundToLightOf(button)?.Input == input.Key
                && beats.Any(count => count % button.Every == 0))
            .Select(button => button.Id)];
        if (due.Length == 0)
            return;

        Flash[] still;
        lock (_lock)
        {
            still = [.. input.Held.Where(flash => due.Contains(flash.Control))];
            input.Held.RemoveAll(flash => due.Contains(flash.Control));
        }

        foreach (Flash flash in still)
            _out.FlashUp(flash.Page, flash.Control);

        var started = new List<Flash>();
        foreach (int control in due)
        {
            if (_out.FlashDown(control) is { } page)
                started.Add(new Flash(control, page, until));
        }

        bool kept;
        lock (_lock)
        {
            kept = !input.Closed && generation == input.Generation && !_off.Contains(input.Key);
            if (kept)
                input.Held.AddRange(started);
        }

        if (!kept)
        {
            foreach (Flash flash in started)
                _out.FlashUp(flash.Page, flash.Control);
        }
    }

    // Without the lock: true when this input sets the rate. That is the input of the first Sound to light
    // of the console whose tempo counts and whose input is on and has a tempo.
    private bool Leads(Input input)
    {
        ConsolePlan plan = _desk.ConsolePlan;
        lock (_lock)
        {
            foreach (ConsoleControl music in plan.SoundToLights.Where(music => music.Tempo && !_off.Contains(music.Input)))
            {
                Input? heard = _inputs.FirstOrDefault(candidate => candidate.Key == music.Input);
                if (heard is { State: Listening, Tracker.Bpm: not null })
                    return heard == input;
            }

            return false;
        }
    }

    // An input stopped by itself (pulled out): its flashes end, and it is tried again in two seconds.
    private void Stopped(Input input, int generation, string reason)
    {
        IDisposable? session;
        Flash[] ended;
        lock (_lock)
        {
            if (input.Closed || generation != input.Generation)
                return;

            input.Generation++;   // what its session still hears counts no more
            session = input.Session;
            input.Session = null;
            input.State = Failed;
            input.Problem = reason;
            input.Tracker = null;
            input.TriedAt = _now();
            ended = [.. input.Held];
            input.Held.Clear();
        }

        foreach (Flash flash in ended)
            _out.FlashUp(flash.Page, flash.Control);

        // Not on the input's own thread, which is the one stopping.
        if (session is not null)
            _ = Task.Run(session.Dispose);
        _log?.LogInformation("Sound to light: {Reason}", reason);
        _out.Changed(View);
    }

    // Without the lock: an input the console no longer names (already marked closed) stops being heard.
    private void Close(Input input)
    {
        IDisposable? session;
        Flash[] ended;
        lock (_lock)
        {
            session = input.Session;
            input.Session = null;
            ended = [.. input.Held];
            input.Held.Clear();
        }

        foreach (Flash flash in ended)
            _out.FlashUp(flash.Page, flash.Control);
        session?.Dispose();
    }

    private void CloseAll()
    {
        Input[] all;
        lock (_lock)
        {
            all = [.. _inputs];
            foreach (Input input in all)
                input.Closed = true;
            _inputs.Clear();
        }

        foreach (Input input in all)
            Close(input);
    }

    private void Switch(string[] keys, bool on)
    {
        var ended = new List<Flash>();
        bool changed = false;
        lock (_lock)
        {
            foreach (string key in keys)
            {
                if (!(on ? _off.Remove(key) : _off.Add(key)))
                    continue;

                changed = true;
                if (on)
                    continue;

                foreach (Input input in _inputs.Where(input => input.Key == key))
                {
                    ended.AddRange(input.Held);
                    input.Held.Clear();
                }
            }
        }

        foreach (Flash flash in ended)
            _out.FlashUp(flash.Page, flash.Control);
        if (changed)
            _out.Changed(View);
    }

    // Call with the lock held.
    private SoundInputView ViewOf(Input input)
    {
        BeatTracker? heard = input.State == Listening ? input.Tracker : null;
        return new SoundInputView(
            input.Key,
            input.Name,
            !_off.Contains(input.Key),
            input.State,
            input.Problem,
            heard?.Level ?? 0,
            heard?.Bass ?? 0,
            heard?.Mid ?? 0,
            heard?.Treble ?? 0,
            heard?.Spectrum ?? [],
            heard?.Beats ?? 0,
            heard?.Bpm);
    }

    // A flash that is on: the button, the page that flashes it, and when it ends in the seconds of its input.
    private readonly record struct Flash(int Control, string Page, double Until);

    // An input the console names, and how it is heard. Its fields are the lock's.
    private sealed class Input(string key)
    {
        public string Key { get; } = key;

        public string Name { get; set; } = "";

        public string State { get; set; } = Missing;

        public string? Problem { get; set; }

        public IDisposable? Session { get; set; }

        public BeatTracker? Tracker { get; set; }

        public TimeSpan? TriedAt { get; set; }

        public TimeSpan? ToldAt { get; set; }

        public bool Closed { get; set; }

        public int Generation { get; set; }

        public List<Flash> Held { get; } = [];
    }
}

/// <summary>Sound to light in the desk program: the views and the rate to every page, the flashes to the page that presses the keys.</summary>
internal sealed class HubSoundToLightOut : ISoundToLightOut
{
    private readonly IHubContext<DeskHub, IDeskClient> _hub;
    private readonly MidiControl _midi;

    /// <summary>Through the hub, and through the MIDI's page that presses the keys.</summary>
    /// <param name="hub">The hub.</param>
    /// <param name="midi">The MIDI, which knows the page that presses the keys.</param>
    public HubSoundToLightOut(IHubContext<DeskHub, IDeskClient> hub, MidiControl midi)
    {
        _hub = hub;
        _midi = midi;
    }

    /// <inheritdoc />
    public void Changed(SoundToLightView view) => _ = _hub.Clients.All.SoundToLightChanged(view);

    /// <inheritdoc />
    public void RateChanged(double bpm) => _ = _hub.Clients.All.RateChanged(true, bpm);

    /// <inheritdoc />
    public string? FlashDown(int control) => _midi.FlashBeat(control);

    /// <inheritdoc />
    public void FlashUp(string page, int control) => _midi.EndBeat(page, control);
}
