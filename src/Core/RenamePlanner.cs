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

    /// <summary>The new name for the file inside the zip, or null when it needs no change.</summary>
    public string? NewInnerName { get; init; }

    public IReadOnlyList<FileMove> Companions { get; init; } = [];

    public IReadOnlyList<string> Warnings { get; init; } = [];
}

public sealed class RenamePlanner(RomIdentifier identifier)
{
    public const string NoSavesWarning =
        "No matching saves were found, so none will be renamed. If this game has saves, you may need to find and rename them yourself.";

    // A file like this beside the ROM is another copy of a game, not something that belongs to it.
    private static readonly HashSet<string> RomTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        ".zip", ".7z", ".rar", ".nes", ".fds", ".unf", ".sfc", ".smc", ".z64", ".n64", ".v64", ".gb", ".gbc", ".gba", ".nds",
        ".3ds", ".cia", ".vb", ".min", ".md", ".gen", ".smd", ".sms", ".gg", ".32x", ".sg", ".sc", ".a26", ".a52", ".a78",
        ".lnx", ".pce", ".sgx", ".ngp", ".ngc", ".ws", ".wsc", ".col", ".int", ".vec", ".bin", ".rom", ".iso", ".chd", ".cue",
    };

    // Paths that earlier games in this batch will use, so two copies of a game can't both take the name.
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="otherRoms">Other ROMs in the library that share this ROM's folder or emulator.</param>
    public RenamePlan Plan(
        string romPath, string platform, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms, CancellationToken cancel = default)
    {
        var found = identifier.Identify(romPath, platform, cancel);
        if (found.Status != IdentifyStatus.Matched) return new(romPath, PlanStatus.CannotRename, Explain(found));

        var name = found.Names[0];
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return new(romPath, PlanStatus.CannotRename, $"Windows doesn't allow the name \"{name}\".");

        var folder = Path.GetDirectoryName(romPath)!;
        var newRomPath = Path.Combine(folder, name + Path.GetExtension(romPath));
        var newInnerName = found.InnerName is null ? null : name + Path.GetExtension(found.InnerName);
        if (newInnerName == found.InnerName) newInnerName = null;
        if (newRomPath == romPath && newInnerName is null) return new(romPath, PlanStatus.AlreadyCorrect, "Already has its No-Intro name.");

        var warnings = new List<string>();
        var companions = FindCompanions(romPath, found.InnerName, name, emulator, otherRoms, warnings);

        var moves = companions.Prepend(new FileMove(romPath, newRomPath)).ToList();
        foreach (var move in moves)
        {
            var isSameFile = move.From.Equals(move.To, StringComparison.OrdinalIgnoreCase); // only capital letters change
            if ((!isSameFile && Path.Exists(move.To)) || _taken.Contains(move.To))
                return new(romPath, PlanStatus.CannotRename, $"There is already a file named \"{Path.GetFileName(move.To)}\".") { NewRomPath = newRomPath };
        }
        _taken.UnionWith(moves.Select(m => m.To));

        if (emulator.Naming == SaveNaming.NotFileName)
            warnings.Add("This emulator doesn't name saves after the file, so its saves aren't affected.");
        else if (!companions.Any(c => SaveFiles.IsSave(c.From)))
            warnings.Add(NoSavesWarning);

        return new(romPath, PlanStatus.Ready, "Can be renamed.")
        {
            NewRomPath = newRomPath, NewInnerName = newInnerName, Companions = companions, Warnings = warnings,
        };
    }

    private static List<FileMove> FindCompanions(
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
            .Where(f => !f.Equals(romPath, StringComparison.OrdinalIgnoreCase) && !roms.Contains(f) && !RomTypes.Contains(Path.GetExtension(f)));
        if (emulator.Naming != SaveNaming.NotFileName) files = files.Concat(SaveFiles.InEmulatorFolder(emulator.ExePath));
        var candidates = files.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var moves = new List<FileMove>();
        var targets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var oldName in oldNames)
        {
            foreach (var file in candidates)
            {
                if (SaveFiles.Ending(file, oldName) is not { } ending) continue;
                if (moves.Any(m => m.From == file)) continue;
                var target = Path.Combine(Path.GetDirectoryName(file)!, newName + ending);
                if (target == file) continue;
                if (otherNames.Contains(oldName))
                    warnings.Add($"\"{Path.GetFileName(file)}\" may belong to another game with the same name, so it will be left alone.");
                else if (targets.Add(target))
                    moves.Add(new FileMove(file, target));
                else
                    warnings.Add($"\"{Path.GetFileName(file)}\" will be left alone: another save is taking its new name.");
            }
        }
        return moves;
    }

    private static string Explain(IdentifyResult result) => result.Status switch
    {
        IdentifyStatus.NotRecognised => "Not in the No-Intro list. It may be a hack or a modified copy.",
        IdentifyStatus.Ambiguous => $"The list has more than one name for it: {string.Join(", ", result.Names)}.",
        IdentifyStatus.UnknownPlatform => "No No-Intro list is set up for this platform.",
        IdentifyStatus.Disc => "Disc games aren't supported.",
        IdentifyStatus.UnsupportedArchive => "Only .zip archives are supported.",
        IdentifyStatus.NotOneFileInArchive => "The zip must contain exactly one file.",
        IdentifyStatus.MissingFile => "The file doesn't exist.",
        IdentifyStatus.Unreadable => $"The file couldn't be read: {result.Problem}",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result.Status, null),
    };
}
