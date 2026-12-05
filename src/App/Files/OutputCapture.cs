namespace Flect.Files;

internal sealed class OutputCapture : IDisposable
{
    private static readonly AsyncLocal<OutputCapture?> Active = new();

    private readonly OutputCapture? _previous;
    private readonly List<string> _candidates = [];
    private readonly Lock _gate = new();

    private OutputCapture(string origin, string? staging)
    {
        Origin = origin;
        Staging = staging;
        _previous = Active.Value;
    }

    public static OutputCapture? Current => Active.Value;

    public string Origin { get; }

    public string? Staging { get; }

    public static OutputCapture Begin(string origin, string? staging)
    {
        var capture = new OutputCapture(origin, staging);
        Active.Value = capture;
        return capture;
    }

    public void Record(string path)
    {
        lock (_gate) _candidates.Add(path);
    }

    public IReadOnlyList<string> Produced
    {
        get
        {
            lock (_gate)
            {
                return _candidates.Distinct(StringComparer.OrdinalIgnoreCase)
                                  .Where(path => File.Exists(path) || Directory.Exists(path))
                                  .ToList();
            }
        }
    }

    public void Dispose() => Active.Value = _previous;
}
