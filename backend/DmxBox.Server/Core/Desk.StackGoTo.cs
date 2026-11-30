namespace DmxBox.Server.Core;

// Go to a cue of the stack: straight to it, with what is on there, and the places of the sounds that
// play on, which the desk remembers for every cue.
internal partial class Desk
{
    // Where the sounds that play on stood when the stack last came to a cue, by the cue's number: each
    // sound by its number, its place in seconds. Kept beside the projects by CuePlaces, so that Go to cue
    // starts a sound of an earlier cue where it was then, also after a restart.
    private readonly Dictionary<CueNumber, Dictionary<int, double>> _cuePlaces = [];
    private long _cuePlacesChanges;

    /// <summary>Grows whenever the desk notes a place of a sound at a cue (see <see cref="GetCuePlaces"/>).</summary>
    public long CuePlacesChanges
    {
        get
        {
            lock (_lock)
                return _cuePlacesChanges;
        }
    }

    /// <summary>
    /// The places the sounds that play on had when the stack last came to each cue: by the cue's number
    /// ("22.0"), each sound by its number with its place in seconds.
    /// </summary>
    public Dictionary<string, Dictionary<int, double>> GetCuePlaces()
    {
        lock (_lock)
        {
            return _cuePlaces.ToDictionary(entry => entry.Key.ToString(), entry => new Dictionary<int, double>(entry.Value));
        }
    }

    /// <summary>The places of the sounds at the cues of the project that was opened, as they were kept; those of before go.</summary>
    /// <param name="places">By the cue's number ("22.0"), each sound by its number with its place in seconds.</param>
    public void SetCuePlaces(IReadOnlyDictionary<string, Dictionary<int, double>>? places)
    {
        lock (_lock)
        {
            _cuePlaces.Clear();
            foreach ((string cue, Dictionary<int, double> sounds) in places ?? new Dictionary<string, Dictionary<int, double>>())
            {
                if (!CueNumber.TryParse(cue, out CueNumber number))
                    continue;

                Dictionary<int, double> kept = sounds
                    .Where(sound => sound.Key is >= 1 and <= Sound.MaxSounds && double.IsFinite(sound.Value) && sound.Value >= 0)
                    .ToDictionary(sound => sound.Key, sound => sound.Value);
                if (kept.Count > 0)
                    _cuePlaces[number] = kept;
            }
        }
    }

    /// <summary>
    /// Go to cue: while the stack is live it goes straight to this cue, in the cue's own up time, with
    /// what is on there when the stack is gone through from the top (Add and Release as GO would have
    /// them); the cues in between do not play. While it is off it goes live at this cue: every fader
    /// goes to zero first, as Stack does. A sound that an earlier cue plays on (Continue) and that is
    /// on at this cue goes on when it plays; when it does not, it starts where it was the last time
    /// the stack came to this cue, else at this cue's own moment of that sound, else from its start.
    /// </summary>
    /// <param name="id">The name of the cue.</param>
    /// <exception cref="DeskException">The cue is not in the stack, or it is skipped (Disabled).</exception>
    public void StackGoTo(int id)
    {
        lock (_lock)
        {
            StackEntry target = EntryWithId(id);
            if (target.Step.Disabled)
                throw new DeskException($"Cue {target.Cue} is skipped (Disabled): take Disabled off it first.");

            double now = Now;
            if (_live)
            {
                Resume(now);
                AdvanceStack(now);
            }
            else
            {
                ZeroFaders();
                StopStack();
                _live = true;
                _learning = false;
                _outputChanges++;
            }

            List<int> on = OnAt(target, everySound: true);
            PlaceSoundsAt(target, on);
            Enter(target, now, on);
            AdvanceStack(now);
        }
    }

    // Call with the lock held. The sounds of the cues in "on" (but "target"'s own) that do not play get
    // the place they start at: where they were when the stack last came to "target", else "target"'s own
    // moment of that sound, else their start.
    private void PlaceSoundsAt(StackEntry target, List<int> on)
    {
        Dictionary<int, double>? remembered = _cuePlaces.GetValueOrDefault(target.Cue);
        foreach (int stepId in on.Where(stepId => stepId != target.Id))
        {
            if (_stack.Find(entry => entry.Id == stepId) is not { Step.IsSound: true } entry)
                continue;

            int sound = entry.Step.Number;
            SoundRun run = _soundRuns[sound - 1];
            if (run.Voice)
                continue;   // it plays: it goes on

            double place = remembered?.GetValueOrDefault(sound) is { } kept and > 0 ? kept
                : target.Step.At is { Sound: var atSound, Seconds: var seconds } && atSound == sound ? seconds
                : 0;
            run.Ended = false;
            run.StartAt = place > 0 ? place : null;
        }
    }

    // Call with the lock held, as the stack comes to "target": the places of the sounds that play on
    // under the cues that are on there (not "target"'s own sound, which starts with it), for Go to cue.
    private void NoteCuePlaces(StackEntry target)
    {
        var places = new Dictionary<int, double>();
        foreach (int stepId in _on.Where(stepId => stepId != target.Id))
        {
            if (_stack.Find(entry => entry.Id == stepId) is { Step.IsSound: true } entry
                && _soundRuns[entry.Step.Number - 1] is { Voice: true } run)
            {
                places[entry.Step.Number] = Math.Round(run.Position, 2);
            }
        }

        if (places.Count == 0)
            return;

        if (_cuePlaces.TryGetValue(target.Cue, out Dictionary<int, double>? old)
            && old.Count == places.Count && places.All(place => old.TryGetValue(place.Key, out double was) && Math.Abs(was - place.Value) < 0.05))
        {
            return;
        }

        _cuePlaces[target.Cue] = places;
        _cuePlacesChanges++;
    }
}
