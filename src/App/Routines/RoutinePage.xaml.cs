using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace Flect.Routines;

public partial class RoutinePage : UserControl, ISettings
{
    private const long DefaultImageBytes = 1024 * 1024;
    private const long DefaultVideoBytes = 10 * 1024 * 1024;
    private const double LargestScale = 10000;
    private const uint LargestSide = 100000;

    private static readonly RoutineKind[] Kinds =
    [
        RoutineKind.Image, RoutineKind.Video, RoutineKind.Audio,
        RoutineKind.Text, RoutineKind.Pdf, RoutineKind.Font,
    ];

    private readonly List<Draft> _drafts = [];
    private Action? _onClose;
    private long _discordBytes = Flect.Video.VideoPresets.DiscordLimit;

    public RoutinePage()
    {
        InitializeComponent();
        Bubble.Closed += OnBubbleClosed;
    }

    private sealed class Draft
    {
        public required string Id { get; init; }
        public required RoutineKind Kind { get; init; }
        public string Name { get; set; } = string.Empty;
        public List<string> Extensions { get; set; } = [];
        public List<RoutineStep> Steps { get; } = [];
        public Button? StartTile { get; set; }
        public List<Button> StepTiles { get; } = [];
    }

    void ISettings.Load(Preferences settings)
    {
        Dismiss();
        _discordBytes = settings.Video.Presets.CompressDiscord;
        _drafts.Clear();

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var routine in settings.Routines ?? [])
        {
            var id = Routine.IsValidId(routine.Id) && seen.Add(routine.Id) ? routine.Id : Unique(seen);
            var draft = new Draft
            {
                Id = id,
                Kind = routine.Kind,
                Name = routine.Name ?? string.Empty,
                Extensions = RoutineFormats.Normalize(routine.Kind, routine.Extensions ?? []),
            };
            draft.Steps.AddRange((routine.Steps ?? []).Select(RoutineStep.Parse));
            _drafts.Add(draft);
        }
        Render();
    }

    void ISettings.Store(Preferences settings)
    {
        Flush();
        settings.Routines = _drafts.Select(draft => new Routine
        {
            Id = draft.Id,
            Name = draft.Name.Trim(),
            Kind = draft.Kind,
            Extensions = [.. draft.Extensions],
            Steps = draft.Steps.Select(step => step.Verb).ToList(),
        }).ToList();
    }

    private static string Unique(HashSet<string> seen)
    {
        string id;
        do id = Routine.NewId();
        while (!seen.Add(id));
        return id;
    }

    private void Render()
    {
        RoutineList.Children.Clear();
        EmptyText.Visibility = _drafts.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        foreach (var draft in _drafts) RoutineList.Children.Add(Card(draft));
    }

    private Border Card(Draft draft)
    {
        draft.StepTiles.Clear();
        var walk = RoutinePlan.Walk(draft.Kind, draft.Extensions, draft.Steps);
        var body = new StackPanel();

        var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12), LastChildFill = false };
        var remove = new Button { Content = Loc.T("common.remove"), Style = Look("Routine.Delete") };
        remove.Click += (_, _) =>
        {
            _drafts.Remove(draft);
            Render();
        };
        DockPanel.SetDock(remove, Dock.Right);
        header.Children.Add(remove);
        header.Children.Add(NameBox(draft));
        body.Children.Add(header);

        var chain = new WrapPanel();
        var start = StartTile(draft);
        draft.StartTile = start;
        chain.Children.Add(Slot(start));
        for (int index = 0; index < draft.Steps.Count; index++)
        {
            chain.Children.Add(Arrow());
            chain.Children.Add(StepTile(draft, index, walk));
        }
        if (!walk.Final.Ended)
        {
            chain.Children.Add(Arrow());
            chain.Children.Add(AddTile(draft, walk.Final));
        }
        body.Children.Add(chain);

        var notes = Notes(draft, walk);
        if (notes.Children.Count > 0) body.Children.Add(notes);

        return new Border { Style = Look("Routine.Card"), Child = body };
    }

    private FrameworkElement NameBox(Draft draft)
    {
        var single = _drafts.Count <= 1;
        var box = new TextBox
        {
            Text = draft.Name,
            MaxLength = 80,
            IsEnabled = !single,
            ToolTip = Loc.T(single ? "settings.routine.name.single" : "settings.routine.name.hint"),
        };
        ToolTipService.SetShowOnDisabled(box, true);

        var placeholder = new TextBlock
        {
            Text = RoutinePlan.AutoName(draft.Steps),
            IsHitTestVisible = false,
            Margin = new Thickness(9, 0, 9, 0),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Opacity = single ? 0.5 : 1,
            Visibility = draft.Name.Length == 0 ? Visibility.Visible : Visibility.Collapsed,
        };
        placeholder.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");

        box.TextChanged += (_, _) =>
        {
            draft.Name = box.Text;
            placeholder.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        };

        var host = new Grid { Width = 280 };
        host.Children.Add(box);
        host.Children.Add(placeholder);
        return host;
    }

    private Button StartTile(Draft draft)
    {
        var chosen = RoutineFormats.Labels(draft.Kind, draft.Extensions);
        var labels = RoutineFormats.For(draft.Kind)
                                   .Where(entry => chosen.Contains(entry.Label))
                                   .Select(entry => entry.Label)
                                   .ToList();
        var summary = labels.Count switch
        {
            0 => Loc.T("settings.routine.unset"),
            1 => labels[0],
            _ => Loc.T("settings.routine.multiple"),
        };

        var tile = new Button
        {
            Style = Look("Routine.Start"),
            Content = TileContent(RoutineIcons.ForKind(draft.Kind), "Brush.Accent", RoutinePlan.KindName(draft.Kind),
                                  summary, labels.Count == 0 ? "Brush.Danger" : "Brush.Accent", strongParameter: true),
            ToolTip = labels.Count > 1 ? string.Join(", ", labels) : null,
        };
        tile.Click += (_, _) => FormatBubble(tile, draft);
        return tile;
    }

    private FrameworkElement StepTile(Draft draft, int index, PlanWalk walk)
    {
        var step = draft.Steps[index];
        var operation = Operations.Find(step.Action);
        var before = walk.Before[index];
        var parameter = operation is null ? string.Empty : RoutinePlan.Describe(operation, step, before, _discordBytes);

        var tile = new Button
        {
            Style = Look("Routine.Node"),
            Content = TileContent(operation?.Icon ?? "convert", "Brush.Text", operation?.Label ?? step.Action,
                                  parameter, "Brush.TextMuted", strongParameter: false),
        };
        if (!walk.Valid[index]) tile.SetResourceReference(Control.BorderBrushProperty, "Brush.Danger");
        tile.Click += (_, _) => StepBubble(tile, draft, index, before);
        draft.StepTiles.Add(tile);

        var host = new Grid();
        host.Children.Add(tile);
        if (operation?.IsManual(step) == true) host.Children.Add(Badge());

        var tools = Tools(draft, index, walk);
        host.Children.Add(tools);
        host.MouseEnter += (_, _) => tools.Visibility = Visibility.Visible;
        host.MouseLeave += (_, _) => tools.Visibility = Visibility.Collapsed;
        return Slot(host);
    }

    private static FrameworkElement Slot(FrameworkElement content)
    {
        content.Margin = new Thickness(0, 0, 0, 14);
        content.VerticalAlignment = VerticalAlignment.Center;
        return content;
    }

    private static FrameworkElement TileContent(string icon, string iconBrush, string label, string parameter,
                                                string parameterBrush, bool strongParameter)
    {
        var stack = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
        var glyph = RoutineIcons.Create(icon, 24, iconBrush, 1.2);
        glyph.Margin = new Thickness(0, 0, 0, 5);
        stack.Children.Add(glyph);

        stack.Children.Add(new TextBlock
        {
            Text = label,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 98,
        });

        if (parameter.Length > 0)
        {
            var text = new TextBlock
            {
                Text = parameter,
                FontSize = 11,
                Margin = new Thickness(0, 2, 0, 0),
                TextAlignment = TextAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 98,
                FontWeight = strongParameter ? FontWeights.SemiBold : FontWeights.Normal,
                ToolTip = parameter,
            };
            text.SetResourceReference(TextBlock.ForegroundProperty, parameterBrush);
            stack.Children.Add(text);
        }
        return stack;
    }

    private static FrameworkElement Badge()
    {
        var badge = new Border
        {
            Width = 18,
            Height = 18,
            CornerRadius = new CornerRadius(9),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(0, 5, 5, 0),
            IsHitTestVisible = false,
            Child = RoutineIcons.Create("hand", 11, "Brush.Warning", 1.5),
        };
        badge.SetResourceReference(Border.BackgroundProperty, "Brush.WarningSoft");
        return badge;
    }

    private FrameworkElement Tools(Draft draft, int index, PlanWalk walk)
    {
        Button Tool(string glyph, string tip, string style, bool enabled, Action act)
        {
            var button = new Button { Content = glyph, ToolTip = tip, Style = Look(style), IsEnabled = enabled };
            button.Click += (_, _) => act();
            return button;
        }

        bool CanMove(int target)
        {
            if (target < 0 || target >= draft.Steps.Count) return false;
            var moved = Swapped(draft.Steps, index, target);
            return RoutinePlan.Walk(draft.Kind, draft.Extensions, moved).InvalidCount <= walk.InvalidCount;
        }

        void Move(int target)
        {
            (draft.Steps[index], draft.Steps[target]) = (draft.Steps[target], draft.Steps[index]);
            Render();
        }

        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(1) };
        row.Children.Add(Tool("", Loc.T("settings.routine.moveEarlier"), "Routine.Tool", CanMove(index - 1), () => Move(index - 1)));
        row.Children.Add(Tool("", Loc.T("settings.routine.moveLater"), "Routine.Tool", CanMove(index + 1), () => Move(index + 1)));
        row.Children.Add(Tool("", Loc.T("common.remove"), "Routine.ToolDanger", true, () =>
        {
            draft.Steps.RemoveAt(index);
            Render();
        }));

        var frame = new Border
        {
            Child = row,
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(1),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, -12),
            Visibility = Visibility.Collapsed,
            Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Direction = 270, Opacity = 0.12, Color = Colors.Black },
        };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");
        return frame;
    }

    private static List<RoutineStep> Swapped(List<RoutineStep> steps, int first, int second)
    {
        var copy = new List<RoutineStep>(steps);
        (copy[first], copy[second]) = (copy[second], copy[first]);
        return copy;
    }

    private Button AddTile(Draft draft, ChainState state)
    {
        var button = new Button
        {
            Style = Look("Routine.Dashed"),
            Width = 46,
            Height = 46,
            ToolTip = Loc.F("settings.routine.operations", RoutinePlan.KindName(state.Kind)),
            Content = new TextBlock { Text = "", FontSize = 13 },
        };
        ((TextBlock)button.Content).SetResourceReference(TextBlock.FontFamilyProperty, "Font.Symbol");
        ((TextBlock)button.Content).SetBinding(TextBlock.ForegroundProperty,
            new System.Windows.Data.Binding(nameof(Foreground)) { Source = button });
        button.Click += (_, _) => AddBubble(button, draft, state);
        Slot(button);
        return button;
    }

    private static FrameworkElement Arrow()
    {
        var arrow = RoutineIcons.Arrow();
        arrow.Margin = new Thickness(7, 0, 7, 14);
        arrow.VerticalAlignment = VerticalAlignment.Center;
        return arrow;
    }

    private static StackPanel Notes(Draft draft, PlanWalk walk)
    {
        var notes = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
        if (draft.Extensions.Count == 0) notes.Children.Add(Note("stop", "Brush.Danger", Loc.T("settings.routine.note.noFormats")));
        if (draft.Steps.Count == 0) notes.Children.Add(Note("stop", "Brush.TextMuted", Loc.T("settings.routine.note.noSteps")));
        if (!walk.AllValid) notes.Children.Add(Note("warning", "Brush.Danger", Loc.T("settings.routine.note.invalid")));
        if (RoutinePlan.IsManual(draft.Steps)) notes.Children.Add(Note("hand", "Brush.Warning", Loc.T("settings.routine.note.manual")));
        if (walk.Final.Ended) notes.Children.Add(Note("stop", "Brush.TextMuted", Loc.T("settings.routine.note.end")));
        return notes;
    }

    private static FrameworkElement Note(string icon, string brush, string text)
    {
        var row = new DockPanel { Margin = new Thickness(0, 3, 0, 0) };
        var glyph = RoutineIcons.Create(icon, 13, brush, 1.5);
        glyph.Margin = new Thickness(0, 1, 7, 0);
        glyph.VerticalAlignment = VerticalAlignment.Top;
        row.Children.Add(glyph);

        var label = new TextBlock { Text = text, FontSize = 12, TextWrapping = TextWrapping.Wrap };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
        row.Children.Add(label);
        return row;
    }

    private void OnNewRoutine(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel();
        panel.Children.Add(Heading(Loc.T("settings.routine.pickKind")));

        var grid = new UniformGrid { Columns = 3, Margin = new Thickness(0, 4, -8, -8) };
        foreach (var kind in Kinds)
        {
            var tile = new Button
            {
                Style = Look("Routine.Kind"),
                Content = TileContent(RoutineIcons.ForKind(kind), "Brush.Text", RoutinePlan.KindName(kind),
                                      string.Empty, "Brush.TextMuted", strongParameter: false),
            };
            tile.Click += (_, _) =>
            {
                var draft = new Draft { Id = Unique([.. _drafts.Select(existing => existing.Id)]), Kind = kind };
                _drafts.Add(draft);
                Dismiss();
                Render();
                Later(() =>
                {
                    if (draft.StartTile is { } start)
                    {
                        start.BringIntoView();
                        FormatBubble(start, draft);
                    }
                });
            };
            grid.Children.Add(tile);
        }
        panel.Children.Add(grid);
        Open(NewButton, panel, null);
    }

    private void FormatBubble(Button anchor, Draft draft)
    {
        var entries = RoutineFormats.For(draft.Kind);
        var chosen = new HashSet<string>(draft.Extensions, StringComparer.OrdinalIgnoreCase);
        var boxes = new List<(CheckBox Box, FormatEntry Entry)>();

        var wide = entries.Count > 12;
        var panel = new StackPanel { Width = wide ? 540 : 400 };
        panel.Children.Add(Heading(Loc.F("settings.routine.formats", RoutinePlan.KindName(draft.Kind))));
        panel.Children.Add(Hint(Loc.T("settings.routine.formats.hint")));

        var grid = new UniformGrid { Columns = wide ? 5 : 3 };
        foreach (var entry in entries)
        {
            var text = new TextBlock();
            text.Inlines.Add(new Run(entry.Label));
            if (entry.Extensions.Count > 1)
            {
                var aliases = new Run(" " + string.Join(" ", entry.Extensions.Select(extension => "." + extension))) { FontSize = 10.5 };
                aliases.SetResourceReference(TextElement.ForegroundProperty, "Brush.TextMuted");
                text.Inlines.Add(aliases);
            }

            var box = new CheckBox
            {
                Style = Look("CheckBox.Box"),
                Content = text,
                IsChecked = entry.Extensions.Any(chosen.Contains),
                Margin = new Thickness(0, 3, 12, 3),
            };
            boxes.Add((box, entry));
            grid.Children.Add(box);
        }
        panel.Children.Add(new ScrollViewer
        {
            Content = grid,
            MaxHeight = 236,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        });

        var footer = Footer(out var left, out var ok);
        left.Children.Add(Link(Loc.T("settings.general.menu.all"), () => boxes.ForEach(pair => pair.Box.IsChecked = true)));
        left.Children.Add(Link(Loc.T("settings.general.menu.none"), () => boxes.ForEach(pair => pair.Box.IsChecked = false)));
        ok.Click += (_, _) => Bubble.IsOpen = false;
        panel.Children.Add(footer);

        Open(anchor, panel, () =>
        {
            draft.Extensions = boxes.Where(pair => pair.Box.IsChecked == true)
                                    .SelectMany(pair => pair.Entry.Extensions)
                                    .ToList();
            Render();
        });
    }

    private void AddBubble(Button anchor, Draft draft, ChainState state)
    {
        var panel = new StackPanel { MinWidth = 236 };
        panel.Children.Add(Hint(Loc.F("settings.routine.operations", RoutinePlan.KindName(state.Kind)), bottom: 4));

        foreach (var operation in Operations.For(state))
        {
            if (operation.Parameter == StepParameter.Target && operation.Targets(state).Count == 0) continue;

            var row = new DockPanel();
            var glyph = RoutineIcons.Create(operation.Icon, 16, "Brush.Text", 1.3);
            glyph.Margin = new Thickness(0, 0, 10, 0);
            row.Children.Add(glyph);

            if (Marker(operation, state) is { } tag)
            {
                var label = new TextBlock { Text = tag.Text, FontSize = 11, Margin = new Thickness(16, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
                label.SetResourceReference(TextBlock.ForegroundProperty, tag.Brush);
                DockPanel.SetDock(label, Dock.Right);
                row.Children.Add(label);
            }
            row.Children.Add(new TextBlock { Text = operation.Label, VerticalAlignment = VerticalAlignment.Center });

            var item = new Button { Style = Look("Routine.MenuItem"), Content = row };
            item.Click += (_, _) =>
            {
                draft.Steps.Add(operation.Default(state));
                Dismiss();
                Render();
                if (operation.Parameter == StepParameter.None) return;
                Later(() =>
                {
                    var index = draft.Steps.Count - 1;
                    if (index < draft.StepTiles.Count) StepBubble(draft.StepTiles[index], draft, index, state);
                });
            };
            panel.Children.Add(item);
        }
        Open(anchor, panel, null);
    }

    private static (string Text, string Brush)? Marker(Operation operation, ChainState state)
    {
        if (operation.Manual) return (Loc.T("settings.routine.tag.manual"), "Brush.Warning");

        var outcomes = operation.Parameter == StepParameter.Target
            ? operation.Targets(state).Select(target =>
              {
                  var step = new RoutineStep(operation.Action);
                  step["to"] = target;
                  return operation.Next(state, step);
              }).ToList()
            : [operation.Next(state, operation.Default(state))];

        if (outcomes.Count > 0 && outcomes.All(outcome => outcome.Ended))
        {
            return (Loc.T("settings.routine.tag.last"), "Brush.TextMuted");
        }

        var kinds = outcomes.Select(outcome => outcome.Kind).Distinct().ToList();
        if (kinds.Count == 1 && kinds[0] != state.Kind)
        {
            return (Loc.F("settings.routine.becomes", RoutinePlan.KindName(kinds[0])), "Brush.TextMuted");
        }
        return null;
    }

    private void StepBubble(Button anchor, Draft draft, int index, ChainState before)
    {
        var step = draft.Steps[index];
        var operation = Operations.Find(step.Action);

        var panel = new StackPanel { MinWidth = 260 };
        panel.Children.Add(Heading(operation?.Label ?? step.Action));

        Action commit = operation?.Parameter switch
        {
            StepParameter.Target => TargetEditor(panel, operation, step, before),
            StepParameter.Bytes => BytesEditor(panel, step, video: false),
            StepParameter.VideoBytes => BytesEditor(panel, step, video: true),
            StepParameter.Scale => ScaleEditor(panel, step),
            StepParameter.Angle => AngleEditor(panel, step),
            _ => InfoEditor(panel, operation),
        };

        var footer = Footer(out var left, out var ok);
        var remove = new Button { Content = Loc.T("common.remove"), Style = Look("Routine.Delete") };
        remove.Click += (_, _) =>
        {
            draft.Steps.RemoveAt(index);
            Dismiss();
            Render();
        };
        left.Children.Add(remove);
        ok.Click += (_, _) => Bubble.IsOpen = false;
        panel.Children.Add(footer);

        Open(anchor, panel, () =>
        {
            commit();
            Render();
        });
    }

    private static Action TargetEditor(StackPanel panel, Operation operation, RoutineStep step, ChainState before)
    {
        var targets = operation.Targets(before).ToList();
        var current = (step["to"] ?? string.Empty).ToUpperInvariant();
        if (current.Length > 0 && !targets.Contains(current, StringComparer.OrdinalIgnoreCase)) targets.Insert(0, current);

        var combo = new ComboBox { Width = 170 };
        Binding.FillText(combo, targets.Select(target => (target, Operations.TargetLabel(operation.Action, target))));
        Binding.Select(combo, current);
        panel.Children.Add(Row(Loc.T("settings.routine.target"), combo));

        return () =>
        {
            if (Binding.Selected<string?>(combo, null) is { Length: > 0 } value) step["to"] = value;
        };
    }

    private Action BytesEditor(StackPanel panel, RoutineStep step, bool video)
    {
        var group = Guid.NewGuid().ToString("N");
        var discord = video
            ? new RadioButton { GroupName = group, Content = Loc.F("settings.routine.discord", RoutinePlan.Size(_discordBytes)) }
            : null;
        var fixedSize = new RadioButton { GroupName = group, Content = Loc.T("settings.routine.size"), VerticalAlignment = VerticalAlignment.Center };
        var ask = new RadioButton { GroupName = group, Content = Loc.T("settings.routine.askEachTime") };
        var field = new TextBox { Width = 110, Margin = new Thickness(12, 0, 0, 0) };
        field.GotKeyboardFocus += (_, _) => fixedSize.IsChecked = true;

        var fallback = video ? DefaultVideoBytes : DefaultImageBytes;
        var stored = long.TryParse(step["bytes"], NumberStyles.Integer, CultureInfo.InvariantCulture, out var bytes) && bytes > 0
            ? bytes
            : fallback;
        field.Text = RoutinePlan.Size(stored);

        if (discord is not null && string.Equals(step["preset"], "discord", StringComparison.OrdinalIgnoreCase)) discord.IsChecked = true;
        else if (string.Equals(step["bytes"], "custom", StringComparison.OrdinalIgnoreCase)) ask.IsChecked = true;
        else fixedSize.IsChecked = true;

        if (discord is not null) panel.Children.Add(Option(discord));
        var sized = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 5, 0, 5) };
        sized.Children.Add(fixedSize);
        sized.Children.Add(field);
        panel.Children.Add(sized);
        panel.Children.Add(Option(ask));

        return () =>
        {
            if (discord?.IsChecked == true)
            {
                step["bytes"] = null;
                step["preset"] = "discord";
                return;
            }
            step["preset"] = null;
            if (ask.IsChecked == true)
            {
                step["bytes"] = "custom";
                return;
            }
            var value = Flect.Display.Format.TryParseBytes(field.Text, out var parsed) && parsed > 0 ? parsed : stored;
            step["bytes"] = value.ToString(CultureInfo.InvariantCulture);
        };
    }

    private static Action ScaleEditor(StackPanel panel, RoutineStep step)
    {
        var group = Guid.NewGuid().ToString("N");
        var percent = new RadioButton { GroupName = group, Content = Loc.T("settings.routine.scale"), VerticalAlignment = VerticalAlignment.Center, MinWidth = 70 };
        var pixels = new RadioButton { GroupName = group, Content = Loc.T("settings.routine.pixels"), VerticalAlignment = VerticalAlignment.Center, MinWidth = 70 };
        var ask = new RadioButton { GroupName = group, Content = Loc.T("settings.routine.askEachTime") };

        var scaleField = new TextBox { Width = 70, Margin = new Thickness(8, 0, 6, 0) };
        var widthField = new TextBox { Width = 70, Margin = new Thickness(8, 0, 6, 0) };
        var heightField = new TextBox { Width = 70, Margin = new Thickness(6, 0, 6, 0) };
        var keep = new CheckBox { Content = Loc.T("settings.routine.keepAspect"), Margin = new Thickness(24, 2, 0, 4) };
        scaleField.GotKeyboardFocus += (_, _) => percent.IsChecked = true;
        widthField.GotKeyboardFocus += (_, _) => pixels.IsChecked = true;
        heightField.GotKeyboardFocus += (_, _) => pixels.IsChecked = true;

        var storedScale = double.TryParse(step["scale"], NumberStyles.Float, CultureInfo.InvariantCulture, out var scale) && scale > 0 ? scale : 50;
        scaleField.Text = storedScale.ToString("0.##", CultureInfo.CurrentCulture);
        widthField.Text = Side(step["w"]);
        heightField.Text = Side(step["h"]);
        keep.IsChecked = step["keep"] != "0";

        if (!string.IsNullOrEmpty(step["w"]) || !string.IsNullOrEmpty(step["h"])) pixels.IsChecked = true;
        else if (string.Equals(step["scale"], "custom", StringComparison.OrdinalIgnoreCase)) ask.IsChecked = true;
        else percent.IsChecked = true;

        var first = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 5) };
        first.Children.Add(percent);
        first.Children.Add(scaleField);
        first.Children.Add(Muted("%"));
        panel.Children.Add(first);

        var second = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 0) };
        second.Children.Add(pixels);
        second.Children.Add(widthField);
        second.Children.Add(Muted("×"));
        second.Children.Add(heightField);
        second.Children.Add(Muted("px"));
        panel.Children.Add(second);
        panel.Children.Add(keep);
        panel.Children.Add(Option(ask));

        return () =>
        {
            if (ask.IsChecked == true)
            {
                Clear(step, "w", "h", "keep");
                step["scale"] = "custom";
                return;
            }
            if (pixels.IsChecked == true)
            {
                var width = ReadSide(widthField.Text);
                var height = ReadSide(heightField.Text);
                if (width == 0 && height == 0) return;
                step["scale"] = null;
                step["w"] = width.ToString(CultureInfo.InvariantCulture);
                step["h"] = height.ToString(CultureInfo.InvariantCulture);
                step["keep"] = keep.IsChecked == true ? "1" : "0";
                return;
            }
            Clear(step, "w", "h", "keep");
            var value = double.TryParse(scaleField.Text.Trim().TrimEnd('%'), NumberStyles.Float, CultureInfo.CurrentCulture, out var parsed) &&
                        parsed > 0 && parsed <= LargestScale
                ? parsed
                : storedScale;
            step["scale"] = value.ToString("0.####", CultureInfo.InvariantCulture);
        };

        static string Side(string? value) => string.IsNullOrEmpty(value) || value == "0" ? string.Empty : value;
    }

    private static Action AngleEditor(StackPanel panel, RoutineStep step)
    {
        var stored = double.TryParse(step["deg"], NumberStyles.Float, CultureInfo.InvariantCulture, out var degrees) && double.IsFinite(degrees)
            ? degrees
            : 90;
        var field = new TextBox { Width = 80, Text = stored.ToString("0.##", CultureInfo.CurrentCulture) };

        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(field);
        row.Children.Add(Muted(Loc.T("settings.routine.clockwise")));
        panel.Children.Add(Row(Loc.T("settings.routine.angle"), row));

        return () =>
        {
            if (double.TryParse(field.Text.Trim().TrimEnd('°'), NumberStyles.Float, CultureInfo.CurrentCulture, out var value) &&
                double.IsFinite(value))
            {
                step["deg"] = value.ToString("0.####", CultureInfo.InvariantCulture);
            }
        };
    }

    private static Action InfoEditor(StackPanel panel, Operation? operation)
    {
        var key = operation?.Manual == true ? "settings.routine.manualInfo" : "settings.routine.noOptions";
        var text = Hint(Loc.T(key), bottom: 0);
        text.MaxWidth = 300;
        panel.Children.Add(text);
        return () => { };
    }

    private static void Clear(RoutineStep step, params string[] keys)
    {
        foreach (var key in keys) step[key] = null;
    }

    private static uint ReadSide(string text) =>
        uint.TryParse(text.Trim(), NumberStyles.None, CultureInfo.CurrentCulture, out var value) && value <= LargestSide ? value : 0;

    private void Open(FrameworkElement anchor, UIElement content, Action? onClose)
    {
        Dismiss();

        var frame = new Border
        {
            Child = content,
            Padding = new Thickness(14, 12, 14, 12),
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(1),
            Margin = new Thickness(12),
            Effect = new DropShadowEffect { BlurRadius = 18, ShadowDepth = 3, Direction = 270, Opacity = 0.18, Color = Colors.Black },
        };
        frame.SetResourceReference(Border.BackgroundProperty, "Brush.Surface");
        frame.SetResourceReference(Border.BorderBrushProperty, "Brush.Border");

        Bubble.Child = frame;
        Bubble.PlacementTarget = anchor;
        _onClose = onClose;
        Bubble.IsOpen = true;
    }

    private void Flush()
    {
        var pending = _onClose;
        _onClose = null;
        if (Bubble.IsOpen) Bubble.IsOpen = false;
        pending?.Invoke();
    }

    private void Dismiss()
    {
        _onClose = null;
        if (Bubble.IsOpen) Bubble.IsOpen = false;
    }

    private void OnBubbleClosed(object? sender, EventArgs e)
    {
        var pending = _onClose;
        _onClose = null;
        Bubble.Child = null;
        pending?.Invoke();
    }

    private void Later(Action action) => Dispatcher.BeginInvoke(DispatcherPriority.Loaded, action);

    private Style Look(string key) => (Style)FindResource(key);

    private DockPanel Footer(out StackPanel left, out Button ok)
    {
        var footer = new DockPanel { Margin = new Thickness(0, 14, 0, 0), LastChildFill = false };
        ok = new Button { Content = Loc.T("common.ok"), Style = Look("Routine.Compact") };
        DockPanel.SetDock(ok, Dock.Right);
        footer.Children.Add(ok);

        left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        footer.Children.Add(left);
        return footer;
    }

    private Button Link(string text, Action act)
    {
        var link = new Button { Content = text, Style = Look("Routine.Link") };
        link.Click += (_, _) => act();
        return link;
    }

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontSize = 13,
        FontWeight = FontWeights.SemiBold,
        Margin = new Thickness(0, 0, 0, 8),
    };

    private static TextBlock Hint(string text, double bottom = 10)
    {
        var hint = new TextBlock
        {
            Text = text,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, -2, 0, bottom),
        };
        hint.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
        return hint;
    }

    private static TextBlock Muted(string text)
    {
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
        label.SetResourceReference(TextBlock.ForegroundProperty, "Brush.TextMuted");
        return label;
    }

    private static FrameworkElement Option(RadioButton option)
    {
        option.Margin = new Thickness(0, 5, 0, 5);
        return option;
    }

    private static FrameworkElement Row(string label, FrameworkElement input)
    {
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var caption = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0), MinWidth = 64 };
        row.Children.Add(caption);
        row.Children.Add(input);
        input.HorizontalAlignment = HorizontalAlignment.Left;
        return row;
    }
}
