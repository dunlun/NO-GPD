using System;
using System.Diagnostics;

// Compile with Points.cs and Readout.cs using /optimize+. No Unity rendering.
class Benchmark
{
    static int Scan(Points<int> points, int repeats)
    {
        int hits = 0;
        for (int pass = 0; pass < repeats; pass++)
            for (int i = 0; i < points.Count; i++)
                if (points.Selected(i)) hits++;
        return hits;
    }

    static void Main()
    {
        foreach (int n in new[] {16, 128, 512})
        {
            var points = new Points<int>();
            for (int i = 0; i < n; i++) { points.Place(i); points.Toggle(i); }
            Scan(points, 32);
            int repeats = 262144/n;
            var samples = new double[5];
            for (int j = 0; j < samples.Length; j++)
            {
                var timer = Stopwatch.StartNew();
                int hits = Scan(points, repeats);
                timer.Stop();
                if (hits != repeats*n) throw new Exception("Incorrect selection");
                samples[j] = timer.Elapsed.TotalMilliseconds*1000/repeats;
            }
            Array.Sort(samples);
            Console.WriteLine("{0} selected: {1:F3} us/scan (median)", n, samples[2]);
            var groups = new CaptionGroups();
            for (int j = -1; j < samples.Length; j++)
            {
                var timer = Stopwatch.StartNew();
                for (int pass = 0; pass < 100; pass++)
                {
                    groups.Clear();
                    for (int i = 0; i < n; i++) groups.Add(i, i%32*78, i/32*72, 1);
                    for (int i = 0; i < n; i++)
                        if (groups.Label(i,i+1) == null) throw new Exception("Missing separate caption");
                }
                timer.Stop();
                if (j >= 0) samples[j] = timer.Elapsed.TotalMilliseconds/100;
            }
            Array.Sort(samples);
            Console.WriteLine("{0} separated captions: {1:F3} ms/pass (median)", n, samples[2]);
        }
    }
}
