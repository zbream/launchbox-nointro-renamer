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
    private List<PlanRow> _rows = [];
    private bool _renaming;

    public RenameWindow(Library library, IReadOnlyList<RomRequest> roms, string lists, RenameLog log)
    {
        InitializeComponent();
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
            _rows = [.. rows.OrderBy(r => r.Group)];
            foreach (var group in _rows.GroupBy(r => r.Group)) _ = new RowSection(group.Key, [.. group]);
            foreach (var row in _rows) row.PropertyChanged += (_, _) => UpdateRenameButton();
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            Summary.Text = $"Couldn't check the games: {e.Message}";
            return;
        }

        var view = new ListCollectionView(_rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PlanRow.Section)));
        Rows.ItemsSource = view;
        var ready = _rows.Count(r => r.CanSelect);
        Summary.Text = Summarize(ready, _rows.Count(r => r.Group == RowGroup.AlreadyCorrect), _rows.Count);
        UpdateRenameButton();
        if (ready == 0) CloseButton.Content = "Close";
        Progress.Visibility = Visibility.Hidden;
        IsReady = true;
    }

    private List<PlanRow> MakeRows(IProgress<int> progress, CancellationToken cancel)
    {
        var planner = new RenamePlanner(new RomIdentifier(DatPack.Load(_lists, cancel)));
        var rows = new List<PlanRow>();
        foreach (var rom in _roms)
        {
            rows.Add(new PlanRow(rom.Title, planner.Plan(rom.Path, rom.Emulator, rom.OtherRoms, cancel)));
            progress.Report(rows.Count);
        }
        return rows;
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

        Summary.Text = renamed == chosen.Count ? $"Renamed {Games(renamed)}."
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

    internal static string Summarize(int ready, int correct, int total)
    {
        if (ready > 0) return $"{ready} of {Games(total)} can be renamed. Nothing changes until you press Rename.";
        if (correct == 0) return total == 1 ? "This game can't be renamed." : "None of these games can be renamed.";
        if (correct < total) return $"{correct} already correct, {total - correct} can't be renamed.";
        return total == 1 ? "This game is already correct." : $"All {total} games are already correct.";
    }

    private static string Games(int count) => count == 1 ? "1 game" : $"{count} games";
}
