using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;

namespace Flect.Pdf;

public partial class Sequence : Window
{
    private readonly List<int> _order;
    private readonly IReadOnlyList<(string Name, string Detail)> _items;
    private readonly ObservableCollection<SequenceRow> _rows = [];

    private Sequence(IReadOnlyList<(string Name, string Detail)> items, string titleKey, string bodyKey, string acceptKey)
    {
        _items = items;
        _order = [.. Enumerable.Range(0, items.Count)];
        InitializeComponent();
        Title = $"{Branding.Name} - {Loc.T(titleKey)}";
        HeadingText.Text = Loc.T(titleKey);
        BodyText.Text = Loc.T(bodyKey);
        AcceptButton.Content = Loc.T(acceptKey);
        RowList.ItemsSource = _rows;
        Refresh(0);
    }

    internal static IReadOnlyList<string>? Ask(IEnumerable<string> paths)
    {
        var list = paths.ToList();
        return Ask(list, path => (Path.GetFileName(path), path), "dialog.pdfOrder.title", "dialog.pdfOrder.body", "menu.pdf.merge");
    }

    internal static IReadOnlyList<T>? Ask<T>(IReadOnlyList<T> items, Func<T, (string Name, string Detail)> describe, string titleKey, string bodyKey, string acceptKey)
    {
        var dialog = new Sequence([.. items.Select(describe)], titleKey, bodyKey, acceptKey);
        return dialog.ShowDialog() == true ? [.. dialog._order.Select(index => items[index])] : null;
    }

    private void Refresh(int selected)
    {
        _rows.Clear();
        for (int index = 0; index < _order.Count; index++)
        {
            var (name, detail) = _items[_order[index]];
            _rows.Add(new SequenceRow((index + 1).ToString(CultureInfo.CurrentCulture), name, detail));
        }

        RowList.SelectedIndex = selected;
        if (RowList.SelectedItem is not null) RowList.ScrollIntoView(RowList.SelectedItem);
        UpdateButtons();
    }

    private void Move(int offset)
    {
        int from = RowList.SelectedIndex;
        int to = from + offset;
        if (from < 0 || to < 0 || to >= _order.Count) return;

        (_order[from], _order[to]) = (_order[to], _order[from]);
        Refresh(to);
    }

    private void UpdateButtons()
    {
        int index = RowList.SelectedIndex;
        UpButton.IsEnabled = index > 0;
        DownButton.IsEnabled = index >= 0 && index < _order.Count - 1;
    }

    private void OnSelectionChanged(object sender, SelectionChangedEventArgs e) => UpdateButtons();

    private void OnUp(object sender, RoutedEventArgs e) => Move(-1);

    private void OnDown(object sender, RoutedEventArgs e) => Move(1);

    private void OnAccept(object sender, RoutedEventArgs e) => DialogResult = true;

    private void OnCancel(object sender, RoutedEventArgs e) => DialogResult = false;
}
