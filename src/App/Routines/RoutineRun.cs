namespace Flect.Routines;

internal sealed class RoutineRun(Request request) : TaskBase(request)
{
    private readonly List<TaskBase> _finishers = [];
    private readonly List<string> _results = [];

    private Routine? _routine;
    private List<RoutineStep> _steps = [];
    private bool _stopped;

    public override string Title => _routine is null ? Loc.T("menu.routine") : RoutinePlan.DisplayName(_routine);

    public override string? Summary =>
        !_stopped && _results.Count == 1 ? Loc.F("msg.routine.saved", Path.GetFileName(_results[0])) : null;

    internal IReadOnlyList<string> Results => _results;

    public override bool Configure()
    {
        var id = Request["id"];
        _routine = Preferences.Current.Routines.FirstOrDefault(routine => routine.Id == id);
        if (_routine is null)
        {
            Flect.Display.Notice.Error(Loc.T("msg.routine.missing"));
            return false;
        }
        if (!RoutinePlan.IsRunnable(_routine))
        {
            Flect.Display.Notice.Error(Loc.T("msg.routine.invalid"));
            return false;
        }

        _steps = RoutinePlan.Steps(_routine);
        if (RoutinePlan.IsManual(_steps) && Request.Paths.Count > 1)
        {
            Flect.Display.Notice.Error(Loc.T("msg.routine.singleFile"));
            return false;
        }
        return true;
    }

    public override async Task RunAsync(ITaskProgress progress)
    {
        var paths = Request.Paths;
        var total = paths.Count * _steps.Count;
        for (int index = 0; index < paths.Count; index++)
        {
            progress.Token.ThrowIfCancellationRequested();
            await RunFileAsync(paths[index], index * _steps.Count, total, progress);
        }
        progress.Step(1, 1);
    }

    public override void Present()
    {
        foreach (var task in _finishers) task.Present();
    }

    private async Task RunFileAsync(string origin, int offset, int total, ITaskProgress progress)
    {
        using var staging = new TempDir(origin);
        var current = origin;
        string? producer = null;

        for (int index = 0; index < _steps.Count; index++)
        {
            progress.Token.ThrowIfCancellationRequested();

            var last = index == _steps.Count - 1;
            var step = Prepare(_steps[index], last);
            var operation = Operations.Find(step.Action)
                ?? throw new InvalidOperationException(Loc.T("msg.routine.invalid"));
            var request = Request.From(step.Verb, [current])
                ?? throw new InvalidOperationException(Loc.T("msg.routine.invalid"));
            var task = Flect.Dispatch.Dispatch.Create(request)
                ?? throw new InvalidOperationException(Loc.T("msg.routine.invalid"));

            using var capture = OutputCapture.Begin(origin, last ? null : staging.Root);
            if (!task.Configure()) throw new OperationCanceledException();

            var relay = new StepProgress(progress, Loc.F("progress.routine.step", index + 1, _steps.Count, task.Title),
                                         offset + index, total);
            relay.Status(Path.GetFileName(origin));
            try
            {
                await task.RunAsync(relay);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                relay.Error($"{Path.GetFileName(origin)} - {ex.Message}");
            }

            var produced = capture.Produced;
            if (relay.Failed)
            {
                Stop(origin, current, producer, task.Title, progress);
                return;
            }

            if (last)
            {
                if (produced.Count > 0)
                {
                    _results.AddRange(produced);
                    _finishers.Add(task);
                }
                else if (operation.MaySkip && current != origin)
                {
                    _results.Add(Promote(current, origin, producer));
                }
                else if (!operation.MaySkip)
                {
                    progress.Error(Loc.F("msg.routine.noOutput", Path.GetFileName(origin), task.Title));
                    Stop(origin, current, producer, task.Title, progress);
                }
                return;
            }

            if (produced.Count == 0 && operation.MaySkip) continue;
            if (produced.Count != 1 || !File.Exists(produced[0]))
            {
                progress.Error(Loc.F("msg.routine.noOutput", Path.GetFileName(origin), task.Title));
                Stop(origin, current, producer, task.Title, progress);
                return;
            }

            current = produced[0];
            producer = request.Id;
        }
    }

    private void Stop(string origin, string current, string? producer, string stepTitle, ITaskProgress progress)
    {
        _stopped = true;
        progress.Error(Loc.F("msg.routine.stopped", Path.GetFileName(origin), stepTitle));
        if (current == origin) return;

        try
        {
            var kept = Promote(current, origin, producer);
            _results.Add(kept);
            progress.Info(Loc.F("msg.routine.kept", Path.GetFileName(kept)));
        }
        catch (Exception ex)
        {
            progress.Error($"{Path.GetFileName(origin)} - {ex.Message}");
        }
    }

    private static string Promote(string staged, string origin, string? producer)
    {
        var previous = OutputName.TaskId;
        OutputName.TaskId = producer;
        try
        {
            using var capture = OutputCapture.Begin(origin, null);
            var target = OutputName.Derive(staged);
            File.Move(staged, target);
            return target;
        }
        finally
        {
            OutputName.TaskId = previous;
        }
    }

    private static RoutineStep Prepare(RoutineStep step, bool last)
    {
        var prepared = step.Clone();
        if (string.Equals(step.Action, "image.compress", StringComparison.OrdinalIgnoreCase))
        {
            prepared["fallback"] = "off";
        }
        if (!last && string.Equals(step.Action, "image.ocr", StringComparison.OrdinalIgnoreCase))
        {
            prepared["output"] = "file";
        }
        return prepared;
    }
}
