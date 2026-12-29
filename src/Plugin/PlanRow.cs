using System.ComponentModel;
using System.IO;

namespace NoIntroRenamer.Plugin;

/// <summary>One game in the confirmation window.</summary>
public sealed class PlanRow(string title, RenamePlan plan) : INotifyPropertyChanged
{
    private string? _outcome;
    private bool _isSelected = plan.Status == PlanStatus.Ready;

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title => title;
    public RenamePlan Plan => plan;

    /// <summary>What the button beside it says, or null for no button.</summary>
    public string? HackAction => _outcome is not null || plan.IsHack is not { } isHack ? null
        : $"{(isHack ? "Remove" : "Add")} {RenamePlanner.HackTag}";

    public bool CanSelect => plan.Status == PlanStatus.Ready && _outcome is null;
    public IReadOnlyList<FolderFiles> Folders { get; } = ListFiles(plan);

    /// <summary>Why it can't be renamed, or that a correct game has no saves.</summary>
    public string? Note => plan.Status switch
    {
        PlanStatus.CannotRename => plan.Message,
        PlanStatus.AlreadyCorrect when plan.HasSaves == false => "No matching saves found.",
        _ => null,
    };

    public string Warnings => string.Join(Environment.NewLine, plan.Warnings.Select(w => "⚠ " + w));

    public RowGroup Group => plan.Status switch
    {
        PlanStatus.Ready => plan.Warnings.Count == 0 ? RowGroup.Ready : RowGroup.ReadyWithWarnings,
        PlanStatus.CannotRename => RowGroup.CannotRename,
        _ => RowGroup.AlreadyCorrect,
    };

    /// <summary>The heading this game is listed under. The window sets it.</summary>
    public RowSection? Section { get; set; }

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            _isSelected = value;
            PropertyChanged?.Invoke(this, new(nameof(IsSelected)));
        }
    }

    /// <summary>What happened after the user confirmed.</summary>
    public string? Outcome
    {
        get => _outcome;
        set
        {
            _outcome = value;
            PropertyChanged?.Invoke(this, new(nameof(Outcome)));
            PropertyChanged?.Invoke(this, new(nameof(CanSelect)));
            PropertyChanged?.Invoke(this, new(nameof(HackAction)));
        }
    }

    // Files that will change, or every file checked if the game is already correct, under the folder they're in.
    // The ROM's own folder comes first.
    private static List<FolderFiles> ListFiles(RenamePlan plan)
    {
        var romFolder = Path.GetDirectoryName(plan.RomPath)!;
        var files = new List<(string Folder, string Line)>();
        if (plan.Status != PlanStatus.Ready)
        {
            files.Add((romFolder, Path.GetFileName(plan.RomPath)));
            if (plan.InnerName is not null) files.Add((romFolder, plan.InnerName));
            files.AddRange(plan.CorrectCompanions.Select(c => (Path.GetDirectoryName(c)!, Path.GetFileName(c))));
            return Group(files);
        }

        if (plan.NewRomPath != plan.RomPath) files.Add((romFolder, Line(plan.RomPath, plan.NewRomPath)));
        if (plan.NewInnerName is not null) files.Add((romFolder, Line(plan.InnerName!, plan.NewInnerName)));
        files.AddRange(plan.Companions.Select(c => (Path.GetDirectoryName(c.From)!, Line(c.From, c.To))));
        return Group(files);

        static List<FolderFiles> Group(List<(string Folder, string Line)> files) =>
            [.. files.GroupBy(f => f.Folder, StringComparer.OrdinalIgnoreCase)
                .Select(g => new FolderFiles(g.Key, string.Join(Environment.NewLine, g.Select(f => f.Line))))];

        static string Line(string from, string to) => $"{Path.GetFileName(from)} → {Path.GetFileName(to)}";
    }
}

/// <summary>A heading in the window, with a checkbox for all of its games.</summary>
public sealed class RowSection : INotifyPropertyChanged
{
    private readonly IReadOnlyList<PlanRow> _rows;

    public RowSection(RowGroup group, IReadOnlyList<PlanRow> rows)
    {
        _rows = rows;
        Title = group switch
        {
            RowGroup.Ready => "Can be renamed",
            RowGroup.ReadyWithWarnings => "Can be renamed (with warnings)",
            RowGroup.CannotRename => "Can't be renamed",
            _ => "Already correct",
        } + $" ({rows.Count})";
        foreach (var row in rows)
        {
            row.Section = this;
            row.PropertyChanged += (_, _) => Refresh();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Title { get; }
    public bool IsExpanded { get; set; } = true;

    /// <summary>False once every game in it has been dealt with, or if none could be renamed.</summary>
    public bool CanSelect => _rows.Any(r => r.CanSelect);

    /// <summary>
    /// Null when only some are ticked. Setting it clears every game if they're all ticked, or ticks them all.
    /// The value itself is ignored, because a checkbox would otherwise go from "some" to "none".
    /// </summary>
    public bool? IsSelected
    {
        get
        {
            var ticked = _rows.Where(r => r.CanSelect).Select(r => r.IsSelected).Distinct().ToList();
            return ticked.Count > 1 ? null : ticked.FirstOrDefault();
        }
        set
        {
            var select = IsSelected != true;
            foreach (var row in _rows.Where(r => r.CanSelect)) row.IsSelected = select;
        }
    }

    private void Refresh()
    {
        PropertyChanged?.Invoke(this, new(nameof(CanSelect)));
        PropertyChanged?.Invoke(this, new(nameof(IsSelected)));
    }
}

/// <summary>The window's sections, in the order they're shown.</summary>
public enum RowGroup
{
    Ready,
    ReadyWithWarnings,
    CannotRename,
    AlreadyCorrect,
}

public sealed record FolderFiles(string Folder, string Files)
{
    public bool CanOpen { get; } = Directory.Exists(Folder);
}
