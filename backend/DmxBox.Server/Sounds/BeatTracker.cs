namespace DmxBox.Server.Sounds;

/// <summary>
/// What the desk hears in music, from a sound input of the PC or from what it plays on an output: how loud
/// it is, how loud its lows, middles and highs are, its tempo and its beats. It takes the samples as they
/// come, in pieces of any size, one channel, and works on frames of <see cref="FrameSize"/> samples, one
/// every <see cref="Hop"/> (about 11 ms at 48 kHz).
/// </summary>
/// <remarks>
/// <para>
/// Hits: in each frame, how many decibels each of 26 bands a third of an octave wide (30 Hz to 12 kHz)
/// gained over the frame two before, added up (counted from 60 dB below the loudest of the last seconds):
/// a drum, a note that starts. A finished record, whose kick stands out of the bass by a few decibels only,
/// has them as clearly as a kick drum alone, from its snare and its hi-hat too.
/// </para>
/// <para>
/// Tempo: four times a second, the hits of the last 8 seconds (less their mean over the fifth of a second
/// around, so that only the hits count) are laid over themselves, shifted (autocorrelation). The beat is
/// the time between 0.25 and 1 s whose multiples up to 2.5 s line up with the hits best, a little more the
/// nearer it is to 120 BPM, so that two or three beats are not taken for one; once its multiples line up
/// well enough (<see cref="Sure"/>) and the hits are strong enough (<see cref="LeastStrength"/>). It is
/// taken into 80 to 160 BPM (twice or half: fast music counts at half its tempo; music right at 80 or 160
/// as its beat lines up best), or up to 6 % beyond while it stays with the tempo it had, so that music near
/// 160 BPM does not jump between 160 and 80. It changes when 3 of these in a row agree within 1 BPM, and then
/// only by 2 BPM or more, so that the rate does not wander, or by 1 once 4 in a row agree: then it is the
/// music's own.
/// </para>
/// <para>
/// Beats: with a tempo, on its beat, where the hits of the last 4 seconds lie (the newer the more they
/// count), kept on them a little at a time, so that a beat comes where the drums leave one out and the
/// every 2nd and every 4th stay in step. Before there is a tempo, and once the hits have not lined up for 4
/// seconds, on a sudden rise of the lows (the kick drum and the bass): how many decibels the sound below
/// 200 Hz gained over the louder of the two frames before (from 50 dB below its loudest), at a peak above
/// the rises of the second before (their mean and 1.5 times their spread, <see cref="LeastRise"/> at the
/// least), 0.2 s at least after the beat before, once half a second has been heard. No beat while the
/// sound is quieter than <see cref="SilenceDbfs"/>; after a second of that, the beat is looked for anew.
/// </para>
/// <para>
/// Levels, 0 to 1: the whole sound by its loudness, -60 dBFS at 0 and 0 dBFS at 1; each band against the
/// loudest band of the last seconds, 45 dB below that at 0, so that the bars show the music's shape at
/// any volume. The same for the 32 bands of <see cref="Spectrum"/>, 40 Hz to 16 kHz, each a 32nd of the
/// octaves between (one bin at the least), against the loudest of them.
/// </para>
/// </remarks>
internal sealed class BeatTracker
{
    /// <summary>The samples of a frame: at 48 kHz a frequency every 23 Hz, enough to tell the kick from the bass line.</summary>
    public const int FrameSize = 2048;

    /// <summary>The samples from one frame to the next.</summary>
    public const int Hop = 512;

    /// <summary>Below this the sound is silence: no beats.</summary>
    public const double SilenceDbfs = -55;

    /// <summary>The least rise of the lows, in dB, that is a beat while there is no tempo.</summary>
    public const double LeastRise = 6;

    /// <summary>The slowest and the fastest tempo, in beats per minute: the octave every tempo is taken into.</summary>
    public const int SlowestBpm = 80;
    public const int FastestBpm = 160;

    /// <summary>How well the multiples of a beat must line up with the hits, 0 to 1, for a tempo.</summary>
    public const double Sure = 0.08;

    /// <summary>How strong the hits must be (their spread, in dB) for a tempo: a steady tone has none.</summary>
    public const double LeastStrength = 5;

    // The bands of the bars, in Hz, and the lows whose rises are beats before there is a tempo.
    private const double BassFrom = 40, BassTo = 160, MidTo = 2500, TrebleTo = 12000, BeatTo = 200;

    // How the loudest fades (dB a second), how far below it a bar is empty, how far below it the lows
    // count as nothing for the beats, and the bands of a hit count as nothing.
    private const double CeilingFall = 3, BandRange = 45, BeatFloor = 50, HitFloor = 60;

    // The bands of the hits: thirds of an octave from 30 Hz.
    private const double HitsFrom = 30, HitsTo = 12000;

    /// <summary>The bands of <see cref="Spectrum"/>, from low to high.</summary>
    public const int SpectrumBands = 32;

    // Where the bands of the spectrum begin and end, in Hz.
    private const double SpectrumFrom = 40, SpectrumTo = 16000;

    // Seconds: the hits looked at, the hits there must be before the first tempo, how often the tempo is
    // looked for, the mean taken from the hits, the shortest and the longest beat, how far its multiples
    // are laid over the hits, the hits the beat is placed on, how long a beat is kept without hits that
    // line up, and the silence after which it is looked for anew.
    private const double Kept = 8, FirstAfter = 4, LookEvery = 0.25, MeanAround = 0.1, ShortestPeriod = 0.25,
        LongestPeriod = 1.0, Span = 2.5, PlacedOn = 4, KeptWithout = 4, SilenceLong = 1;

    // The liking for a beat near 120 BPM (0.5 s), its width in octaves; how far beyond the octave a tempo
    // stays with the one it had, and how near to it it must be.
    private const double Liked = 0.5, LikingWidth = 1.0, Beyond = 1.06, SameTempo = 0.03;

    // How much of a beat's step towards the hits it takes at a time, and how much the hits count for the
    // place of the beat, one beat older: less by this.
    private const double Following = 0.5, Older = 0.8;

    // Where in a frame its hit lies, as a share of the frame: its middle, so the made-up songs show (their
    // beats on the tempo then come on theirs).
    private const double HitPlace = 0.5;

    private const double ThresholdSpread = 1.5;
    private const double ShortestBeat = 0.2;
    private const int TempoStep = 2;

    private readonly int _rate;
    private readonly float[] _window = new float[FrameSize];
    private readonly List<float> _waiting = new(FrameSize * 2);
    private readonly double[] _re = new double[FrameSize];
    private readonly double[] _im = new double[FrameSize];
    private readonly double[] _strength = new double[(FrameSize / 2) + 1];
    private readonly int _bassFrom, _bassTo, _midTo, _trebleTo, _beatTo;
    private readonly double _frameSeconds;
    private double _bandCeiling = -200, _lowCeiling = -200;

    // The spectrum: where its bands begin (and the last ends), their loudness now, and the loudest of the last seconds.
    private readonly int[] _spectrumBands;
    private readonly double[] _spectrum = new double[SpectrumBands];
    private double _spectrumCeiling = -200;

    // The rises of the lows, for the beats before there is a tempo.
    private readonly Queue<double> _rises = new();
    private readonly int _risesKept;
    private double _low1 = double.NaN, _low2 = double.NaN;   // the lows of the last two frames, in dB, the newest first
    private double _rise1, _rise2;          // the rises of the last two frames, the newest first
    private double _threshold1;             // the threshold of the frame before
    private double _level1 = -200;          // the loudness of the frame before

    // The hits: the bands, their decibels in the last three frames, and the hits of the last seconds in a ring.
    private readonly int[] _hitBands;
    private double[] _bandsNow, _bands1, _bands2;
    private double _hitCeiling = -200;
    private readonly double[] _hits;
    private readonly int _firstFrames, _lookFrames;
    private int _sinceLook;

    // The tempo: the last ones found (NaN where none was), the beat that is followed in seconds (NaN
    // while none), the next beat in the time of the sound, and how long nothing lined up or it was silent.
    private readonly List<double> _found = [];
    private double _period = double.NaN;
    private double _nextBeat = double.NaN;
    private double _unsure;
    private double _quiet;
    private double _lastBeat = double.NegativeInfinity;
    private long _frames;

    /// <summary>Prepares to hear a sound of a sample rate.</summary>
    /// <param name="rate">Samples a second: 44100, 48000.</param>
    public BeatTracker(int rate)
    {
        if (rate < 8000)
            throw new ArgumentOutOfRangeException(nameof(rate), rate, "A sound input has 8000 samples a second or more.");

        _rate = rate;
        _frameSeconds = (double)Hop / rate;
        for (int index = 0; index < FrameSize; index++)
            _window[index] = (float)(0.5 - (0.5 * Math.Cos(2 * Math.PI * index / (FrameSize - 1))));

        _bassFrom = Bin(BassFrom);
        _bassTo = Bin(BassTo);
        _midTo = Bin(MidTo);
        _trebleTo = Bin(Math.Min(TrebleTo, rate / 2.0));
        _beatTo = Bin(BeatTo);
        _risesKept = Math.Max(8, (int)Math.Round((double)rate / Hop));   // a second of rises

        // Thirds of an octave, each one bin at the least; the last ends at the highs' end.
        var edges = new List<int> { Bin(HitsFrom) };
        for (double hz = HitsFrom * Math.Pow(2, 1 / 3.0); hz < Math.Min(HitsTo, rate / 2.0); hz *= Math.Pow(2, 1 / 3.0))
            edges.Add(Math.Max(Bin(hz), edges[^1] + 1));
        edges.Add(Math.Max(_trebleTo + 1, edges[^1] + 1));
        _hitBands = [.. edges.Select(edge => Math.Min(edge, (FrameSize / 2) + 1))];
        _bandsNow = new double[_hitBands.Length - 1];
        _bands1 = new double[_bandsNow.Length];
        _bands2 = new double[_bandsNow.Length];
        Array.Fill(_bands1, double.NaN);
        Array.Fill(_bands2, double.NaN);

        double low = SpectrumFrom, high = Math.Min(SpectrumTo, rate / 2.0);
        _spectrumBands = new int[SpectrumBands + 1];
        _spectrumBands[0] = Bin(low);
        for (int band = 1; band <= SpectrumBands; band++)
            _spectrumBands[band] = Math.Min((FrameSize / 2) + 1, Math.Max(Bin(low * Math.Pow(high / low, (double)band / SpectrumBands)), _spectrumBands[band - 1] + 1));

        _hits = new double[Frames(Kept)];
        _firstFrames = Frames(FirstAfter);
        _lookFrames = Math.Max(1, Frames(LookEvery));

        int Bin(double hz) => Math.Clamp((int)Math.Round(hz * FrameSize / rate), 1, FrameSize / 2);
    }

    /// <summary>Called on a beat, with the beats so far (1 for the first).</summary>
    public Action<long>? Beat { get; set; }

    /// <summary>Called when the tempo changes, with the new one in beats per minute.</summary>
    public Action<int>? TempoChanged { get; set; }

    /// <summary>The sample rate it hears at.</summary>
    public int Rate => _rate;

    /// <summary>The time heard so far, in seconds: where the newest frame ends; 0 before the first.</summary>
    public double Seconds => _frames == 0 ? 0 : EndOf(_frames - 1);

    /// <summary>The loudness of the whole sound now, 0 (-60 dBFS or less) to 1 (0 dBFS).</summary>
    public double Level { get; private set; }

    /// <summary>The lows now (40 to 160 Hz), 0 to 1 against their loudest of the last seconds.</summary>
    public double Bass { get; private set; }

    /// <summary>The middles now (160 to 2500 Hz), the same way.</summary>
    public double Mid { get; private set; }

    /// <summary>The highs now (2500 to 12000 Hz), the same way.</summary>
    public double Treble { get; private set; }

    /// <summary>
    /// The sound now in <see cref="SpectrumBands"/> bands from 40 Hz to 16 kHz, low to high, each 0 to 1 against
    /// the loudest of them in the last seconds (45 dB below it at 0), to two decimals.
    /// </summary>
    public double[] Spectrum => [.. _spectrum.Select(loud => Math.Round(Math.Clamp((loud - (_spectrumCeiling - BandRange)) / BandRange, 0, 1), 2))];

    /// <summary>The beats so far.</summary>
    public long Beats { get; private set; }

    /// <summary>
    /// The tempo in beats per minute, <see cref="SlowestBpm"/> to <see cref="FastestBpm"/> (6 % beyond while it
    /// stays with the one it had); null until the hits line up on one.
    /// </summary>
    public int? Bpm { get; private set; }

    /// <summary>True while the beats come on the tempo, not on the kicks.</summary>
    public bool OnTheTempo => !double.IsNaN(_nextBeat);

    /// <summary>Takes the next samples of the sound: one channel, -1 to 1.</summary>
    /// <param name="samples">The samples, in the order they were heard.</param>
    public void Feed(ReadOnlySpan<float> samples)
    {
        foreach (float sample in samples)
            _waiting.Add(float.IsFinite(sample) ? sample : 0);

        while (_waiting.Count >= FrameSize)
        {
            Frame();
            _waiting.RemoveRange(0, Hop);
        }
    }

    private void Frame()
    {
        double sum = 0, newest = 0;
        for (int index = 0; index < FrameSize; index++)
        {
            double sample = _waiting[index];
            sum += sample * sample;
            if (index >= FrameSize - Hop)
                newest += sample * sample;
            _re[index] = sample * _window[index];
            _im[index] = 0;
        }

        double level = Decibels(Math.Sqrt(sum / FrameSize));
        Fft(_re, _im);
        for (int bin = 0; bin <= FrameSize / 2; bin++)
            _strength[bin] = Math.Sqrt((_re[bin] * _re[bin]) + (_im[bin] * _im[bin]));

        double fall = CeilingFall * _frameSeconds;
        Level = Math.Clamp((level + 60) / 60, 0, 1);
        double bass = Loudness(_bassFrom, _bassTo), mid = Loudness(_bassTo + 1, _midTo), treble = Loudness(_midTo + 1, _trebleTo);
        _bandCeiling = Math.Max(Math.Max(bass, Math.Max(mid, treble)), _bandCeiling - fall);
        Bass = Bar(bass);
        Mid = Bar(mid);
        Treble = Bar(treble);
        double loudest = -200;
        for (int band = 0; band < SpectrumBands; band++)
        {
            _spectrum[band] = Loudness(_spectrumBands[band], _spectrumBands[band + 1] - 1);
            loudest = Math.Max(loudest, _spectrum[band]);
        }

        _spectrumCeiling = Math.Max(loudest, _spectrumCeiling - fall);

        _hits[_frames % _hits.Length] = Hit(fall);
        _frames++;
        bool silent = level <= SilenceDbfs;
        _quiet = silent ? _quiet + _frameSeconds : 0;
        bool stopped = Decibels(Math.Sqrt(newest / Hop)) <= SilenceDbfs;   // the sound that came last
        if (_quiet >= SilenceLong)
            LoseTheBeat();

        double kick = KickRise(fall, out double threshold);
        if (++_sinceLook >= _lookFrames)
        {
            _sinceLook = 0;
            Look();
        }

        if (OnTheTempo)
            BeatsOnTheTempo(stopped);
        else
            BeatOnAKick(kick);

        _rise2 = _rise1;
        _rise1 = kick;
        _threshold1 = threshold;
        _level1 = level;
    }

    // The hit of this frame: how many decibels its bands gained over the frame two before, added up.
    private double Hit(double fall)
    {
        double loudest = -200;
        for (int band = 0; band < _bandsNow.Length; band++)
        {
            _bandsNow[band] = Loudness(_hitBands[band], _hitBands[band + 1] - 1);
            loudest = Math.Max(loudest, _bandsNow[band]);
        }

        _hitCeiling = Math.Max(loudest, _hitCeiling - fall);
        double floor = _hitCeiling - HitFloor, hit = 0;
        for (int band = 0; band < _bandsNow.Length; band++)
        {
            double now = Math.Max(_bandsNow[band], floor);
            if (!double.IsNaN(_bands2[band]))
                hit += Math.Max(0, now - Math.Max(_bands2[band], floor));
            _bandsNow[band] = now;
        }

        (_bands2, _bands1, _bandsNow) = (_bands1, _bandsNow, _bands2);
        return hit;
    }

    // How many decibels the lows rose over the louder of the two frames before, and the threshold a rise
    // must pass to be a beat while there is no tempo.
    private double KickRise(double fall, out double threshold)
    {
        double lowEnergy = 0;
        for (int bin = 1; bin <= _beatTo; bin++)
            lowEnergy += _strength[bin] * _strength[bin];
        double lowLoud = 10 * Math.Log10(lowEnergy + 1e-12);
        _lowCeiling = Math.Max(lowLoud, _lowCeiling - fall);
        double low = Math.Max(lowLoud, _lowCeiling - BeatFloor);
        double before = double.IsNaN(_low2) ? _low1 : Math.Max(_low1, _low2);
        double rise = double.IsNaN(before) ? 0 : Math.Max(0, low - before);
        _low2 = _low1;
        _low1 = low;

        threshold = Threshold();
        _rises.Enqueue(rise);
        if (_rises.Count > _risesKept)
            _rises.Dequeue();
        return rise;
    }

    // The frame before is a beat when its rise of the lows is a peak above its threshold: one frame late,
    // at about 11 ms, so that its peak is known.
    private void BeatOnAKick(double rise)
    {
        double then = _frames < 2 ? 0 : EndOf(_frames - 2);
        if (_rise1 > _threshold1 && _rise1 >= _rise2 && _rise1 > rise && _level1 > SilenceDbfs && then - _lastBeat >= ShortestBeat)
            OnBeat(then + (PeakOffset(_rise2, _rise1, rise) * _frameSeconds));
    }

    // The beats of the tempo whose sound has been heard, a frame's step of it (one frame late, as a kick):
    // none where that step is silence, the beat of music that stopped.
    private void BeatsOnTheTempo(bool silent)
    {
        while (_nextBeat + _frameSeconds <= Seconds)
        {
            if (!silent && _nextBeat - _lastBeat >= _period / 2)
                OnBeat(_nextBeat);
            _nextBeat += _period;
        }
    }

    // The mean of the rises of the second before and 1.5 times their spread, LeastRise at the least; no
    // beat before half a second of rises has been heard.
    private double Threshold()
    {
        if (_rises.Count < _risesKept / 2)
            return double.PositiveInfinity;

        double mean = _rises.Average();
        double spread = Math.Sqrt(_rises.Sum(rise => (rise - mean) * (rise - mean)) / _rises.Count);
        return Math.Max(mean + (ThresholdSpread * spread), LeastRise);
    }

    // Where the top of a parabola through three values lies from the middle one, in steps: -0.5 to 0.5.
    private static double PeakOffset(double before, double peak, double after)
    {
        double bend = before - (2 * peak) + after;
        return bend >= 0 ? 0 : Math.Clamp(0.5 * (before - after) / bend, -0.5, 0.5);
    }

    private void OnBeat(double at)
    {
        _lastBeat = at;
        Beats++;
        Beat?.Invoke(Beats);
    }

    // Four times a second: the tempo of the hits, and the place of its beat. The beat followed is the tempo
    // found while it is the one there is; after KeptWithout seconds without that, the beats come on the
    // kicks again.
    private void Look()
    {
        int count = (int)Math.Min(_frames, _hits.Length);
        double[] hits = count >= _firstFrames && _quiet < SilenceLong ? Hits(count) : [];
        double[] match = hits.Length > 0 ? Matches(hits, Frames(Span) + 2) : [];
        double? pulse = match.Length > 0 ? BestBeat(match) : null;
        double? tempo = pulse is { } lined ? InTheOctave(60 / lined) : null;

        _found.Add(tempo ?? double.NaN);
        if (_found.Count > 4)
            _found.RemoveAt(0);
        if (tempo is not null)
            TakeTheTempo();

        if (tempo is { } now && Bpm is { } bpm && Math.Abs((now / bpm) - 1) <= SameTempo)
        {
            _unsure = 0;
            _period = 60 / now;
            PlaceTheBeat(hits, Math.Min(pulse!.Value, _period));
            return;
        }

        _unsure += LookEvery;
        if (_unsure >= KeptWithout)
            LoseTheBeat();
    }

    private void LoseTheBeat()
    {
        _nextBeat = double.NaN;
        _period = double.NaN;
    }

    // The hits of the last seconds, oldest first, less their mean over the fifth of a second around, none below 0.
    private double[] Hits(int count)
    {
        double[] ordered = new double[count];
        long first = _frames - count;
        for (int index = 0; index < count; index++)
            ordered[index] = _hits[(first + index) % _hits.Length];

        double[] added = new double[count + 1];
        for (int index = 0; index < count; index++)
            added[index + 1] = added[index] + ordered[index];

        int around = Frames(MeanAround);
        double[] hits = new double[count];
        for (int index = 0; index < count; index++)
        {
            int from = Math.Max(0, index - around), to = Math.Min(count, index + around + 1);
            hits[index] = Math.Max(0, ordered[index] - ((added[to] - added[from]) / (to - from)));
        }

        return hits;
    }

    // How well the hits match themselves shifted by each number of frames (autocorrelation), against the
    // match unshifted, less its mean over the shifts looked at: above 0 where they line up. Empty when
    // there are no hits.
    private double[] Matches(double[] hits, int longest)
    {
        longest = Math.Min(longest, hits.Length - 1);
        double[] match = new double[longest + 1];
        for (int lag = 0; lag <= longest; lag++)
        {
            double sum = 0;
            for (int index = lag; index < hits.Length; index++)
                sum += hits[index] * hits[index - lag];
            match[lag] = sum / (hits.Length - lag);
        }

        if (Math.Sqrt(match[0]) < LeastStrength)
            return [];

        int shortest = Math.Max(1, Frames(ShortestPeriod / 2));
        double mean = 0;
        for (int lag = shortest; lag <= longest; lag++)
            mean += match[lag];
        mean /= Math.Max(1, longest - shortest + 1);
        double whole = match[0];
        for (int lag = 0; lag <= longest; lag++)
            match[lag] = (match[lag] - mean) / whole;
        return match;
    }

    // The beat, in seconds, whose multiples up to Span line up with the hits best, liked the more the nearer
    // it is to 0.5 s; null when the best does not line up well enough.
    private double? BestBeat(double[] match)
    {
        double best = double.NaN, bestScore = double.NegativeInfinity;
        for (double period = ShortestPeriod; period <= LongestPeriod; period *= 1.003)
        {
            double score = Liking(period) * LinedUp(match, period, out _);
            if (score > bestScore)
            {
                (best, bestScore) = (period, score);
            }
        }

        if (double.IsNaN(best))
            return null;

        // Closer: a hundredth of a percent at a time around it.
        double finest = best;
        for (double period = best * 0.995; period <= best * 1.005; period *= 1.0001)
        {
            double score = Liking(period) * LinedUp(match, period, out _);
            if (score > bestScore)
            {
                (finest, bestScore) = (period, score);
            }
        }

        LinedUp(match, finest, out double mean);
        return mean >= Sure ? finest : null;
    }

    // The match at the multiples of a beat up to Span (as many as there is match for), added up, and their mean.
    private double LinedUp(double[] match, double period, out double mean)
    {
        double step = period / _frameSeconds, sum = 0;
        int count = 0;
        for (double lag = step; lag <= Math.Min(Span / _frameSeconds, match.Length - 2); lag += step)
        {
            int whole = (int)lag;
            double part = lag - whole;
            sum += (match[whole] * (1 - part)) + (match[whole + 1] * part);
            count++;
        }

        mean = count == 0 ? 0 : sum / count;
        return sum;
    }

    private static double Liking(double period)
    {
        double octaves = Math.Log2(period / Liked) / LikingWidth;
        return Math.Exp(-0.5 * octaves * octaves);
    }

    // A tempo taken into the octave: twice or half, as often as it takes. While there is a tempo, one a
    // little beyond the octave stays with it if it is the same.
    private double InTheOctave(double bpm)
    {
        while (bpm < SlowestBpm - 0.5)
            bpm *= 2;
        while (bpm >= FastestBpm + 0.5)
            bpm /= 2;
        if (Bpm is { } now)
        {
            foreach (double same in new[] { bpm, bpm * 2, bpm / 2 })
            {
                if (same >= SlowestBpm / Beyond && same < FastestBpm * Beyond && Math.Abs((same / now) - 1) <= SameTempo)
                    return same;
            }
        }

        return bpm;
    }

    // The tempo changes when the last 3 found agree within 1 BPM (taken where the newest is, so that 159.8
    // and 80.1 agree): by 2 BPM or more, or by 1 once the last 4 agree.
    private void TakeTheTempo()
    {
        if (_found.Count < 3 || _found.Skip(_found.Count - 3).Any(double.IsNaN))
            return;

        double newest = _found[^1];
        double[] last = [.. _found.Skip(_found.Count - 3).Select(found => Near(found, newest)).Order()];
        if (last[2] - last[0] > 1)
            return;

        int tempo = (int)Math.Round(last[1]);
        bool settled = _found.Count == 4 && !double.IsNaN(_found[0]) && _found.All(found => (int)Math.Round(Near(found, newest)) == tempo);
        if (Bpm is { } bpm && Math.Abs(tempo - bpm) < TempoStep && !(settled && tempo != bpm))
            return;
        if (Bpm == tempo)
            return;

        Bpm = tempo;
        TempoChanged?.Invoke(tempo);
    }

    // A tempo twice or half, as often as it takes to come nearest another.
    private static double Near(double tempo, double other)
    {
        while (tempo < other / Math.Sqrt(2))
            tempo *= 2;
        while (tempo >= other * Math.Sqrt(2))
            tempo /= 2;
        return tempo;
    }

    // Where the beat lies among the hits of the last seconds, the newer the more they count. The first time
    // on the beat followed itself, so that it comes on the drums and not between them; then on the finer of
    // it and the beat that lined up (at 174 BPM, followed at 87, every kick), and the next beat goes half
    // the way to the nearest place of that, so that it stays on the beats it was on.
    private void PlaceTheBeat(double[] hits, double grid)
    {
        if (!OnTheTempo)
        {
            double first = Placed(hits, _period) + _period;
            while (first <= Seconds)
                first += _period;
            _nextBeat = first - _lastBeat < _period / 2 ? first + _period : first;
            return;
        }

        double next = Placed(hits, grid) + grid;
        while (next <= Seconds)
            next += grid;
        double towards = next - _nextBeat;
        towards -= grid * Math.Round(towards / grid);
        _nextBeat += Following * towards;
    }

    // The time of the newest beat of a beat's length that lines up with the hits best.
    private double Placed(double[] hits, double length)
    {
        double step = length / _frameSeconds;
        int newest = hits.Length - 1;
        double oldest = Math.Max(0, newest - (PlacedOn / _frameSeconds));
        double best = 0, bestScore = double.NegativeInfinity;
        var scores = new List<double>();
        for (double offset = 0; offset < step; offset += 0.5)
        {
            double score = 0, weight = 1;
            for (double at = newest - offset; at >= oldest; at -= step)
            {
                int whole = (int)at;
                double part = at - whole;
                score += weight * ((hits[whole] * (1 - part)) + (hits[Math.Min(newest, whole + 1)] * part));
                weight *= Older;
            }

            scores.Add(score);
            if (score > bestScore)
                (best, bestScore) = (offset, score);
        }

        int found = (int)Math.Round(best / 0.5);
        if (found > 0 && found < scores.Count - 1)
            best += 0.5 * PeakOffset(scores[found - 1], scores[found], scores[found + 1]);
        return HitAt(_frames - 1) - (best * _frameSeconds);
    }

    // A tempo, its beat and its beats: frames of a number of seconds.
    private int Frames(double seconds) => (int)Math.Round(seconds / _frameSeconds);

    // A band's loudness in dB: the strength of its frequencies, squared and added up.
    private double Loudness(int from, int to)
    {
        double energy = 0;
        for (int bin = from; bin <= to; bin++)
            energy += _strength[bin] * _strength[bin];
        return 10 * Math.Log10(energy + 1e-12);
    }

    // A band's bar, 0 to 1: 45 dB below the loudest band of the last seconds is empty.
    private double Bar(double loud) => Math.Clamp((loud - (_bandCeiling - BandRange)) / BandRange, 0, 1);

    private static double Decibels(double amplitude) => 20 * Math.Log10(amplitude + 1e-10);

    // Where a frame ends, in seconds: frame n holds the samples from n times Hop on.
    private double EndOf(long frame) => (double)((frame * Hop) + FrameSize) / _rate;

    // When the hit of a frame came, in seconds.
    private double HitAt(long frame) => ((frame * Hop) + (FrameSize * HitPlace)) / _rate;

    // The fast Fourier transform, in place: the frame's frequencies from its samples. FrameSize is a power of two.
    private static void Fft(double[] re, double[] im)
    {
        int count = re.Length;
        for (int index = 1, swap = 0; index < count; index++)
        {
            int bit = count >> 1;
            for (; (swap & bit) != 0; bit >>= 1)
                swap ^= bit;
            swap ^= bit;
            if (index < swap)
            {
                (re[index], re[swap]) = (re[swap], re[index]);
                (im[index], im[swap]) = (im[swap], im[index]);
            }
        }

        for (int length = 2; length <= count; length <<= 1)
        {
            double angle = -2 * Math.PI / length;
            double stepRe = Math.Cos(angle), stepIm = Math.Sin(angle);
            for (int start = 0; start < count; start += length)
            {
                double turnRe = 1, turnIm = 0;
                for (int offset = 0; offset < length / 2; offset++)
                {
                    int a = start + offset, b = a + (length / 2);
                    double bRe = (re[b] * turnRe) - (im[b] * turnIm);
                    double bIm = (re[b] * turnIm) + (im[b] * turnRe);
                    re[b] = re[a] - bRe;
                    im[b] = im[a] - bIm;
                    re[a] += bRe;
                    im[a] += bIm;
                    double nextRe = (turnRe * stepRe) - (turnIm * stepIm);
                    turnIm = (turnRe * stepIm) + (turnIm * stepRe);
                    turnRe = nextRe;
                }
            }
        }
    }
}
