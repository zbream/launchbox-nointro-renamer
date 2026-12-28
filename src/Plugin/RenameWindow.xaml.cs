using System.ComponentModel;
using System.Windows;
using System.Windows.Data;

namespace NoIntroRenamer.Plugin;

/// <summary>Checks the selected ROMs, shows what would change, and renames the ticked ones once confirmed.</summary>
public partial class RenameWindow : Window
{
    private readonly Library _library;
    private readonly IReadOnlyList<RomRequest> _roms;
    private readonly DatPack _pack;
    private readonly RenameLog _log;
    private readonly CancellationTokenSource _closing = new();
    private List<PlanRow> _rows = [];
    private bool _renaming;

    public RenameWindow(Library library, IReadOnlyList<RomRequest> roms, DatPack pack, RenameLog log)
    {
        InitializeComponent();
        (_library, _roms, _pack, _log) = (library, roms, pack, log);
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
            var plans = await Task.Run(() => MakePlans(progress, _closing.Token));
            _rows = [.. plans.OrderBy(p => p.Status switch { PlanStatus.Ready => 0, PlanStatus.CannotRename => 1, _ => 2 })
                .Select(p => new PlanRow(p))];
        }
        catch (OperationCanceledException) { return; }
        catch (Exception e)
        {
            Summary.Text = $"Couldn't check the games: {e.Message}";
            return;
        }

        var view = new ListCollectionView(_rows);
        view.GroupDescriptions.Add(new PropertyGroupDescription(nameof(PlanRow.Group)));
        Rows.ItemsSource = view;
        var ready = _rows.Count(r => r.CanSelect);
        var noSaves = _rows.Count(r => r.Plan.Warnings.Contains(RenamePlanner.NoSavesWarning));
        Summary.Text = ready == 0 ? "None of these can be renamed. Nothing has changed."
            : $"{ready} of {Games(_rows.Count)} can be renamed. Nothing changes until you press Rename."
              + (noSaves > 0 ? $"\n⚠ No saves were found for {noSaves} of them. Check the notes below." : "");
        RenameButton.IsEnabled = ready > 0;
        if (ready == 0) CloseButton.Content = "Close";
        Progress.Visibility = Visibility.Hidden;
        IsReady = true;
    }

    private List<RenamePlan> MakePlans(IProgress<int> progress, CancellationToken cancel)
    {
        var planner = new RenamePlanner(new RomIdentifier(_pack));
        var plans = new List<RenamePlan>();
        foreach (var rom in _roms)
        {
            plans.Add(planner.Plan(rom.Path, rom.Platform, rom.Emulator, rom.OtherRoms, cancel));
            progress.Report(plans.Count);
        }
        return plans;
    }

    private async void OnRename(object sender, RoutedEventArgs e) => await RenameAsync();

    internal async Task RenameAsync()
    {
        var chosen = _rows.Where(r => r.CanSelect && r.IsSelected).ToList();
        if (chosen.Count == 0 || _renaming) return;
        _renaming = true;
        RenameButton.IsEnabled = CloseButton.IsEnabled = false;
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
        CloseButton.IsEnabled = true;
        _renaming = false;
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

    private void OnClose(object sender, RoutedEventArgs e) => Close();

    protected override void OnClosing(CancelEventArgs e)
    {
        e.Cancel = _renaming;
        if (!e.Cancel) _closing.Cancel();
        base.OnClosing(e);
    }

    private static string Games(int count) => count == 1 ? "1 game" : $"{count} games";
}
