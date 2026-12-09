using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Traffic.Art;
using Traffic.Sim;

namespace Traffic.Tests
{
    /// <summary>
    /// The sounds, as far as they can be checked without ears: that each is there and well
    /// formed, that the ones that repeat do so with no join, and that the traffic says when
    /// something worth hearing happens without being changed by saying so.
    /// </summary>
    public class SoundTests
    {
        [Test]
        public void EverySoundIsThereAndWellFormed()
        {
            foreach (string name in Sounds.Shots.Concat(Sounds.Loops))
            {
                SoundClip clip = Sounds.Make(name);
                bool loop = Sounds.Loops.Contains(name);
                Assert.AreEqual(loop, clip.Loop, name);
                Assert.AreEqual(loop ? Sounds.LoopRate : Sounds.Rate, clip.Rate, name);
                Assert.Greater(clip.Data.Length, clip.Rate / 50, name);
                Assert.IsTrue(clip.Data.All(v => !float.IsNaN(v) && !float.IsInfinity(v)), name + " has a number that is not one");
                float peak = clip.Data.Max(v => Math.Abs(v));
                Assert.LessOrEqual(peak, 0.95f, name + " is too loud at its loudest");
                Assert.Greater(peak, 0.2f, name + " is all but silent");
                // The same every time: nothing in it is left to chance.
                CollectionAssert.AreEqual(clip.Data, Sounds.Make(name).Data, name);
                if (loop)
                {
                    Assert.Greater(clip.Seconds, 5, name);
                    // No join to be heard: from the last sample round to the first is no bigger a step than any two neighbors make.
                    float biggest = 0;
                    for (int i = 1; i < clip.Data.Length; i++) biggest = Math.Max(biggest, Math.Abs(clip.Data[i] - clip.Data[i - 1]));
                    Assert.LessOrEqual(Math.Abs(clip.Data[0] - clip.Data[clip.Data.Length - 1]), biggest * 1.01f + 1e-4f, name + " has a join");
                }
                else
                {
                    Assert.Less(clip.Seconds, 1.5, name);
                    // It starts and stops at nothing, so it never clicks.
                    Assert.Less(Math.Abs(clip.Data[0]), 0.05f, name + " starts with a click");
                    Assert.Less(Math.Abs(clip.Data[clip.Data.Length - 1]), 0.05f, name + " ends with a click");
                }
            }
            // The interface's sounds are quieter than a wreck, which is the loudest thing there is.
            Func<string, double> loudness = n => { SoundClip c = Sounds.Make(n); return Math.Sqrt(c.Data.Sum(v => (double)v * v) / c.Data.Length) * Math.Sqrt(c.Seconds); };
            Assert.Less(loudness("click"), loudness("crash"));
            Assert.Less(loudness("snap"), loudness("lay"));
            Assert.Less(loudness("lay"), loudness("layBig"));
        }

        [Test]
        public void ASoundSavesAsAWavFile()
        {
            SoundClip clip = Sounds.Make("click");
            byte[] file = Sounds.Wav(clip);
            Assert.AreEqual(44 + clip.Data.Length * 2, file.Length);
            Assert.AreEqual("RIFF", System.Text.Encoding.ASCII.GetString(file, 0, 4));
            Assert.AreEqual(clip.Rate, BitConverter.ToInt32(file, 24));
        }

        [Test]
        public void TheTrafficSaysWhatMightBeHeardAndIsNoDifferentForSayingIt()
        {
            var heard = new Dictionary<NoiseKind, int>();
            var runs = new List<string>();
            foreach (bool noisy in new[] { false, true })
            {
                var sim = new Simulation(LabWorld.Build(), 11) { ArrivalsPerMinute = 12, ArrivalBuses = 0.1, Noisy = noisy };
                for (int i = 0; i < 14; i++) sim.SpawnSpecial(SpecialDriver.All[i % SpecialDriver.All.Length]);
                for (int i = 0; i < 30 * 400; i++)
                {
                    sim.Step();
                    foreach (Noise noise in sim.Noises)
                    {
                        int n;
                        heard.TryGetValue(noise.Kind, out n);
                        heard[noise.Kind] = n + 1;
                    }
                    sim.Noises.Clear();
                }
                runs.Add(sim.Cars.Count + " " + sim.Crashes + " " + sim.Passes + " " + string.Join(",", sim.Cars.Take(12).Select(c => c.X.ToString("R"))));
                if (!noisy) Assert.AreEqual(0, heard.Count, "nothing is listed unless asked for");
            }
            Assert.AreEqual(runs[0], runs[1], "the traffic is the same whether or not anyone is listening");
            TestContext.WriteLine("ACC heard: " + string.Join(", ", heard.Select(kv => kv.Key + " " + kv.Value)));
            Assert.IsTrue(heard.ContainsKey(NoiseKind.Horn) || heard.ContainsKey(NoiseKind.HornLong), "somebody sounds a horn in six and a half minutes of this");
            Assert.IsTrue(heard.ContainsKey(NoiseKind.Chirp), "and somebody brakes hard");
            // A school bus pulling up is heard, on a map with streets long enough for it to have stops.
            var buses = new Simulation(Maps.HighwayTown(), 3) { ArrivalsPerMinute = 10, ArrivalBuses = 0.3, Noisy = true };
            int stops = 0;
            for (int i = 0; i < 30 * 500; i++)
            {
                buses.Step();
                stops += buses.Noises.Count(n => n.Kind == NoiseKind.BusStop);
                buses.Noises.Clear();
            }
            Assert.Greater(stops, 0, "and a school bus stops");
            // But not all the time: a horn is an event, not a background.
            int horns = (heard.ContainsKey(NoiseKind.Horn) ? heard[NoiseKind.Horn] : 0) + (heard.ContainsKey(NoiseKind.HornLong) ? heard[NoiseKind.HornLong] : 0);
            Assert.Less(horns, 120);

            // Residents are heard starting up and backing out.
            EditableMap map;
            var town = new Simulation(ResidentTests.Town(3, out map), 4) { ArrivalsPerMinute = 0, HomeStay = 60, AwayStay = 40, Noisy = true };
            town.Settle();
            int starts = 0, backing = 0;
            for (int i = 0; i < 30 * 200; i++)
            {
                town.Step();
                starts += town.Noises.Count(n => n.Kind == NoiseKind.EngineStart);
                backing += town.Noises.Count(n => n.Kind == NoiseKind.BackingUp);
                town.Noises.Clear();
            }
            Assert.Greater(starts, 20);
            Assert.AreEqual(starts, backing);
        }
    }
}
