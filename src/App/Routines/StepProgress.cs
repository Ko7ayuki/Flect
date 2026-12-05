namespace Flect.Routines;

internal sealed class StepProgress(ITaskProgress inner, string label, int position, int count) : ITaskProgress
{
    private const int Resolution = 1000;

    private int _errors;

    public bool Failed => Volatile.Read(ref _errors) > 0;

    public CancellationToken Token => inner.Token;

    public void Status(string text) => inner.Status(text.Length == 0 ? label : $"{label} - {text}");

    public void Step(int done, int total)
    {
        var fraction = total > 0 ? Math.Clamp((double)done / total, 0, 1) : 0;
        var overall = (position + fraction) / Math.Max(1, count);
        inner.Step((int)Math.Round(overall * Resolution), Resolution);
    }

    public void Indeterminate() => inner.Indeterminate();

    public void Info(string message) => inner.Info(message);

    public void Warn(string message) => inner.Warn(message);

    public void Error(string message)
    {
        Interlocked.Increment(ref _errors);
        inner.Error(message);
    }
}
