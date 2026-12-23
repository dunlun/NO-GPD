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

    public static bool IsPab80(params string[] labels)
    {
        foreach (string label in labels)
        {
            string id = Normalize(label);
            if (id == "PAB80LR" || id == "PRECISIONAERIALBOMB80LONGRANGE") return true;
        }
        return false;
    }
}
