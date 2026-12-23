internal static class Profile
{
#if ARYX && CNO
    public const string Name = "Aryx-CNO-EVIL";
#elif ARYX
    public const string Name = "Aryx";
#elif CNO
    public const string Name = "CNO-EVIL";
#else
    public const string Name = "Vanilla";
#endif
}
