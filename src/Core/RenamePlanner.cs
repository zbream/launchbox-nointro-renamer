namespace NoIntroRenamer;

public enum PlanStatus
{
    Ready,
    AlreadyCorrect,
    CannotRename,
}

public sealed record FileMove(string From, string To);

/// <summary>Everything that would change for one ROM. Making a plan changes nothing.</summary>
public sealed record RenamePlan(string RomPath, PlanStatus Status, string Message)
{
    public string NewRomPath { get; init; } = RomPath;

    /// <summary>The name of the file inside the zip, if the ROM is one.</summary>
    public string? InnerName { get; init; }

    /// <summary>The new name for the file inside the zip, or null when it needs no change.</summary>
    public string? NewInnerName { get; init; }

    public IReadOnlyList<FileMove> Companions { get; init; } = [];

    /// <summary>Saves and other files that belong to the ROM and already have the right name.</summary>
    public IReadOnlyList<string> CorrectCompanions { get; init; } = [];

    /// <summary>Whether any save was found, or null when the emulator doesn't name them after the file.</summary>
    public bool? HasSaves { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed class RenamePlanner(RomIdentifier identifier)
{
    public const string NoSavesWarning = "No matching saves found. You may need to rename them yourself.";

    // Paths that earlier games in this batch will use, so two copies of a game can't both take the name.
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="otherRoms">Other ROMs in the library that share this ROM's folder or emulator.</param>
    public RenamePlan Plan(
        string romPath, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms, CancellationToken cancel = default)
    {
        // The lists include program files for PC games, which must keep their names to work.
        if (emulator.ExePath is null) return new(romPath, PlanStatus.CannotRename, "This game doesn't use an emulator.");

        var found = identifier.Identify(romPath, cancel);
        if (found.Status != IdentifyStatus.Matched) return new(romPath, PlanStatus.CannotRename, Explain(found));

        var name = found.Names[0];
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return new(romPath, PlanStatus.CannotRename, $"Windows doesn't allow the name \"{name}\".");

        var folder = Path.GetDirectoryName(romPath)!;
        var newRomPath = Path.Combine(folder, name + Path.GetExtension(romPath));
        var newInnerName = found.InnerName is null ? null : name + Path.GetExtension(found.InnerName);
        if (newInnerName == found.InnerName) newInnerName = null;

        var warnings = new List<string>();
        var (companions, correct) = FindCompanions(romPath, found.InnerName, name, emulator, otherRoms, warnings);
        bool? hasSaves = emulator.Naming == SaveNaming.NotFileName ? null : companions.Select(c => c.From).Concat(correct).Any(SaveFiles.IsSave);

        if (newRomPath == romPath && newInnerName is null)
        {
            return new(romPath, PlanStatus.AlreadyCorrect, "Already has its standard name.")
            {
                InnerName = found.InnerName, CorrectCompanions = correct, HasSaves = hasSaves,
            };
        }

        var moves = companions.Prepend(new FileMove(romPath, newRomPath)).ToList();
        foreach (var move in moves)
        {
            var isSameFile = move.From.Equals(move.To, StringComparison.OrdinalIgnoreCase); // only capital letters change
            if ((!isSameFile && Path.Exists(move.To)) || _taken.Contains(move.To))
                return new(romPath, PlanStatus.CannotRename, $"There is already a file named \"{Path.GetFileName(move.To)}\".") { NewRomPath = newRomPath };
        }
        _taken.UnionWith(moves.Select(m => m.To));

        if (hasSaves == false) warnings.Add(NoSavesWarning);

        return new(romPath, PlanStatus.Ready, "Can be renamed.")
        {
            NewRomPath = newRomPath, InnerName = found.InnerName, NewInnerName = newInnerName, Companions = companions,
            CorrectCompanions = correct, HasSaves = hasSaves, Warnings = warnings,
        };
    }

    private static (List<FileMove> Moves, List<string> Correct) FindCompanions(
        string romPath, string? innerName, string newName, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms, List<string> warnings)
    {
        var romName = Path.GetFileNameWithoutExtension(romPath);
        var insideName = Path.GetFileNameWithoutExtension(innerName);
        // The name this emulator is known to use goes first, so it wins if both have a save.
        string?[] names = emulator.Naming == SaveNaming.FileInsideZip ? [insideName, romName] : [romName, insideName];
        var oldNames = names.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var roms = otherRoms.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var otherNames = otherRoms.Select(r => Path.GetFileNameWithoutExtension(r)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = Directory.EnumerateFiles(Path.GetDirectoryName(romPath)!)
            .Where(f => !f.Equals(romPath, StringComparison.OrdinalIgnoreCase) && !roms.Contains(f));
        if (emulator.Naming != SaveNaming.NotFileName) files = files.Concat(SaveFiles.InEmulatorFolder(emulator.ExePath));
        var candidates = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var moves = new List<FileMove>();
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var correct = new List<string>();
        foreach (var oldName in oldNames)
        {
            foreach (var file in candidates)
            {
                if (SaveFiles.Ending(file, oldName) is not { } ending) continue;
                if (moves.Any(m => m.From == file)) continue;
                var target = Path.Combine(Path.GetDirectoryName(file)!, newName + ending);
                if (target == file)
                {
                    if (targets.Add(target)) correct.Add(file);
                }
                else if (otherNames.Contains(oldName))
                    warnings.Add($"\"{Path.GetFileName(file)}\" may belong to another game with the same name, so it will be left alone.");
                else if (targets.Add(target))
                    moves.Add(new FileMove(file, target));
                else
                    warnings.Add($"\"{Path.GetFileName(file)}\" will be left alone: another save uses its new name.");
            }
        }
        return (moves, correct);
    }

    private static string Explain(IdentifyResult result) => result.Status switch
    {
        IdentifyStatus.NotRecognised => "Not a known release. It may be a disc game, a hack or a modified copy.",
        IdentifyStatus.Ambiguous => $"It has more than one standard name: {string.Join(", ", result.Names)}.",
        IdentifyStatus.UnsupportedArchive => "Only .zip archives are supported.",
        IdentifyStatus.NotOneFileInArchive => "The zip must contain exactly one file.",
        IdentifyStatus.MissingFile => "The file doesn't exist.",
        IdentifyStatus.Unreadable => $"The file couldn't be read: {result.Problem}",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Status, null),
    };
}
