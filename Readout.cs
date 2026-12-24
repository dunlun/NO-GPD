using System;
using System.Collections.Generic;

// Group only the captions. Hit testing and every square stay at the real point.
internal sealed class CaptionGroups
{
    struct Group
    {
        public float X, Y;
        public int Index, Count;
    }
    readonly List<Group> groups = new List<Group>();
    public void Clear() { groups.Clear(); }
    public void Add(int index, float x, float y, float scale)
    {
        for (int i = 0; i < groups.Count; i++)
        {
            Group g = groups[i];
            if (Math.Abs(x-g.X) >= 70*scale || Math.Abs(y-g.Y) >= 64*scale) continue;
            g.Count++;
            groups[i] = g;
            return;
        }
        groups.Add(new Group { Index=index, X=x, Y=y, Count=1 });
    }
    public string Label(int index, int number)
    {
        foreach (Group g in groups)
            if (g.Index == index)
                return "G" + number.ToString("00") + (g.Count > 1 ? " +" + (g.Count-1) : "");
        return null;
    }
}

// Vanilla centers its camera on the extrema. Use the diagonal for padding
// so oblique groups and changes of elevation also fit inside the frame.
internal struct PointBounds
{
    bool initialized;
    float x0,x1,y0,y1,z0,z1;
    public float X { get { return (x0+x1)*.5f; } }
    public float Y { get { return (y0+y1)*.5f; } }
    public float Z { get { return (z0+z1)*.5f; } }
    public float Size
    {
        get
        {
            float x=x1-x0, y=y1-y0, z=z1-z0;
            return Math.Max(90f, (float)Math.Sqrt(x*x+y*y+z*z));
        }
    }

    public void Add(float x, float y, float z)
    {
        if (!initialized)
        {
            x0=x1=x; y0=y1=y; z0=z1=z;
            initialized=true;
            return;
        }
        x0=Math.Min(x0,x); x1=Math.Max(x1,x);
        y0=Math.Min(y0,y); y1=Math.Max(y1,y);
        z0=Math.Min(z0,z); z1=Math.Max(z1,z);
    }
}

// The game's physical CCIP display advances the projectile with increasing
// timesteps. Sample the descending crossing of the selected point's elevation.
internal struct BombSight
{
    public float Range, Seconds;
    public bool Valid { get { return Readout.Valid(Seconds) && Readout.Valid(Range); } }

    public static BombSight Sample(float height, float forward, float vertical, float drag,
        Func<float,float,bool> blocked = null)
    {
        if (!Readout.Valid(forward) || !(drag >= 0) || float.IsInfinity(drag)) return default(BombSight);
        float distance = 0, seconds = 0, dt = .5f;
        vertical -= 2.4525f;
        for (int i = 0; i < 96; i++)
        {
            dt += .04f;
            float next = height + vertical * dt;
            if (next <= 0 && height > 0 && vertical < 0)
            {
                float fraction = height / -vertical;
                return new BombSight { Range = distance + forward * fraction, Seconds = seconds + fraction };
            }
            if (next <= 0 && vertical <= 0) break;
            distance += forward * dt;
            seconds += dt;
            height = next;
            if (blocked != null && blocked(distance, height)) break;
            float loss = drag * (float)Math.Sqrt(forward*forward + vertical*vertical) * dt;
            if (!(loss < 1)) break;
            forward *= 1-loss;
            vertical = vertical * (1-loss) - 9.81f*dt;
        }
        return default(BombSight);
    }

    // Predict the end of the configured pull, then account for altitude
    // changes during the wait. Fail closed if the estimate doesn't converge.
    public static float PullCountdown(float distance, float height, float closing, float vertical,
        float speed, float path, float goal, float duration, float muzzle, float drag, out BombSight preview)
    {
        preview = default(BombSight);
        if (!(closing > 1 && goal > 0 && speed > 1)) return float.NaN;
        double rad = Math.PI / 180;
        double angle = goal * rad;
        double start = Math.Min(path, goal) * rad;
        double radius = speed * duration / angle;
        float advance = (float)(radius * (Math.Sin(angle) - Math.Sin(start)));
        float rise = (float)(radius * (Math.Cos(start) - Math.Cos(angle)));
        float forward = (float)((speed + muzzle) * Math.Cos(angle));
        float up = (float)((speed + muzzle) * Math.Sin(angle));
        float wait = 0;
        for (int i = 0; i < 10; i++)
        {
            preview = Sample(height + rise + vertical * wait, forward, up, drag);
            if (!preview.Valid) return float.NaN;
            float next = (distance - advance - preview.Range) / closing;
            if (next <= 0 || Math.Abs(next - wait) < .02f) return next;
            wait = next;
        }
        return float.NaN;
    }
}

internal static class Readout
{
    public enum Source { None, Unit, Point, Multiple }
    public static Source LoftSource(int units, bool hudTargets, int points)
    {
        if (units > 1) return Source.Multiple;
        if (units == 1) return Source.Unit;
        if (hudTargets || points == 0) return Source.None;
        return points == 1 ? Source.Point : Source.Multiple;
    }

    public static string LoftCue(float turn, float path, float goal, float countdown,
        float distance, float min, float max, bool inArc, bool fastEnough, float release)
    {
        if (!Valid(distance) || !Valid(max) || !(min >= 0 && min < max) ||
            !(Math.Abs(turn) <= 180) || !(Math.Abs(path) <= 90) || !(goal >= 10 && goal <= 45)) return "NO DATA";
        if (Math.Abs(turn) >= 90) return "TARGET BEHIND";
        if (distance < min) return "TOO CLOSE";
        if (!fastEnough) return "TOO SLOW";
        if (Math.Abs(turn) > 5) return "ALIGN";
        if (path > goal + 3) return "ABOVE CUE";
        if (path >= goal - 3)
        {
            if (!inArc) return "OUT OF ARC";
            if (distance > max) return "OUT OF RANGE";
            if (float.IsNaN(release) || float.IsInfinity(release)) return "NO DATA";
            if (release > .6f) return "REL IN ~" + release.ToString("F1") + "s";
            return release < -.6f ? "LATE" : "RELEASE";
        }
        if (float.IsNaN(countdown) || float.IsInfinity(countdown)) return "NO DATA";
        if (countdown >= .05f) return "PULL IN ~" + countdown.ToString("F1") + "s";
        return countdown < -1f ? "LATE" : "PULL UP";
    }

    public static string PointInfo(int id, string range)
    {
        return "G" + id.ToString("00") + "\n\n\n" + range;
    }

    public static bool Valid(float value) { return value > 0 && !float.IsInfinity(value); }

    public static string Eta(float distance, float closing)
    {
        if (!(closing > 1f) || !(distance >= 0f)) return "--:--";
        double seconds = Math.Ceiling(distance / closing);
        if (seconds >= 6000) return "--:--";
        return ((int)seconds / 60).ToString("00") + ":" + ((int)seconds % 60).ToString("00");
    }

    public static string Bearing(float x, float z)
    {
        int angle = (int)Math.Round(Math.Atan2(x, z) * 180 / Math.PI);
        return ((angle + 360) % 360).ToString("000") + "\u00b0";
    }
}
