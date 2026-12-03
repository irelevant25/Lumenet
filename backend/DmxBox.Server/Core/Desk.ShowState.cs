namespace DmxBox.Server.Core;

// The show kept and brought back: the live state of the desk taken as it runs, and put back after the
// desk program stopped in the middle of a show (Recovery/ShowRecovery.cs); the output held until then,
// and the light that comes back in from dark.
internal partial class Desk
{
    // True while nothing may go out: the desk program found that it stopped in a show, and the boxes
    // and outputs keep the look they held until the owner chose (see HoldOutput).
    private bool _outputHeld;

    // The light coming back in from dark after the show continued, on a stage that went dark meanwhile:
    // from when (desk seconds) and over how long; 0 while it does not.
    private double _comeBackStart;
    private double _comeBackSeconds;

    // Grows with every move of the stack: a cue gone to, the stack live or off, paused or going on.
    private long _stackChanges;

    /// <summary>
    /// True while the output is held: the boxes and the other outputs send nothing, and keep the look
    /// they had. See <see cref="HoldOutput"/>.
    /// </summary>
    public bool OutputHeld
    {
        get
        {
            lock (_lock)
                return _outputHeld;
        }
    }

    /// <summary>Grows with every move of the stack: a cue gone to, the stack live or off, paused or going on.</summary>
    public long StackChanges
    {
        get
        {
            lock (_lock)
                return _stackChanges;
        }
    }

    /// <summary>
    /// Holds the output: nothing goes out from now on, so that the boxes and the other outputs keep the
    /// look they hold, until <see cref="ReleaseOutput"/>. For a desk program that stopped in a show: the
    /// look the box kept stays on stage while the owner chooses whether the show continues.
    /// </summary>
    public void HoldOutput()
    {
        lock (_lock)
            _outputHeld = true;
    }

    /// <summary>
    /// Lets the output go out again. On a stage that went dark meanwhile (a box that restarted), the
    /// light comes back in over "fadeIn" seconds; the attributes of the lights (a pan, a tilt) go where
    /// they belong at once.
    /// </summary>
    /// <param name="fadeIn">Seconds the light takes to come back in; 0 for at once.</param>
    public void ReleaseOutput(double fadeIn = 0)
    {
        lock (_lock)
        {
            _outputHeld = false;
            _comeBackStart = Now;
            _comeBackSeconds = fadeIn > 0 ? fadeIn : 0;
            _outputChanges++;
        }
    }

    // Call with the lock held. True while the light comes back in (ReleaseOutput).
    private bool ComingBack(double now)
    {
        return _comeBackSeconds > 0 && now - _comeBackStart < _comeBackSeconds;
    }

    // Call with the lock held, on the output at its end: while the light comes back in, the channels
    // that give light are scaled on their way up from zero.
    private void ComeBack(byte[] output, double now)
    {
        if (!ComingBack(now))
            return;

        byte factor = (byte)Math.Round(Math.Clamp((now - _comeBackStart) / _comeBackSeconds, 0, 1) * MaxLevel);
        bool[] attribute = _roles.Attribute;
        for (int channel = 0; channel < output.Length; channel++)
        {
            if (!attribute[channel])
                output[channel] = Scale(output[channel], factor);
        }
    }

    /// <summary>
    /// The live state of the desk now, for a show to continue after a crash; null when there is nothing
    /// to continue: the stack off, every fader down, no effect and no sound playing, no clock started.
    /// </summary>
    public ShowState? TakeShowState()
    {
        lock (_lock)
        {
            double now = Now;
            int channels = Channels;
            bool anything = _live
                || _channels.AsSpan(0, channels).ContainsAnyExcept((byte)0)
                || _memoryLevels.AsSpan().ContainsAnyExcept((byte)0)
                || _runs.Any(run => run.Running || run.Level > 0 || run.Moving)
                || _soundRuns.Any(run => run.Voice || run.Level > 0 || run.Moving)
                || _clocks.Count > 0
                || _beatsLit.Count > 0;
            if (!anything)
                return null;

            var state = new ShowState
            {
                Now = now,
                Channels = Convert.ToBase64String(_channels, 0, channels),
                MemoryLevels = Convert.ToBase64String(_memoryLevels),
                Master = _master,
                Blackout = _blackout,
                Bpm = _bpm,
                RateOn = _rateOn,
                SoundDecibels = _soundDecibels,
                SoundMute = _soundMute,
                Claims = _claims,
                EffectStarts = _effectStarts,
                SoundStarts = _soundStarts,
                BeatsLit = [.. _beatsLit.Order()],
            };

            for (int index = 0; index < channels; index++)
            {
                if (_channelClaims[index] > 0)
                    state.ChannelClaims[index + 1] = _channelClaims[index];
            }

            for (int index = 0; index < MemoryCount; index++)
            {
                if (_memoryClaims[index] > 0)
                    state.MemoryClaims[index + 1] = _memoryClaims[index];
                if (_memoryLevels[index] > 0 && _sequences[index] is not null)
                    state.Sequences.Add(new SequenceRunState(index + 1, _sequenceStarts[index], _sequenceSeeds[index], _soundStepsSeen[index].Round, _soundStepsSeen[index].Step));
            }

            for (int index = 0; index < _runs.Length; index++)
            {
                EffectRun run = _runs[index];
                if (run.Running || run.Level > 0 || run.Moving)
                {
                    state.Effects.Add(new EffectRunState(
                        index + 1, run.Running, run.Level, run.Moving, run.MoveFrom, run.MoveTo, run.MoveStart, run.MoveTime,
                        run.Speed, run.Size, run.Spread, run.PhaseBase, run.PhaseAt, run.Claim));
                }
            }

            for (int index = 0; index < _soundRuns.Length; index++)
            {
                SoundRun run = _soundRuns[index];
                if (run.Voice || run.Level > 0 || run.Moving)
                {
                    state.Sounds.Add(new SoundRunState(
                        index + 1, run.Level, run.Moving, run.MoveFrom, run.MoveTo, run.MoveStart, run.MoveTime, run.Voice,
                        run.Ended, run.Position, run.StartOrder, run.Length, run.EndFading, run.Paused, run.Unheard, run.HandPaused));
                }
            }

            state.Stack = new StackRunState
            {
                Live = _live,
                Current = _stack.Find(entry => entry.Id == _currentId)?.Cue.ToString(),
                On = [.. _on.Select(id => _stack.Find(entry => entry.Id == id)?.Cue.ToString()).OfType<string>()],
                Phase = _phase,
                PhaseEnd = _phaseEnd,
                Paused = _paused,
                PausedAt = _pausedAt,
                Moves = [.. _moves.Select(move => new MoveState(StateOf(move.Key), move.Value.Start, move.Value.Seconds, move.Value.From, move.Value.To))],
                Crossfade = _crossfade is { } cross
                    ? new CrossfadeState(
                        cross.Start,
                        cross.Up,
                        cross.Elapsed,
                        [.. cross.Faders.Select(entry => new CrossfadeFaderState(StateOf(entry.Key), entry.Value.From, entry.Value.To))],
                        Convert.ToBase64String(cross.From),
                        Convert.ToBase64String(cross.To),
                        [.. cross.DownOf])
                    : null,
            };

            state.Clocks = [.. _clocks.Select(clock => new ClockState(clock.Key, clock.Value.Start, clock.Value.Paused))];
            return state;
        }
    }

    /// <summary>
    /// Puts back the live state of a show the desk program kept before it stopped, on the project that
    /// was opened for it: every fader, the master, blackout, the rate, the stack where it stood with its
    /// fades and waits, the sequences and effects where they stood in their cycles, the console's clocks
    /// and beat buttons, as if no time had passed since. The sounds that played start again where they
    /// stopped, coming in over "soundFade" seconds (0: at once), or stay off (<see cref="StartOptions.SoundsOff"/>).
    /// What the project does not have any more (a cue, a memory's sequence, an effect, a sound) is left out.
    /// </summary>
    /// <param name="state">The state the desk program kept.</param>
    /// <param name="soundFade">Seconds the sounds take to come in, 0 for at once, or <see cref="StartOptions.SoundsOff"/>.</param>
    public void RestoreShowState(ShowState state, double soundFade)
    {
        lock (_lock)
        {
            double now = Now;
            double gap = now - state.Now;
            ZeroFaders();
            StopStack();
            _heard.Clear();
            _learning = false;

            // the faders, the master, blackout and the rate
            int channels = Channels;
            byte[] levels = FromBase64(state.Channels);
            levels.AsSpan(0, Math.Min(levels.Length, channels)).CopyTo(_channels);
            byte[] memoryLevels = FromBase64(state.MemoryLevels);
            memoryLevels.AsSpan(0, Math.Min(memoryLevels.Length, MemoryCount)).CopyTo(_memoryLevels);
            _master = (byte)Math.Clamp(state.Master, 0, MaxLevel);
            _blackout = state.Blackout;
            _bpm = Math.Clamp(state.Bpm, MinBpm, MaxBpm);
            _rateOn = state.RateOn;
            _soundDecibels = Math.Clamp(state.SoundDecibels, Sound.MinDecibels, Sound.MaxDecibels);
            _soundMute = state.SoundMute;
            _player.SetMaster(Sound.GainOf(_soundDecibels), _soundMute);

            // which fader took the attributes of the lights last
            Array.Clear(_channelClaims);
            Array.Clear(_memoryClaims);
            _claims = Math.Max(_claims, state.Claims);
            foreach ((int channel, long claim) in state.ChannelClaims.Where(entry => entry.Key >= 1 && entry.Key <= channels))
                _channelClaims[channel - 1] = claim;
            foreach ((int memory, long claim) in state.MemoryClaims.Where(entry => entry.Key >= 1 && entry.Key <= MemoryCount))
                _memoryClaims[memory - 1] = claim;

            // the sequences where they stood in their rounds
            Array.Clear(_moments);
            foreach (SequenceRunState run in state.Sequences.Where(run => run.Memory >= 1 && run.Memory <= MemoryCount && _sequences[run.Memory - 1] is not null))
            {
                _sequenceStarts[run.Memory - 1] = run.Start + gap;
                _sequenceSeeds[run.Memory - 1] = run.Seed;
                _soundStepsSeen[run.Memory - 1] = (run.SeenRound, run.SeenStep);
            }

            // the effects where they stood in their cycles
            _effectStarts = Math.Max(_effectStarts, state.EffectStarts);
            foreach (EffectRunState kept in state.Effects.Where(kept => kept.Number >= 1 && kept.Number <= Effect.MaxEffects && _effects[kept.Number - 1] is not null))
            {
                EffectRun run = _runs[kept.Number - 1];
                run.Running = kept.Running;
                run.Level = kept.Level;
                run.Moving = kept.Moving;
                run.MoveFrom = kept.MoveFrom;
                run.MoveTo = kept.MoveTo;
                run.MoveStart = kept.MoveStart + gap;
                run.MoveTime = kept.MoveTime;
                run.Speed = kept.Speed;
                run.Size = kept.Size;
                run.Spread = kept.Spread;
                run.PhaseBase = kept.PhaseBase;
                run.PhaseAt = kept.PhaseAt + gap;
                run.Claim = kept.Claim;
            }

            RestoreSounds(state, gap, soundFade, now);
            RestoreStack(state.Stack, gap);

            // the console: its clocks run on from where they stood, its beat buttons stay lit
            foreach (ClockState clock in state.Clocks.Where(clock => CountingClock(clock.Id) is not null))
                _clocks[clock.Id] = new ClockRun(clock.Start + gap, clock.Paused);
            foreach (int beat in state.BeatsLit.Where(beat => _console.Find(beat) is ({ Kind: ConsoleControl.ButtonKind, Mode: ConsoleControl.Beat }, _)))
                _beatsLit.Add(beat);

            _moved.Clear();
            _outputChanges++;
            _stackChanges++;
        }
    }

    // Call with the lock held. The sounds that played start again where they stopped, at their level,
    // coming in over "soundFade" seconds; or they stay off.
    private void RestoreSounds(ShowState state, double gap, double soundFade, double now)
    {
        _soundStarts = Math.Max(_soundStarts, state.SoundStarts);
        foreach (SoundRunState kept in state.Sounds.Where(kept => kept.Number >= 1 && kept.Number <= Sound.MaxSounds && _sounds[kept.Number - 1] is not null))
        {
            var run = new SoundRun
            {
                Level = kept.Level,
                Moving = kept.Moving,
                MoveFrom = kept.MoveFrom,
                MoveTo = kept.MoveTo,
                MoveStart = kept.MoveStart + gap,
                MoveTime = kept.MoveTime,
                Ended = kept.Ended && !kept.Voice,
                Position = kept.Position,
                StartOrder = kept.StartOrder,
                Length = kept.Length,
                EndFading = kept.EndFading,
                Unheard = kept.Unheard,
            };

            if (kept.Voice && soundFade < 0)
            {
                // it stays off: its fader goes down, and a cue that holds it does not raise it again
                run = new SoundRun();
            }
            else if (kept.Voice)
            {
                run.StartAt = kept.Position > 0 ? kept.Position : null;
                run.StartPaused = kept.Paused;
                run.StartHandPaused = kept.HandPaused;
                if (soundFade > 0 && !kept.Moving && kept.Level > 0)
                {
                    run.Moving = true;
                    run.MoveFrom = 0;
                    run.MoveTo = kept.Level;
                    run.MoveStart = now;
                    run.MoveTime = soundFade;
                    run.Level = 0;
                }
            }

            _soundRuns[kept.Number - 1] = run;
        }
    }

    // Call with the lock held. The stack where it stood: live or not, its cues by their numbers, its
    // phase, its pause and the faders it moves with their crossfade, moved on by the gap.
    private void RestoreStack(StackRunState kept, double gap)
    {
        Dictionary<string, StackEntry> byCue = _stack.ToDictionary(entry => entry.Cue.ToString(), StringComparer.Ordinal);
        _live = kept.Live && _stack.Count > 0;
        if (!_live)
            return;

        _currentId = kept.Current is { } current && byCue.TryGetValue(current, out StackEntry? entry) ? entry.Id : null;
        _on.AddRange(kept.On.Where(byCue.ContainsKey).Select(cue => byCue[cue].Id));
        _phase = _currentId is null ? Idle : kept.Phase is Fading or Waiting or Holding ? kept.Phase : Holding;
        _phaseEnd = kept.PhaseEnd + gap;
        _paused = kept.Paused;
        _pausedAt = kept.PausedAt + gap;
        foreach (MoveState move in kept.Moves)
        {
            if (FaderOf(move.Fader) is { } fader)
                _moves[fader] = new FaderMove(move.Start + gap, move.Seconds, Math.Clamp(move.From, 0, MaxLevel), Math.Clamp(move.To, 0, MaxLevel));
        }

        if (kept.Crossfade is { } cross)
        {
            var crossfade = new Crossfade(cross.Start + gap, cross.Up, 0, Channels) { Elapsed = cross.Elapsed };
            FromBase64(cross.From).AsSpan(0, Math.Min(Channels, FromBase64(cross.From).Length)).CopyTo(crossfade.From);
            FromBase64(cross.To).AsSpan(0, Math.Min(Channels, FromBase64(cross.To).Length)).CopyTo(crossfade.To);
            cross.DownOf.AsSpan(0, Math.Min(Channels, cross.DownOf.Length)).CopyTo(crossfade.DownOf);
            foreach (CrossfadeFaderState part in cross.Faders)
            {
                if (FaderOf(part.Fader) is { } fader)
                    crossfade.Faders[fader] = (part.From, part.To);
            }

            _crossfade = crossfade.Faders.Count > 0 ? crossfade : null;
        }
    }

    // A fader as the kept state names it.
    private static FaderState StateOf(Fader fader)
    {
        return new FaderState(fader.Effect ? "effect" : fader.Sound ? "sound" : fader.Memory ? "memory" : "channel", fader.Number);
    }

    // Call with the lock held. The fader a kept state names; null for one the desk does not have.
    private Fader? FaderOf(FaderState state)
    {
        return state.Kind switch
        {
            "channel" when state.Number >= 1 && state.Number <= Channels => new Fader(Memory: false, state.Number),
            "memory" when state.Number >= 1 && state.Number <= MemoryCount => new Fader(Memory: true, state.Number),
            "effect" when state.Number >= 1 && state.Number <= Effect.MaxEffects => new Fader(Memory: false, state.Number, Effect: true),
            "sound" when state.Number >= 1 && state.Number <= Sound.MaxSounds => new Fader(Memory: false, state.Number, Sound: true),
            _ => null,
        };
    }

    private static byte[] FromBase64(string? text)
    {
        try
        {
            return string.IsNullOrEmpty(text) ? [] : Convert.FromBase64String(text);
        }
        catch (FormatException)
        {
            return [];
        }
    }
}
