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

    /// <summary>Whether any save was found, or null when none was but the emulator doesn't go by file names.</summary>
    public bool? HasSaves { get; init; }

    public IReadOnlyList<string> Warnings { get; init; } = [];

    /// <summary>
    /// Whether this plan leaves an unknown ROM marked as a hack. <see cref="RenamePlanner.PlanHack"/> can switch it.
    /// Null when that doesn't apply, such as for a known release.
    /// </summary>
    public bool? IsHack { get; init; }
}

public sealed class RenamePlanner(RomIdentifier identifier)
{
    public const string NoSavesWarning = "No matching saves found. You may need to rename them yourself.";

    public const string HackTag = "[Hack]";

    // Paths that earlier games in this batch will use, so two copies of a game can't both take the name.
    private readonly HashSet<string> _taken = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="otherRoms">Other ROMs in the library that share this ROM's folder or emulator.</param>
    public RenamePlan Plan(
        string romPath, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms, CancellationToken cancel = default)
    {
        // The lists include program files for PC games, which must keep their names to work.
        if (emulator.ExePath is null) return new(romPath, PlanStatus.CannotRename, "This game doesn't use an emulator.");

        var found = identifier.Identify(romPath, cancel);
        if (found.Status == IdentifyStatus.Matched) return PlanName(romPath, found.InnerName, found.Names[0], emulator, otherRoms);

        var plan = new RenamePlan(romPath, PlanStatus.CannotRename, found.Explanation) { InnerName = found.InnerName };
        if (found.Status != IdentifyStatus.NotRecognised) return plan;
        plan = plan with { IsHack = false };
        return HasTag(plan) ? PlanHack(plan, true, emulator, otherRoms) : plan;
    }

    /// <summary>Plans for an unknown ROM to have <see cref="HackTag"/> in its name, or not to.</summary>
    /// <param name="current">The ROM's plan until now, which this replaces.</param>
    public RenamePlan PlanHack(RenamePlan current, bool isHack, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms)
    {
        if (current.Status == PlanStatus.Ready) _taken.ExceptWith(Moves(current).Select(m => m.To));

        var name = Path.GetFileNameWithoutExtension(current.RomPath);
        if (!isHack && !HasTag(current))
        {
            var explanation = new IdentifyResult(IdentifyStatus.NotRecognised, []).Explanation;
            return new(current.RomPath, PlanStatus.CannotRename, explanation) { InnerName = current.InnerName, IsHack = false };
        }
        if (!isHack) name = WithoutTag(name);
        else if (!HasTag(current)) name = $"{name} {HackTag}";
        return PlanName(current.RomPath, current.InnerName, name, emulator, otherRoms) with { IsHack = isHack };
    }

    private static bool HasTag(RenamePlan plan)
    {
        var name = Path.GetFileNameWithoutExtension(plan.RomPath);
        return WithoutTag(name) is { Length: > 0 } rest && rest != name;
    }

    private static string WithoutTag(string name) => name
        .Replace($" {HackTag}", "", StringComparison.OrdinalIgnoreCase)
        .Replace(HackTag, "", StringComparison.OrdinalIgnoreCase).TrimStart();

    private static IEnumerable<FileMove> Moves(RenamePlan plan) => plan.Companions.Prepend(new FileMove(plan.RomPath, plan.NewRomPath));

    private RenamePlan PlanName(
        string romPath, string? innerName, string name, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms)
    {
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return new(romPath, PlanStatus.CannotRename, $"Windows doesn't allow the name \"{name}\".");

        var folder = Path.GetDirectoryName(romPath)!;
        var newRomPath = Path.Combine(folder, name + Path.GetExtension(romPath));
        var newInnerName = innerName is null ? null : name + Path.GetExtension(innerName);
        if (newInnerName == innerName) newInnerName = null;

        var warnings = new List<string>();
        var (companions, correct, usesChecksums) = FindCompanions(romPath, innerName, name, emulator, otherRoms, warnings);
        var foundSave = companions.Select(c => c.From).Concat(correct).Any(SaveFiles.IsSave);
        bool? hasSaves = !foundSave && usesChecksums ? null : foundSave;

        if (newRomPath == romPath && newInnerName is null)
        {
            return new(romPath, PlanStatus.AlreadyCorrect, "Already has its standard name.")
            {
                InnerName = innerName, CorrectCompanions = correct, HasSaves = hasSaves,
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
            NewRomPath = newRomPath, InnerName = innerName, NewInnerName = newInnerName, Companions = companions,
            CorrectCompanions = correct, HasSaves = hasSaves, Warnings = warnings,
        };
    }

    private (List<FileMove> Moves, List<string> Correct, bool UsesChecksums) FindCompanions(
        string romPath, string? innerName, string newName, EmulatorInfo emulator, IReadOnlyCollection<string> otherRoms, List<string> warnings)
    {
        var romName = Path.GetFileNameWithoutExtension(romPath);
        var insideName = Path.GetFileNameWithoutExtension(innerName);
        string?[] names = [romName, insideName];
        var oldNames = names.OfType<string>().Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var roms = otherRoms.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var otherNames = otherRoms.Select(r => Path.GetFileNameWithoutExtension(r)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var (emulatorFiles, usesChecksums) = SaveFiles.InEmulatorFolder(emulator.ExePath);
        var files = Directory.EnumerateFiles(Path.GetDirectoryName(romPath)!)
            .Where(f => !f.Equals(romPath, StringComparison.OrdinalIgnoreCase) && !roms.Contains(f))
            .Concat(emulatorFiles).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(f => !_taken.Contains(f)).ToList(); // already renamed for another game

        var matches = new List<(string OldName, FileMove Move)>();
        foreach (var oldName in oldNames)
        {
            foreach (var file in files)
            {
                if (SaveFiles.Ending(file, oldName) is not { } ending || matches.Any(m => m.Move.From == file)) continue;
                var target = Path.Combine(Path.GetDirectoryName(file)!, newName + ending);
                if (target != file && otherNames.Contains(oldName))
                    warnings.Add($"\"{Path.GetFileName(file)}\" may belong to another game with the same name, so it will be left alone.");
                else
                    matches.Add((oldName, new FileMove(file, target)));
            }
        }

        // The zip and the file inside can each have a save. An emulator that's given the inner file uses that name.
        // Otherwise there's no telling which name it uses, so go by which save changed last.
        var moves = new List<FileMove>();
        var correct = new List<string>();
        foreach (var rivals in matches.GroupBy(m => m.Move.To, StringComparer.OrdinalIgnoreCase))
        {
            var ranked = rivals
                .OrderByDescending(m => emulator.ExtractsZips && m.OldName == insideName)
                .ThenByDescending(m => File.GetLastWriteTimeUtc(m.Move.From))
                .Select(m => m.Move).ToList();
            if (ranked[0].From == ranked[0].To) correct.Add(ranked[0].From);
            else moves.Add(ranked[0]);
            warnings.AddRange(ranked.Skip(1).Select(m =>
                $"\"{Path.GetFileName(m.From)}\" will be left alone: \"{Path.GetFileName(ranked[0].From)}\" is used instead."));
        }
        return (moves, correct, usesChecksums);
    }
}
