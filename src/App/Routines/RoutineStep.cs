namespace Flect.Routines;

internal sealed class RoutineStep
{
    private readonly List<KeyValuePair<string, string>> _values;

    public RoutineStep(string action, IEnumerable<KeyValuePair<string, string>>? values = null)
    {
        Action = action;
        _values = values is null ? [] : [.. values];
    }

    public string Action { get; }

    public string? this[string key]
    {
        get
        {
            foreach (var pair in _values)
            {
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) return pair.Value;
            }
            return null;
        }
        set
        {
            var index = _values.FindIndex(pair => string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase));
            if (value is null)
            {
                if (index >= 0) _values.RemoveAt(index);
                return;
            }
            if (index >= 0) _values[index] = new(key, value);
            else _values.Add(new(key, value));
        }
    }

    public string Verb => _values.Count == 0
        ? Action
        : Action + "?" + string.Join('&', _values.Select(pair => $"{pair.Key}={pair.Value}"));

    public RoutineStep Clone() => new(Action, _values);

    public static RoutineStep Parse(string verb)
    {
        var query = (verb ?? string.Empty).Trim().Split('?', 2);
        var values = new List<KeyValuePair<string, string>>();
        if (query.Length == 2)
        {
            foreach (var pair in query[1].Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split('=', 2);
                values.Add(new(parts[0], parts.Length == 2 ? parts[1] : string.Empty));
            }
        }
        return new RoutineStep(query[0], values);
    }
}
