using System;
using System.Diagnostics;

// Compile with Points.cs using /optimize+. Measures selection queries only.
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
        }
    }
}
