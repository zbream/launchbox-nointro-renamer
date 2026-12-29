using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Data;

namespace NoIntroRenamer.Plugin;

/// <summary>Checks the selected ROMs, shows what would change, and renames the ticked ones once confirmed.</summary>
public partial class RenameWindow : Window
{
    private readonly Library _library;
    private readonly IReadOnlyList<RomRequest> _roms;
    private readonly string _lists;
    private readonly RenameLog _log;
    private readonly CancellationTokenSource _closing = new();
    private readonly List<PlanRow> _rows = [];
    private RenamePlanner? _planner;
    private bool _renaming;
    private string? _result; // of the last rename

    public RenameWindow(Library library, IReadOnlyList<RomRequest> roms, string lists, RenameLog log)
    {
        InitializeComponent();
        Theme.Apply(this, RenameButton);
        (_library, _roms, _lists, _log) = (library, roms, lists, log);
        Loaded += async (_, _) => await CheckAsync();
    }

    /// <summary>Done checking, and waiting for the user.</summary>
    internal bool IsReady { get; private set; }

    private async Task CheckAsync()
    {
        Summary.Text = $"Checking {Games(_roms.Count)}...";
        Progress.Maximum = Math.Max(1, _roms.Count);
        var progress = new Progress<int>(done => Progress.Value = done);
        try
        {
            var rows = await Task.Run(() => MakeRows(progress, _closing.Token));
            _rows.AddRange(rows.OrderBy(r => r.Group));
            foreach (var row in _rows) row.PropertyChanged += (_, _) => UpdateRenameButton();
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            Summary.Text = $"Couldn't check the games: {e.Message}";
            return;
        }

        MakeSections();
        var view = new ListCollectionView(_rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PlanRow.Section)));
        Rows.ItemsSource = view;
        ShowSummary();
        Progress.Visibility = Visibility.Hidden;
        IsReady = true;
    }

    private void ShowSummary()
    {
        var ready = _rows.Count(r => r.CanSelect);
        Summary.Text = ready == 0 && _result is not null ? _result : Summarize(
            ready, _rows.Count(r => r.Group == RowGroup.AlreadyCorrect), _rows.Count(r => r.Group == RowGroup.NotRecognised), _rows.Count);
        CloseButton.Content = ready == 0 ? "Close" : "Cancel";
        UpdateRenameButton();
    }

    private void MakeSections()
    {
        var collapsed = _rows.Where(r => r.Section is { IsExpanded: false }).Select(r => r.Group).ToHashSet();
        foreach (var group in _rows.GroupBy(r => r.Group))
            _ = new RowSection(group.Key, [.. group]) { IsExpanded = !collapsed.Contains(group.Key) };
    }

    private List<PlanRow> MakeRows(IProgress<int> progress, CancellationToken cancel)
    {
        var planner = _planner = new RenamePlanner(new RomIdentifier(DatPack.Load(_lists, cancel)));
        var rows = new List<PlanRow>();
        foreach (var rom in _roms)
        {
            rows.Add(new PlanRow(rom.Title, planner.Plan(rom.Path, rom.Emulator, rom.OtherRoms, cancel)));
            progress.Report(rows.Count);
        }
        return rows;
    }

    private void OnCustomName(object sender, RoutedEventArgs e)
    {
        var row = (PlanRow)((FrameworkElement)sender).DataContext;
        var window = new CustomNameWindow(this, row.Plan);
        if (window.ShowDialog() == true) ChangeName(row, window.ChosenName);
    }

    /// <summary>Changes the plan's name, and moves the game to the section it now belongs in. Renames nothing.</summary>
    private void ChangeName(PlanRow row, string name)
    {
        if (_renaming) return;
        try
        {
            var rom = _roms.First(r => r.Path == row.Plan.RomPath);
            var changed = new PlanRow(row.Title, _planner!.PlanCustomName(row.Plan, name, rom.Emulator, rom.OtherRoms));
            changed.PropertyChanged += (_, _) => UpdateRenameButton();

            var order = _roms.Index().ToDictionary(r => r.Item.Path, r => r.Index);
            var rows = _rows.Select(r => r == row ? changed : r).OrderBy(r => r.Group).ThenBy(r => order[r.Plan.RomPath]).ToList();
            _rows.Clear();
            _rows.AddRange(rows);
            MakeSections();
            ((ListCollectionView)Rows.ItemsSource).Refresh();
            ShowSummary();
        }
        catch (Exception error) // such as the folder having gone. It would otherwise crash LaunchBox
        {
            MessageBox.Show(this, error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async void OnRename(object sender, RoutedEventArgs e) => await RenameAsync();

    internal async Task RenameAsync()
    {
        var chosen = _rows.Where(r => r.CanSelect && r.IsSelected).ToList();
        if (chosen.Count == 0 || _renaming) return;
        _renaming = true;
        UpdateRenameButton();
        Rows.IsEnabled = CloseButton.IsEnabled = false;
        Progress.Visibility = Visibility.Visible;
        (Progress.Maximum, Progress.Value) = (chosen.Count, 0);

        var renamed = 0;
        foreach (var row in chosen)
        {
            Summary.Text = $"Renaming {Progress.Value + 1} of {chosen.Count}...";
            try
            {
                var leftover = await RenameOneAsync(row.Plan);
                row.Outcome = "✓ Renamed" + (leftover is null ? "" : $". The old zip couldn't be deleted: {leftover}");
                renamed++;
            }
            catch (Exception error)
            {
                row.Outcome = $"✗ Not renamed: {error.Message}";
            }
            Progress.Value++;
        }

        Summary.Text = _result = renamed == chosen.Count ? $"Renamed {Games(renamed)}."
            : $"Renamed {renamed} of {Games(chosen.Count)}. See the notes below for the rest.";
        Progress.Visibility = Visibility.Hidden;
        CloseButton.Content = "Close";
        Rows.IsEnabled = CloseButton.IsEnabled = true;
        _renaming = false;
        UpdateRenameButton();
    }

    /// <returns>The old zip's path if it couldn't be deleted.</returns>
    private async Task<string?> RenameOneAsync(RenamePlan plan)
    {
        try
        {
            _log.Starting(plan);
            using var transaction = await Task.Run(() => RenameTransaction.Apply(plan));
            _library.Update(plan); // if this fails, disposing the transaction puts the files back
            var leftover = transaction.Commit();
            _log.Finished(plan);
            return leftover;
        }
        catch (Exception e)
        {
            _log.Failed(plan, e);
            throw;
        }
    }

    private void UpdateRenameButton() => RenameButton.IsEnabled = !_renaming && _rows.Any(r => r.CanSelect && r.IsSelected);

    private void OnOpenFolder(object sender, RoutedEventArgs e)
    {
        var folder = ((FolderFiles)((FrameworkContentElement)sender).DataContext).Folder;
        try
        {
            Process.Start(new ProcessStartInfo(folder) { UseShellExecute = true })?.Dispose();
        }
        catch (Win32Exception error)
        {
            MessageBox.Show(this, error.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = _renaming;
        if (!e.Cancel) _closing.Cancel();
        base.OnClosing(e);
    }

    internal static string Summarize(int ready, int correct, int unknown, int total)
    {
        if (ready > 0) return $"{ready} of {Games(total)} can be renamed. Nothing changes until you press Rename.";
        if (correct == total) return total == 1 ? "This game is already correct." : $"All {total} games are already correct.";
        if (unknown == total) return total == 1 ? "This game isn't recognized." : "None of these games are recognized.";
        var others = total - correct - unknown;
        if (others == total) return total == 1 ? "This game can't be renamed." : "None of these games can be renamed.";

        string?[] all =
        [
            correct > 0 ? $"{correct} already correct" : null,
            unknown > 0 ? $"{unknown} not recognized" : null,
            others > 0 ? $"{others} can't be renamed" : null,
        ];
        var parts = all.OfType<string>().ToList();
        return $"{string.Join(", ", parts.SkipLast(1))}{(parts.Count > 2 ? "," : "")} and {parts[^1]}.";
    }

    private static string Games(int count) => count == 1 ? "1 game" : $"{count} games";
}
