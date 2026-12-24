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

    public static bool SupportsPoints(params string[] labels)
    {
        if (IsPab(labels)) return true;
        foreach (string label in labels)
        {
            string id = Normalize(label);
            if (id == "AGR24" || id == "AGR24KINGPIN" || id == "AGM48" || id == "AGM68") return true;
        }
        return false;
    }

    public static bool IsPab(params string[] labels)
    {
        foreach (string label in labels)
        {
            string id = Normalize(label);
            if (id == "PAB80LR" || id == "PRECISIONAERIALBOMB80LONGRANGE" ||
                id == "PAB125" || id == "PAB250" || id == "PAB250LR") return true;
        }
        return false;
    }
}
