using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Traffic.Art;

/// <summary>
/// Writes every sound the game makes to a folder as WAV files, with a page to play them from,
/// and prints how long each is, how loud, and how long it took to make. This is the only way to
/// hear them outside Unity: dotnet run -c Release --project Tools/SoundPreview out
/// </summary>
public static class Program
{
    private static readonly string[][] About =
    {
        new[] { "click", "A button on the toolbar" }, new[] { "menu", "A button on a menu" }, new[] { "tool", "A tool taken up" }, new[] { "wheel", "The wheel of tools opening" },
        new[] { "lay", "A road laid" }, new[] { "layBig", "An avenue or highway laid" }, new[] { "snap", "The road in hand catching on something, and a first click" }, new[] { "no", "It cannot be built" },
        new[] { "bulldoze", "Bulldozed" }, new[] { "zone", "Ground zoned" }, new[] { "pop", "Buildings going up" }, new[] { "undo", "Undo" }, new[] { "redo", "Redo" },
        new[] { "drive", "Drive: the roads opened to traffic" }, new[] { "build", "Back to building" },
        new[] { "bump", "A fender bender" }, new[] { "crash", "A wreck" }, new[] { "horn", "A horn: somebody cut off" }, new[] { "hornLong", "A horn: somebody held up" },
        new[] { "chirp", "Tires under hard braking" }, new[] { "air", "The school bus stopping" }, new[] { "beeper", "A car backing out" }, new[] { "start", "A car starting" },
        new[] { "hum", "Traffic (repeats)" }, new[] { "birds", "Birds, by day (repeats)" }, new[] { "crickets", "Crickets, by night (repeats)" }, new[] { "music", "Music (repeats)" },
    };

    public static void Main(string[] args)
    {
        string folder = args.Length > 0 ? args[0] : "sounds";
        Directory.CreateDirectory(folder);
        var page = new StringBuilder("<html><body style='font:15px sans-serif;max-width:720px;margin:24px auto'><h2>Traffic: every sound</h2>");
        Console.WriteLine("name | seconds | loudest | average | ms to make");
        foreach (string[] one in About)
        {
            Stopwatch watch = Stopwatch.StartNew();
            SoundClip clip = Sounds.Make(one[0]);
            double took = watch.Elapsed.TotalMilliseconds;
            File.WriteAllBytes(Path.Combine(folder, one[0] + ".wav"), Sounds.Wav(clip));
            double peak = clip.Data.Max(v => Math.Abs(v)), rms = Math.Sqrt(clip.Data.Sum(v => (double)v * v) / clip.Data.Length);
            Console.WriteLine(one[0] + " | " + clip.Seconds.ToString("0.00") + " | " + peak.ToString("0.00") + " | " + rms.ToString("0.000") + " | " + took.ToString("0"));
            page.Append("<p><b>" + one[1] + "</b> <span style='color:#888'>" + one[0] + ", " + clip.Seconds.ToString("0.0") + " s</span><br><audio controls " + (clip.Loop ? "loop " : "") + "src='" + one[0] + ".wav'></audio></p>");
        }
        page.Append("</body></html>");
        File.WriteAllText(Path.Combine(folder, "index.html"), page.ToString());
        if (Sounds.Shots.Length + Sounds.Loops.Length != About.Length) Console.WriteLine("The list here is out of step with Sounds.Shots and Sounds.Loops.");
    }
}
