using System;
using System.Collections.Generic;

internal enum MarkerMode { All, Selected, Hidden }

internal sealed class MarkerSettings
{
    public MarkerMode Cockpit, Map;
    public float Size, Radius;
    public int Row;
    public MarkerSettings(MarkerMode cockpit, MarkerMode map, float size, float radius)
    {
        Cockpit = cockpit;
        Map = map;
        Size = MarkerDisplay.Size(size);
        Radius = ClampRadius(radius);
    }

    public static float ClampRadius(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? 100f : Math.Max(16f, Math.Min(300f, value));
    }

    public void Move(int direction) { Row = (Row + direction + 4) % 4; }
    public void Adjust(int direction)
    {
        switch (Row)
        {
            case 0: Cockpit = (MarkerMode)(((int)Cockpit + direction + 3) % 3); break;
            case 1: Map = (MarkerMode)(((int)Map + direction + 3) % 3); break;
            case 2: Size = MarkerDisplay.Size((float)Math.Round(Size + .05 * direction, 2)); break;
            case 3: Radius = ClampRadius(Radius + 4 * direction); break;
        }
    }
}

internal static class MarkerDisplay
{
    public static bool Visible(MarkerMode mode, bool selected)
    {
        return mode == MarkerMode.All || (mode == MarkerMode.Selected && selected);
    }

    public static MarkerMode Next(MarkerMode mode)
    {
        return mode == MarkerMode.All ? MarkerMode.Selected :
            mode == MarkerMode.Selected ? MarkerMode.Hidden : MarkerMode.All;
    }

    public static float Size(float value)
    {
        return float.IsNaN(value) || float.IsInfinity(value) ? 1f : Math.Max(.5f, Math.Min(2f, value));
    }
}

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

internal static class Readout
{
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
