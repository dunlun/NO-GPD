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

    public static bool Pab80LR(string code, string name)
    {
        string id = Normalize(code);
        if (id == "PAB80LR" || id == "PRECISIONAERIALBOMB80LONGRANGE") return true;
        id = Normalize(name);
        return id == "PAB80LR" || id == "PRECISIONAERIALBOMB80LONGRANGE";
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
