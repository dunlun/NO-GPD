using System;

internal static class Compatibility
{
    static string Normalize(string value)
    {
        return (value ?? "").Replace("-", "").Replace(" ", "").Replace("_", "").ToUpperInvariant();
    }

    public static bool IsRevoker(params string[] labels)
    {
        foreach (string label in labels)
        {
            string id = Normalize(label);
            if (id == "FS12" || id == "FS12REVOKER" || id == "REVOKER") return true;
        }
        return false;
    }

    public static bool SupportsPoints(params string[] labels)
    {
        foreach (string label in labels)
        {
            string id = Normalize(label);
            if (id == "PAB80LR" || id == "PRECISIONAERIALBOMB80LONGRANGE" ||
                id == "PAB125" || id == "PAB250" || id == "PAB250LR" ||
                id == "AGR24" || id == "AGR24KINGPIN" || id == "AGM68") return true;
        }
        return false;
    }
}
