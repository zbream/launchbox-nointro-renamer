using System.ComponentModel;
using System.IO;

namespace NoIntroRenamer.Plugin;

/// <summary>One ROM in the confirmation window.</summary>
public sealed class PlanRow(RenamePlan plan) : INotifyPropertyChanged
{
    private string? _outcome;

    public event PropertyChangedEventHandler? PropertyChanged;

    public RenamePlan Plan => plan;
    public bool IsSelected { get; set; } = plan.Status == PlanStatus.Ready;
    public bool CanSelect => plan.Status == PlanStatus.Ready && _outcome is null;

    public string Group => plan.Status switch
    {
        PlanStatus.Ready => "Can be renamed",
        PlanStatus.CannotRename => "Can't be renamed",
        _ => "Already correct",
    };

    public string OldName => Path.GetFileName(plan.RomPath);
    public string? NewName => plan.Status == PlanStatus.Ready ? "→ " + Path.GetFileName(plan.NewRomPath) : null;

    public string Details => string.Join(Environment.NewLine, DetailLines());
    public string Warnings => string.Join(Environment.NewLine, plan.Warnings.Select(w => "⚠ " + w));

    /// <summary>What happened after the user confirmed.</summary>
    public string? Outcome
    {
        get => _outcome;
        set
        {
            _outcome = value;
            PropertyChanged?.Invoke(this, new(nameof(Outcome)));
            PropertyChanged?.Invoke(this, new(nameof(CanSelect)));
        }
    }

    private IEnumerable<string> DetailLines()
    {
        if (plan.Status != PlanStatus.Ready) yield return plan.Message;
        if (plan.NewInnerName is not null) yield return $"Inside the zip: → {plan.NewInnerName}";
        var folder = Path.GetDirectoryName(plan.RomPath);
        foreach (var move in plan.Companions)
        {
            var kind = SaveFiles.IsSave(move.From) ? "Save" : "Also";
            var where = Path.GetDirectoryName(move.From) == folder ? "" : $"   (in {Path.GetDirectoryName(move.From)})";
            yield return $"{kind}: {Path.GetFileName(move.From)} → {Path.GetFileName(move.To)}{where}";
        }
    }
}
