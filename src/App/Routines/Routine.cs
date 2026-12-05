namespace Flect.Routines;

internal sealed class Routine
{
    public string Id { get; set; } = NewId();
    public string Name { get; set; } = string.Empty;
    public RoutineKind Kind { get; set; } = RoutineKind.Image;
    public List<string> Extensions { get; set; } = [];
    public List<string> Steps { get; set; } = [];

    public static string NewId() => Guid.NewGuid().ToString("N")[..12];

    public static bool IsValidId(string? id) =>
        !string.IsNullOrEmpty(id) && id.Length <= 32 && id.All(char.IsAsciiLetterOrDigit);
}
