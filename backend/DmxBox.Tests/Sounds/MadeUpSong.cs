namespace DmxBox.Tests.Sounds;

/// <summary>
/// Made-up songs for the beat tracker that sound more like records than a kick drum alone: a band (drums, a
/// bass guitar, held chords, a voice) pressed together as mastering does, so that the kick stands out of the
/// lows by a few decibels only.
/// </summary>
internal static class MadeUpSong
{
    /// <summary>The sample rate of the songs.</summary>
    public const int Rate = 48000;

    // Where the drums are in a bar of eight eighths.
    private static readonly int[] RockKicks = [0, 3, 4];
    private static readonly int[] FloorKicks = [0, 2, 4, 6];
    private static readonly int[] Snares = [2, 6];

    // The roots of the bass, bar after bar: E1, C2, G1, D2.
    private static readonly double[] Roots = [41.2, 65.4, 49.0, 73.4];

    /// <summary>The kinds of drum patterns a song can have.</summary>
    public enum Groove
    {
        /// <summary>Rock: the kick on 1, the and of 2, and 3, the snare on 2 and 4.</summary>
        Rock,

        /// <summary>Four on the floor: the kick on every beat, the snare on 2 and 4.</summary>
        Floor,

        /// <summary>Half time: the kick on 1, the snare on 3, as a ballad or a slow part has it.</summary>
        HalfTime,
    }

    /// <summary>A song: drums, bass, chords and a voice at a tempo, pressed together; the drums start at 0.3 s.</summary>
    /// <param name="bpm">Its tempo.</param>
    /// <param name="seconds">How long it is.</param>
    /// <param name="groove">Its drum pattern.</param>
    /// <param name="seed">The noise of its drums.</param>
    public static float[] Song(double bpm, double seconds, Groove groove = Groove.Rock, int seed = 1)
    {
        var random = new Random(seed);
        double[] mix = new double[(int)(Rate * seconds)];
        double eighth = 30.0 / bpm;
        const double start = 0.3;

        for (int index = 0; start + (index * eighth) < seconds; index++)
        {
            double at = start + (index * eighth);
            int place = index % 8;
            int bar = index / 8;
            bool kick = groove switch
            {
                Groove.Rock => RockKicks.Contains(place) || (bar % 4 == 3 && place == 7),
                Groove.Floor => FloorKicks.Contains(place),
                _ => place == 0,
            };
            bool snare = groove == Groove.HalfTime ? place == 4 : Snares.Contains(place);
            if (kick)
                Kick(mix, at, random);
            if (snare)
                Snare(mix, at, random);
            HiHat(mix, at, random, open: place == 7 && bar % 2 == 1);
            Bass(mix, at, eighth, Roots[bar % Roots.Length]);
            if (place == 0)
                Chord(mix, at, eighth * 8, Roots[bar % Roots.Length] * 4);
        }

        Voice(mix, bpm, seconds);
        return Master(mix);
    }

    private static void Kick(double[] mix, double at, Random random)
    {
        double phase = 0;
        for (int index = (int)(at * Rate), end = Math.Min(mix.Length, index + (Rate / 4)); index < end; index++)
        {
            double time = (double)index / Rate - at;
            double hz = 48 + (62 * Math.Exp(-time / 0.012));
            phase += 2 * Math.PI * hz / Rate;
            double click = time < 0.003 ? ((random.NextDouble() * 2) - 1) * 0.3 : 0;
            mix[index] += (0.9 * Math.Exp(-time / 0.07) * Math.Sin(phase)) + click;
        }
    }

    private static void Snare(double[] mix, double at, Random random)
    {
        double last = 0;
        for (int index = (int)(at * Rate), end = Math.Min(mix.Length, index + (Rate / 4)); index < end; index++)
        {
            double time = (double)index / Rate - at;
            double noise = (random.NextDouble() * 2) - 1;
            double bright = noise - (0.6 * last);   // a little high pass
            last = noise;
            mix[index] += (0.35 * Math.Exp(-time / 0.05) * Math.Sin(2 * Math.PI * 185 * time)) + (0.3 * Math.Exp(-time / 0.09) * bright);
        }
    }

    private static void HiHat(double[] mix, double at, Random random, bool open)
    {
        double last = 0;
        double fade = open ? 0.15 : 0.025;
        for (int index = (int)(at * Rate), end = Math.Min(mix.Length, index + (Rate / 5)); index < end; index++)
        {
            double time = (double)index / Rate - at;
            double noise = (random.NextDouble() * 2) - 1;
            mix[index] += 0.1 * Math.Exp(-time / fade) * (noise - last);   // high: the difference of the noise
            last = noise;
        }
    }

    // A bass guitar note on every eighth, held to the next: four harmonics, a quick attack, a slow fall.
    private static void Bass(double[] mix, double at, double length, double hz)
    {
        for (int index = (int)(at * Rate), end = Math.Min(mix.Length, (int)((at + length) * Rate)); index < end; index++)
        {
            double time = (double)index / Rate - at;
            double attack = Math.Min(1, time / 0.008);
            double fall = 0.65 + (0.35 * Math.Exp(-time / 0.08));
            double tone = 0;
            for (int harmonic = 1; harmonic <= 4; harmonic++)
                tone += Math.Sin(2 * Math.PI * hz * harmonic * time) / harmonic;
            mix[index] += 0.3 * attack * fall * tone;
        }
    }

    // Held chords of a distorted guitar: a root, a fifth and an octave, square-ish, all bar long.
    private static void Chord(double[] mix, double at, double length, double hz)
    {
        double[] notes = [hz, hz * 1.5, hz * 2];
        for (int index = (int)(at * Rate), end = Math.Min(mix.Length, (int)((at + length) * Rate)); index < end; index++)
        {
            double time = (double)index / Rate - at;
            double tone = notes.Sum(note => Math.Tanh(3 * Math.Sin(2 * Math.PI * note * time)));
            mix[index] += 0.06 * Math.Min(1, time / 0.02) * tone;
        }
    }

    // A voice: a tune of one note a beat, with vibrato, from 0.3 s on.
    private static void Voice(double[] mix, double bpm, double seconds)
    {
        double[] tune = [330, 392, 440, 392, 330, 294, 330, 262];
        double beat = 60 / bpm;
        double phase = 0;
        for (int index = (int)(0.3 * Rate); index < mix.Length && index < seconds * Rate; index++)
        {
            double time = (double)index / Rate;
            double hz = tune[(int)((time - 0.3) / beat) % tune.Length] * (1 + (0.01 * Math.Sin(2 * Math.PI * 5.5 * time)));
            phase += 2 * Math.PI * hz / Rate;
            mix[index] += 0.12 * (Math.Sin(phase) + (0.3 * Math.Sin(2 * phase)));
        }
    }

    // Mastering: a fast compressor (2 ms attack, 60 ms release, 6:1 over -12 dB) and a soft limiter, to
    // a peak of 0.9.
    private static float[] Master(double[] mix)
    {
        double envelope = 0, threshold = Math.Pow(10, -12 / 20.0);
        double rise = 1 - Math.Exp(-1 / (0.002 * Rate)), fall = 1 - Math.Exp(-1 / (0.06 * Rate));
        double peak = mix.Max(Math.Abs) + 1e-9;
        double[] pressed = new double[mix.Length];
        for (int index = 0; index < mix.Length; index++)
        {
            double sample = mix[index] / peak;
            double level = Math.Abs(sample);
            envelope += (level > envelope ? rise : fall) * (level - envelope);
            double gain = envelope > threshold ? Math.Pow(envelope / threshold, (1 / 6.0) - 1) : 1;
            pressed[index] = Math.Tanh(2 * sample * gain);
        }

        double loudest = pressed.Max(Math.Abs) + 1e-9;
        return [.. pressed.Select(sample => (float)(0.9 * sample / loudest))];
    }
}
