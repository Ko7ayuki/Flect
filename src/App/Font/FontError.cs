namespace Flect.Font;

internal static class FontError
{
    public static InvalidDataException Damaged() => new(Loc.T("msg.fontDamaged"));

    public static NotSupportedException Unsupported(string key) => new(Loc.T(key));
}
