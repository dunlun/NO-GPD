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

    // Coordinates use a bottom-left origin. Move captions, never the point.
    public static float CaptionY(float y, float height, float radius, float line, bool range)
    {
        float gap = radius + line * .5f;
        if (y + radius + line > height) return y - gap - (range ? line : 0);
        if (y - radius - line < 0) return y + gap + (range ? line : 0);
        return range ? y - gap : y + gap;
    }
}

// Group only the captions. Hit testing and every square stay at the real point.
internal sealed class CaptionGroups
{
    struct Group
    {
        public float X, Y;
        public int Order, Count;
        public int LastNumber, LastCount;
        public string Caption;
    }
    // At most one caption leader fits per cell. Reuse its text across frames,
    // and use insertion order to resolve overlaps with multiple neighbours.
    readonly Dictionary<int,int> cells = new Dictionary<int,int>();
    Group[] groups = new Group[16];
    public void Clear()
    {
        foreach (int i in cells.Values) groups[i].Count = 0;
        cells.Clear();
    }
    static int Cell(int x, int y) { return (y << 16) | (x & 65535); }
    public void Add(int index, float x, float y, float scale, float iconSize = 1f)
    {
        float width = 70 * scale;
        float height = (64 + Math.Max(0, iconSize - 1) * 30) * scale;
        int cx = (int)Math.Floor((double)x / width), cy = (int)Math.Floor((double)y / height);
        int first = -1;
        for (int row = cy-1; row <= cy+1; row++)
        for (int col = cx-1; col <= cx+1; col++)
        {
            int i;
            if (!cells.TryGetValue(Cell(col,row), out i)) continue;
            if (Math.Abs((double)x-groups[i].X) >= width || Math.Abs((double)y-groups[i].Y) >= height) continue;
            if (first < 0 || groups[i].Order < groups[first].Order) first = i;
        }
        if (first >= 0) { groups[first].Count++; return; }
        if (index >= groups.Length) Array.Resize(ref groups, Math.Max(groups.Length*2,index+1));
        groups[index].Order = cells.Count;
        groups[index].X = x;
        groups[index].Y = y;
        groups[index].Count = 1;
        cells.Add(Cell(cx,cy), index);
    }
    public string Label(int index, int number)
    {
        if (index >= groups.Length || groups[index].Count == 0) return null;
        ref Group g = ref groups[index];
        if (number != g.LastNumber || g.Count != g.LastCount)
        {
            g.Caption = "G" + number.ToString("00") + (g.Count > 1 ? " +" + (g.Count-1) : "");
            g.LastNumber = number;
            g.LastCount = g.Count;
        }
        return g.Caption;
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
