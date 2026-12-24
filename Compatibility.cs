using System;

internal static class Compatibility
{
    static string Normalize(string value)
    {
        return (value ?? "").Replace("-", "").Replace(" ", "").Replace("_", "").ToUpperInvariant();
    }

    public static bool Atlatl(string code, string name)
    {
        return Normalize(code) == "AGM76" && Normalize(name) == "AGM76ATLATL";
    }

    // Audited standalone projectiles only. Never infer support for child
    // payloads from a shared seeker component.
    public static bool OpticalTiming(string code, string name)
    {
        switch (Normalize(code))
        {
            case "PAB80LR": case "PAB250LR": case "GBM500LR":
            case "AGM48": case "AGM68": case "ATP1": case "EYEBALLMK.II":
            case "TUSKOB": case "AT145": case "PGM400LR": case "P3KLR":
            case "PAB3000LR": case "AGM27": return true;
        }
        return Normalize(name) == "PRECISIONAERIALBOMB80LONGRANGE";
    }

    public static bool LaserTiming(string code)
    {
        string id = Normalize(code);
        return id == "AGR18" || id == "AGR24" || id == "AGR37";
    }

    public static bool ExcludedPayload(string code)
    {
        string id = Normalize(code);
        return id == "GS25" || id == "TIOD" || id == "ASD16" || id == "TNK" || id == "???";
    }

    public static bool SupportsPoints(params string[] labels)
    {
        foreach (string label in labels)
        {
            string id = Normalize(label);
            if (id == "PAB80LR" || id == "PRECISIONAERIALBOMB80LONGRANGE" ||
                id == "PAB125" || id == "PAB250" || id == "PAB250LR" ||
                id == "AGR24" || id == "AGR24KINGPIN" || id == "AGM48" || id == "AGM68") return true;
        }
        return false;
    }
}
