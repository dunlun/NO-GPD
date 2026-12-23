using System;

internal static class Readout
{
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
