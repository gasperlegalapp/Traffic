using System;
using System.Collections.Generic;

namespace Traffic.Art
{
    /// <summary>One sound, ready to play: its samples (one channel, -1 to 1), how many a second, and whether it is made to repeat end to end.</summary>
    public sealed class SoundClip
    {
        public string Name;
        public float[] Data;
        public int Rate;
        public bool Loop;
        public double Seconds => Data.Length / (double)Rate;
    }

    /// <summary>
    /// Every sound in the game, made here from arithmetic: there are no recordings, so there is
    /// nothing to download or to license. The player agreed to feedback for building, a hum of
    /// traffic, the events worth hearing (crashes, a horn, tires, the school bus, a car backing
    /// out) and birds, crickets and a little music, all kept subdued: "you notice it mostly when
    /// it's missing". It has no Unity references, so the tests can check every sound and
    /// Tools/SoundPreview can write them out to be listened to.
    /// A recording put in Assets/Resources/Audio under a sound's name is played instead of the
    /// one made here (see Lab/SoundBoard), which is how any of these is replaced by a better one.
    /// Nobody has heard these but the player: their author has only measured them.
    /// </summary>
    public static class Sounds
    {
        /// <summary>Samples a second for the short sounds, and for the ones that repeat (which are long, and have little in them above 8 kHz).</summary>
        public const int Rate = 44100, LoopRate = 22050;

        /// <summary>The short sounds, played once each time.</summary>
        public static readonly string[] Shots =
        {
            "click", "menu", "tool", "wheel", "lay", "layBig", "snap", "no", "bulldoze", "zone", "pop", "undo", "redo", "drive", "build",
            "bump", "crash", "horn", "hornLong", "chirp", "air", "beeper", "start",
        };

        /// <summary>The sounds that repeat for as long as they are wanted.</summary>
        public static readonly string[] Loops = { "hum", "birds", "crickets", "music" };

        // ------------------------------------------------------------ tools

        /// <summary>Numbers that look random and are the same every time: each sound has its own run of them.</summary>
        private sealed class Dice
        {
            private uint state;

            public Dice(uint seed)
            {
                state = seed * 2654435761u + 12345u;
            }

            /// <summary>From 0 up to 1.</summary>
            public double Next()
            {
                state ^= state << 13;
                state ^= state >> 17;
                state ^= state << 5;
                return (state & 0xFFFFFF) / (double)0x1000000;
            }

            /// <summary>From -1 to 1: hiss.</summary>
            public double Hiss()
            {
                return Next() * 2 - 1;
            }
        }

        /// <summary>A filter that lets through what lies round one pitch (or, as low, what lies below it), which may be moved as it runs.</summary>
        private sealed class Band
        {
            private double b0, b1, b2, a1, a2, x1, x2, y1, y2;
            private readonly int rate;
            private readonly bool low;

            public Band(int rate, double pitch, double sharp, bool low = false)
            {
                this.rate = rate;
                this.low = low;
                Tune(pitch, sharp);
            }

            public void Tune(double pitch, double sharp)
            {
                double w = 2 * Math.PI * Math.Min(pitch, rate * 0.45) / rate, alpha = Math.Sin(w) / (2 * sharp), cos = Math.Cos(w), a0 = 1 + alpha;
                if (low)
                {
                    b0 = (1 - cos) / 2 / a0;
                    b1 = (1 - cos) / a0;
                    b2 = b0;
                }
                else
                {
                    b0 = alpha / a0;
                    b1 = 0;
                    b2 = -alpha / a0;
                }
                a1 = -2 * cos / a0;
                a2 = (1 - alpha) / a0;
            }

            public double Run(double x)
            {
                double y = b0 * x + b1 * x1 + b2 * x2 - a1 * y1 - a2 * y2;
                x2 = x1;
                x1 = x;
                y2 = y1;
                y1 = y;
                return y;
            }
        }

        private static double[] Blank(double seconds, int rate)
        {
            return new double[(int)(seconds * rate)];
        }

        /// <summary>Add a pure note to a sound: from a time, of a length, sliding from one pitch to another, dying away at a given rate, with a little of its octave for body.</summary>
        private static void Note(double[] into, int rate, double at, double length, double from, double to, double loud, double dies, double octave = 0, bool wrap = false)
        {
            int start = (int)(at * rate), count = (int)(length * rate);
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double t = i / (double)rate, along = i / (double)Math.Max(count - 1, 1);
                phase += 2 * Math.PI * (from + (to - from) * along) / rate;
                // A few milliseconds to come in and go out, so it never clicks.
                double edge = Math.Min(1, Math.Min(t / 0.004, (length - t) / 0.006));
                double v = (Math.Sin(phase) + octave * Math.Sin(2 * phase)) * Math.Exp(-t * dies) * edge * loud;
                int k = start + i;
                if (wrap) k %= into.Length;
                if (k >= 0 && k < into.Length) into[k] += v;
            }
        }

        /// <summary>Add hiss let through a filter: from a time, of a length, its pitch sliding, dying away.</summary>
        private static void Hiss(double[] into, int rate, Dice dice, double at, double length, double from, double to, double sharp, double loud, double dies, bool low = false)
        {
            int start = (int)(at * rate), count = (int)(length * rate);
            var band = new Band(rate, from, sharp, low);
            for (int i = 0; i < count; i++)
            {
                double t = i / (double)rate;
                if (from != to && i % 32 == 0) band.Tune(from + (to - from) * i / (double)count, sharp);
                double edge = Math.Min(1, Math.Min(t / 0.003, (length - t) / 0.01));
                int k = start + i;
                if (k >= 0 && k < into.Length) into[k] += band.Run(dice.Hiss()) * Math.Exp(-t * dies) * edge * loud;
            }
        }

        /// <summary>Make the end of a sound run into its beginning with no join to be heard: its last stretch is faded into its first, and cut off.</summary>
        private static double[] Seamless(double[] sound, int overlap)
        {
            var joined = new double[sound.Length - overlap];
            Array.Copy(sound, joined, joined.Length);
            for (int i = 0; i < overlap; i++)
            {
                double f = i / (double)overlap;
                joined[i] = sound[i] * Math.Sqrt(f) + sound[joined.Length + i] * Math.Sqrt(1 - f);
            }
            return joined;
        }

        /// <summary>Bring a sound to a given loudness at its loudest, and into the numbers a clip holds.</summary>
        private static float[] Finish(double[] sound, double peak)
        {
            double most = 1e-9;
            foreach (double v in sound) most = Math.Max(most, Math.Abs(v));
            var data = new float[sound.Length];
            for (int i = 0; i < data.Length; i++) data[i] = (float)(sound[i] / most * peak);
            return data;
        }

        // ------------------------------------------------------------ the sounds

        public static SoundClip Make(string name)
        {
            bool loop = Array.IndexOf(Loops, name) >= 0;
            int rate = loop ? LoopRate : Rate;
            double[] s;
            double peak = 0.8;
            var dice = new Dice((uint)name.GetHashCodeSteady());
            switch (name)
            {
                case "click":
                    // A button: a short bright tap.
                    s = Blank(0.05, rate);
                    Note(s, rate, 0, 0.04, 1500, 1200, 1, 130);
                    Hiss(s, rate, dice, 0, 0.006, 4000, 4000, 1.2, 0.5, 300);
                    peak = 0.5;
                    break;
                case "menu":
                    // A button on a menu: lower and rounder.
                    s = Blank(0.09, rate);
                    Note(s, rate, 0, 0.08, 620, 540, 1, 60, 0.2);
                    Hiss(s, rate, dice, 0, 0.005, 2500, 2500, 1.2, 0.3, 300);
                    peak = 0.55;
                    break;
                case "tool":
                    // A tool taken up: two taps, the second higher.
                    s = Blank(0.13, rate);
                    Note(s, rate, 0, 0.05, 880, 880, 0.8, 70);
                    Note(s, rate, 0.055, 0.07, 1320, 1320, 1, 55);
                    peak = 0.45;
                    break;
                case "wheel":
                    // The wheel of tools opening: a breath upward.
                    s = Blank(0.16, rate);
                    Hiss(s, rate, dice, 0, 0.14, 700, 2600, 2.5, 1, 16);
                    Note(s, rate, 0.05, 0.08, 990, 1180, 0.25, 40);
                    peak = 0.4;
                    break;
                case "lay":
                    // A road laid: a soft thud, with a little grit in it.
                    s = Blank(0.26, rate);
                    Note(s, rate, 0, 0.24, 120, 62, 1, 20, 0.15);
                    Hiss(s, rate, dice, 0, 0.09, 900, 500, 0.9, 0.35, 38);
                    peak = 0.7;
                    break;
                case "layBig":
                    // A wide road laid: the same, deeper and longer.
                    s = Blank(0.38, rate);
                    Note(s, rate, 0, 0.36, 92, 44, 1, 13, 0.2);
                    Hiss(s, rate, dice, 0, 0.14, 700, 350, 0.9, 0.4, 26);
                    peak = 0.75;
                    break;
                case "snap":
                    // The road in hand catching on something: a tick.
                    s = Blank(0.035, rate);
                    Note(s, rate, 0, 0.03, 2300, 2100, 1, 190);
                    Hiss(s, rate, dice, 0, 0.004, 5000, 5000, 1.5, 0.6, 400);
                    peak = 0.3;
                    break;
                case "no":
                    // It cannot be built: two low notes, the second lower. Short, and not a buzzer.
                    s = Blank(0.24, rate);
                    Note(s, rate, 0, 0.1, 233, 233, 1, 14, 0.35);
                    Note(s, rate, 0.11, 0.13, 175, 170, 1, 14, 0.35);
                    peak = 0.5;
                    break;
                case "bulldoze":
                    // Something knocked down: a thump, and rubble settling after it.
                    s = Blank(0.5, rate);
                    Note(s, rate, 0, 0.2, 95, 50, 1, 22);
                    Hiss(s, rate, dice, 0, 0.2, 600, 300, 0.8, 0.7, 16);
                    for (int i = 0; i < 9; i++) Hiss(s, rate, dice, 0.05 + dice.Next() * 0.33, 0.03 + dice.Next() * 0.04, 900 + dice.Next() * 1800, 600, 2, 0.25 * (1 - i / 12.0), 60);
                    peak = 0.7;
                    break;
                case "zone":
                    // Ground zoned: a brush across it.
                    s = Blank(0.2, rate);
                    Hiss(s, rate, dice, 0, 0.18, 1400, 2400, 1.4, 1, 14);
                    Note(s, rate, 0.02, 0.12, 392, 392, 0.2, 30);
                    peak = 0.4;
                    break;
                case "pop":
                    // Buildings going up: a round note that rises.
                    s = Blank(0.14, rate);
                    Note(s, rate, 0, 0.12, 330, 660, 1, 26, 0.1);
                    peak = 0.45;
                    break;
                case "undo":
                    s = Blank(0.15, rate);
                    Note(s, rate, 0, 0.06, 990, 990, 1, 60);
                    Note(s, rate, 0.06, 0.08, 740, 740, 1, 50);
                    peak = 0.4;
                    break;
                case "redo":
                    s = Blank(0.15, rate);
                    Note(s, rate, 0, 0.06, 740, 740, 1, 60);
                    Note(s, rate, 0.06, 0.08, 990, 990, 1, 50);
                    peak = 0.4;
                    break;
                case "drive":
                    // The roads opened to traffic: three notes going up.
                    s = Blank(0.62, rate);
                    Note(s, rate, 0, 0.3, 523.25, 523.25, 1, 9, 0.2);
                    Note(s, rate, 0.11, 0.3, 659.25, 659.25, 1, 9, 0.2);
                    Note(s, rate, 0.22, 0.38, 783.99, 783.99, 1, 7, 0.2);
                    peak = 0.5;
                    break;
                case "build":
                    // Back to building: two notes coming down.
                    s = Blank(0.46, rate);
                    Note(s, rate, 0, 0.26, 659.25, 659.25, 1, 10, 0.2);
                    Note(s, rate, 0.12, 0.32, 523.25, 523.25, 1, 8, 0.2);
                    peak = 0.45;
                    break;
                case "bump":
                    // A fender bender: a dull knock and a short crunch.
                    s = Blank(0.3, rate);
                    Note(s, rate, 0, 0.2, 150, 70, 1, 24);
                    Hiss(s, rate, dice, 0, 0.12, 1800, 700, 0.8, 0.8, 30);
                    Note(s, rate, 0.005, 0.1, 870, 850, 0.15, 45);
                    peak = 0.75;
                    break;
                case "crash":
                    // A wreck: a heavy blow, metal ringing, and glass.
                    s = Blank(1.1, rate);
                    Note(s, rate, 0, 0.5, 90, 38, 1.2, 9);
                    Hiss(s, rate, dice, 0, 0.45, 2400, 500, 0.7, 1.1, 9);
                    foreach (double ring in new[] { 523.0, 1187, 1873, 2741 }) Note(s, rate, 0.004, 0.5, ring, ring * 0.985, 0.13, 11);
                    for (int i = 0; i < 14; i++) Note(s, rate, 0.12 + dice.Next() * 0.7, 0.05, 3200 + dice.Next() * 3800, 3000, 0.07 * (1 - i / 18.0), 70);
                    peak = 0.9;
                    break;
                case "horn":
                case "hornLong":
                    {
                        // A car's horn: two notes at once, a little rough, short. The long one is a driver who has had enough.
                        double length = name == "horn" ? 0.26 : 0.62;
                        s = Blank(length + 0.05, rate);
                        var soften = new Band(rate, 2600, 0.8, true);
                        int count = (int)(length * rate);
                        double p1 = 0, p2 = 0;
                        for (int i = 0; i < count; i++)
                        {
                            double t = i / (double)rate;
                            p1 += 415.0 / rate;
                            p2 += 523.0 / rate;
                            // Sawtooth waves, which is what makes it a horn and not a whistle.
                            double raw = (p1 % 1) * 2 - 1 + ((p2 % 1) * 2 - 1) * 0.9;
                            double edge = Math.Min(1, Math.Min(t / 0.012, (length - t) / 0.03));
                            s[i] = soften.Run(raw) * edge;
                        }
                        peak = 0.6;
                        break;
                    }
                case "chirp":
                    // Tires under hard braking: a short squeal that drops.
                    s = Blank(0.34, rate);
                    Hiss(s, rate, dice, 0, 0.3, 1750, 1150, 9, 1, 7);
                    Hiss(s, rate, dice, 0, 0.3, 2600, 1900, 6, 0.4, 9);
                    peak = 0.5;
                    break;
                case "air":
                    // The school bus stopping: air let out of its brakes, and its sign swinging out.
                    s = Blank(0.9, rate);
                    Hiss(s, rate, dice, 0, 0.7, 5200, 3600, 0.7, 1, 6);
                    Note(s, rate, 0.6, 0.05, 700, 500, 0.3, 80);
                    Hiss(s, rate, dice, 0.6, 0.02, 2200, 2200, 1.5, 0.5, 120);
                    peak = 0.45;
                    break;
                case "beeper":
                    // Backing out: three beeps.
                    s = Blank(1.15, rate);
                    for (int i = 0; i < 3; i++) Note(s, rate, i * 0.38, 0.2, 1245, 1245, 1, 1.5, 0.3);
                    peak = 0.35;
                    break;
                case "start":
                    {
                        // A car starting: the starter turning over, and the engine catching and settling.
                        s = Blank(1.3, rate);
                        var soften = new Band(rate, 900, 0.7, true);
                        double phase = 0;
                        for (int i = 0; i < s.Length; i++)
                        {
                            double t = i / (double)rate;
                            bool caught = t > 0.42;
                            double pitch = caught ? 46 + 30 * Math.Exp(-(t - 0.42) * 5) : 82;
                            phase += pitch / rate;
                            double saw = (phase % 1) * 2 - 1;
                            // The starter chugs; the engine, once it catches, is steadier and dies away.
                            double chug = caught ? 1 : 0.55 + 0.45 * Math.Sin(2 * Math.PI * 13 * t);
                            double loud = caught ? Math.Exp(-(t - 0.42) * 2.6) : 0.7;
                            double edge = Math.Min(1, Math.Min(t / 0.02, (1.3 - t) / 0.2));
                            s[i] = soften.Run(saw * chug + dice.Hiss() * 0.25) * loud * edge;
                        }
                        peak = 0.5;
                        break;
                    }
                case "hum":
                    {
                        // Traffic from a little way off: a low rumble with tires on the road in it, rising and falling slowly.
                        const double length = 7, overlap = 1;
                        s = Blank(length + overlap, rate);
                        var rumble = new Band(rate, 160, 0.6, true);
                        var tires = new Band(rate, 950, 0.9);
                        double swell = 0;
                        for (int i = 0; i < s.Length; i++)
                        {
                            double t = i / (double)rate;
                            swell += (dice.Hiss() - swell) * 0.00002;
                            double hiss = dice.Hiss();
                            s[i] = (rumble.Run(hiss) * 2.2 + tires.Run(hiss) * 0.55) * (0.8 + 0.2 * Math.Sin(2 * Math.PI * t / 3.5) + swell * 40);
                        }
                        s = Seamless(s, (int)(overlap * rate));
                        peak = 0.6;
                        break;
                    }
                case "birds":
                    {
                        // Birds, by day: now and then a few notes from one, and an answer from another.
                        const double length = 14;
                        s = Blank(length, rate);
                        for (int bird = 0; bird < 9; bird++)
                        {
                            double at = dice.Next() * (length - 1.2), pitch = 2300 + dice.Next() * 2200, loud = 0.35 + dice.Next() * 0.65;
                            int notes = 2 + (int)(dice.Next() * 4);
                            for (int n = 0; n < notes; n++)
                            {
                                double rise = dice.Next() < 0.5 ? 1.25 : 0.8;
                                Note(s, rate, at + n * (0.09 + dice.Next() * 0.05), 0.06 + dice.Next() * 0.04, pitch * (1 + 0.08 * n * (rise - 1)), pitch * rise, loud, 14, 0, true);
                            }
                        }
                        peak = 0.5;
                        break;
                    }
                case "crickets":
                    {
                        // Crickets, by night: two of them, not quite in step, each a run of quick pulses and a rest.
                        const double length = 6;
                        s = Blank(length, rate);
                        foreach (double[] cricket in new[] { new[] { 4150.0, 0.6, 1.0 }, new[] { 4420.0, 0.75, 0.6 } })
                        {
                            double phase = 0;
                            for (int i = 0; i < s.Length; i++)
                            {
                                double t = i / (double)rate, beat = t % cricket[1];
                                phase += 2 * Math.PI * cricket[0] / rate;
                                // Three pulses of a fiftieth of a second, then quiet until the next beat. The beat divides the loop, so the join is silent.
                                double pulse = beat < 0.13 ? Math.Pow(Math.Sin(Math.PI * (beat % 0.0433) / 0.0433), 2) : 0;
                                s[i] += Math.Sin(phase) * pulse * cricket[2];
                            }
                        }
                        peak = 0.3;
                        break;
                    }
                case "music":
                    s = Music(rate);
                    peak = 0.55;
                    break;
                default:
                    throw new ArgumentException("No sound called " + name);
            }
            return new SoundClip { Name = name, Data = Finish(s, peak), Rate = rate, Loop = loop };
        }

        /// <summary>
        /// A little music: four chords, each held for four slow bars, under a few plucked notes.
        /// It is quiet and has no beat to it, so that it can go round all day. What rings past
        /// the end is carried round to the start, so it repeats with no join.
        /// </summary>
        private static double[] Music(int rate)
        {
            const double bar = 3.2;
            // C major 7, A minor 7, F major 7, G 6: notes as steps above the C below middle C.
            int[][] chords = { new[] { 0, 4, 7, 11 }, new[] { -3, 0, 4, 7 }, new[] { -7, -3, 0, 4 }, new[] { -5, -1, 2, 4 } };
            // What is plucked over each chord, a bar at a time, as steps above middle C; -99 is a rest.
            // The four chords go round twice, with a different tune over them the second time, so it is nearly a minute before it repeats.
            int[][] tunes =
            {
                new[] { 7, -99, 4, 11, -99, 7, 4, -99 }, new[] { 4, -99, 0, 7, -99, 4, 12, -99 },
                new[] { 9, -99, 5, 12, -99, 9, 5, -99 }, new[] { 2, -99, 7, 11, -99, 14, 7, -99 },
                new[] { 12, 11, -99, 7, -99, 4, -99, 7 }, new[] { 12, -99, 9, -99, 7, 4, -99, 0 },
                new[] { 5, 9, -99, 12, -99, 16, 12, -99 }, new[] { 14, -99, 11, 7, -99, 2, -99, -1 },
            };
            int bars = chords.Length * 4;
            var s = new double[(int)(bars * bar * rate)];
            Func<int, double> pitch = step => 130.81 * Math.Pow(2, step / 12.0);
            for (int b = 0; b < bars; b++)
            {
                int[] chord = chords[b / 2 % chords.Length];
                double at = b * bar;
                // The chord, held: each note comes in slowly and goes out slowly into the next bar.
                foreach (int step in chord)
                {
                    int start = (int)(at * rate), count = (int)((bar + 1.2) * rate);
                    double f = pitch(step + 12), phase = 0, wide = 0;
                    for (int i = 0; i < count; i++)
                    {
                        double t = i / (double)rate;
                        phase += 2 * Math.PI * f / rate;
                        wide += 2 * Math.PI * f * 1.004 / rate;
                        double shape = Math.Min(1, t / 1.1) * Math.Min(1, (bar + 1.2 - t) / 1.2);
                        s[(start + i) % s.Length] += (Math.Sin(phase) + Math.Sin(wide)) * 0.5 * shape * 0.16;
                    }
                }
                // The lowest note of the chord, an octave down, once a bar.
                Note(s, rate, at, bar * 0.9, pitch(chord[0] - 12 < -17 ? chord[0] : chord[0] - 12), pitch(chord[0] - 12 < -17 ? chord[0] : chord[0] - 12), 0.3, 0.9, 0.1, true);
                // The plucked notes: eight places in the bar, some of them rests.
                int[] tune = tunes[b / 2 % tunes.Length];
                for (int n = 0; n < tune.Length; n++)
                {
                    if (tune[n] == -99 || (b % 2 == 1 && n % 2 == 1)) continue;
                    double f = pitch(tune[n] + 12);
                    Note(s, rate, at + n * bar / tune.Length, 1.6, f, f, 0.2, 3.2, 0.12, true);
                }
            }
            return s;
        }

        /// <summary>A number made from a name that is the same on every machine and every run (which string.GetHashCode is not).</summary>
        private static int GetHashCodeSteady(this string text)
        {
            unchecked
            {
                int hash = 23;
                foreach (char c in text) hash = hash * 31 + c;
                return hash & 0x7FFFFFFF;
            }
        }

        /// <summary>A clip as the bytes of a WAV file (16 bits, one channel), for listening to outside the game.</summary>
        public static byte[] Wav(SoundClip clip)
        {
            int bytes = clip.Data.Length * 2;
            var file = new List<byte>(44 + bytes);
            Action<string> word = text => { foreach (char c in text) file.Add((byte)c); };
            Action<int, int> number = (value, size) => { for (int i = 0; i < size; i++) file.Add((byte)(value >> (8 * i))); };
            word("RIFF");
            number(36 + bytes, 4);
            word("WAVEfmt ");
            number(16, 4);
            number(1, 2);
            number(1, 2);
            number(clip.Rate, 4);
            number(clip.Rate * 2, 4);
            number(2, 2);
            number(16, 2);
            word("data");
            number(bytes, 4);
            foreach (float v in clip.Data) number((short)Math.Round(Math.Max(-1, Math.Min(1, v)) * 32767), 2);
            return file.ToArray();
        }
    }
}
