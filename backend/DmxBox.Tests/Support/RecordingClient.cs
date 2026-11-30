namespace DmxBox.Tests.Support;

/// <summary>
/// Stands in for "all connected UIs" in the tests of the box links, the box network and the
/// outputs, and remembers the three messages they send them.
/// </summary>
/// <remarks>Thread-safe: the links' own threads send while the test looks.</remarks>
internal sealed class RecordingClient : IDeskClient
{
    private readonly Lock _lock = new();
    private readonly List<BoxView[]> _boxesChanges = [];
    private readonly List<bool> _blackoutChanges = [];
    private readonly List<OutputView[]> _outputsChanges = [];

    /// <summary>Every "OutputsChanged" message so far, in order.</summary>
    public IReadOnlyList<OutputView[]> OutputsChanges
    {
        get
        {
            lock (_lock)
            {
                return _outputsChanges.ToArray();
            }
        }
    }

    /// <summary>Every "BoxesChanged" message so far, in order.</summary>
    public IReadOnlyList<BoxView[]> BoxesChanges
    {
        get
        {
            lock (_lock)
            {
                return _boxesChanges.ToArray();
            }
        }
    }

    /// <summary>Every "BlackoutChanged" message so far, in order.</summary>
    public IReadOnlyList<bool> BlackoutChanges
    {
        get
        {
            lock (_lock)
            {
                return _blackoutChanges.ToArray();
            }
        }
    }

    /// <inheritdoc />
    public Task BoxesChanged(BoxView[] boxes)
    {
        lock (_lock)
        {
            _boxesChanges.Add(boxes);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task BlackoutChanged(bool on)
    {
        lock (_lock)
        {
            _blackoutChanges.Add(on);
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task OutputsChanged(OutputView[] outputs)
    {
        lock (_lock)
        {
            _outputsChanges.Add(outputs);
        }

        return Task.CompletedTask;
    }

    // The boxes have no business with the messages below: a test that gets one has found a fault.

    /// <inheritdoc />
    public Task ChannelChanged(int channel, int value) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task MemoryLevelChanged(int memory, int value) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task MasterChanged(int value) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task IndependentChanged(int index, int channel) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task MemoryIndependentChanged(int index, int memory) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task ChannelNoteChanged(int channel, string text) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task MemoryNoteChanged(int memory, string text) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task DeskChanged(DeskState desk) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task ProjectChanged(ProjectInfo project) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task StackChanged(StackState stack) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task SequenceSpeedChanged(int memory, double speed) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task PlaybackChanged(Playback playback) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task LanAccessChanged(LanState lan) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task NotesChanged(string notes) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task HistoryChanged(HistoryState history) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task RateChanged(bool on, double rate) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task AutosaveChanged(AutosaveOptions options) => throw new NotSupportedException();

    public Task StartOptionsChanged(StartOptions options) => throw new NotSupportedException();

    public Task RecoveryChanged(RecoveryView? offer) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task StageChanged(StagePlan plan) => throw new NotSupportedException();

    public Task ConsoleChanged(ConsolePlan plan) => throw new NotSupportedException();

    public Task ConsoleClocksChanged(ConsoleClock[] clocks) => throw new NotSupportedException();

    public Task ConsoleBeatsChanged(int[] lit) => Task.CompletedTask;

    public Task ConsoleBeat(int control, bool down) => Task.CompletedTask;

    /// <inheritdoc />
    public Task SoloChanged(SoloState solo) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task EffectsChanged(Effect[] effects) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task EffectPlaybackChanged(EffectPlayback playback) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task EffectIndependentChanged(int index, int effect) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task MidiChanged(MidiState state) => Task.CompletedTask;

    /// <inheritdoc />
    public Task MidiMessages(MidiMonitorLine[] lines) => Task.CompletedTask;

    /// <inheritdoc />
    public Task MidiKey(string key, bool down) => Task.CompletedTask;

    public Task MidiFader(string fader, int position) => Task.CompletedTask;

    /// <inheritdoc />
    public Task MidiRole(MidiRole role) => Task.CompletedTask;

    /// <inheritdoc />
    public Task SoundsChanged(Sound[] sounds) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task SoundPlaybackChanged(SoundPlayback playback)
    {
        SoundPlaybacks.Add(playback);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task SoundMasterChanged(double decibels, bool mute) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task SoundOutputChanged(SoundOutputView output) => Task.CompletedTask;

    public Task MixerChanged(MixerView mixer) => Task.CompletedTask;

    public Task SoundToLightChanged(SoundToLightView light) => Task.CompletedTask;

    public Task SoundListenChanged(ListenView listen) => Task.CompletedTask;

    public Task SoundIndependentChanged(int index, int sound) => Task.CompletedTask;

    /// <summary>The playbacks of sounds sent, the oldest first.</summary>
    public List<SoundPlayback> SoundPlaybacks { get; } = [];
}
