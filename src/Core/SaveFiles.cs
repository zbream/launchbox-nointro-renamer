using System.Text.RegularExpressions;

namespace NoIntroRenamer;

/// <param name="ExePath">Full path to the emulator, or null when LaunchBox has none for the game.</param>
/// <param name="ExtractsZips">LaunchBox unpacks the zip and gives the emulator the file inside.</param>
public sealed record EmulatorInfo(string? ExePath, bool ExtractsZips);

/// <summary>Finds files that belong to a ROM because they share its name.</summary>
public static partial class SaveFiles
{
    private static readonly HashSet<string> SaveFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Save", "Saves", "sav", "Battery", "SRAM", "SaveRAM", "State", "States", "SaveState", "SaveStates", "StateSlots", "fcs",
    };

    private static readonly EnumerationOptions TwoLevels = new()
    {
        RecurseSubdirectories = true, MaxRecursionDepth = 2, IgnoreInaccessible = true,
    };

    /// <summary>
    /// The files in the emulator's own folder and its save folders, leaving out any folder named after a checksum.
    /// Those belong to emulators that recognise a game by its contents, and they'd lose a save if it was renamed.
    /// </summary>
    /// <returns>The files, and whether there were any such folders.</returns>
    public static (List<string> Files, bool UsesChecksums) InEmulatorFolder(string? exePath)
    {
        var folder = Path.GetDirectoryName(exePath);
        if (!Directory.Exists(folder)) return ([], false);
        var saves = Directory.EnumerateDirectories(folder)
            .Where(d => SaveFolders.Contains(Path.GetFileName(d)))
            .SelectMany(d => Directory.EnumerateFileSystemEntries(d, "*", TwoLevels).Select(path => (Path: path, Root: d)))
            .ToLookup(s => ChecksumFolder().IsMatch(Path.GetRelativePath(s.Root, s.Path)), s => s.Path);
        return ([.. Directory.EnumerateFiles(folder), .. saves[false].Where(File.Exists)], saves[true].Any());
    }

    /// <summary>
    /// The part of the file name after the ROM's name, such as ".srm" or ".state1", or null if it belongs to something else.
    /// </summary>
    public static string? Ending(string file, string romName)
    {
        var name = Path.GetFileName(file);
        if (romName.Length == 0 || !name.StartsWith(romName, StringComparison.OrdinalIgnoreCase)) return null;
        var ending = name[romName.Length..];
        return EndingPattern().IsMatch(ending) ? ending : null;
    }

    /// <summary>Only decides whether to warn that no saves were found. Files of every type are renamed.</summary>
    public static bool IsSave(string file) => SavePattern().IsMatch(Path.GetFileName(file));

    // A folder whose name ends in an MD5, such as Project64's "STARFOX64-BC5E1F81400AD41F195C8B2D3BCFD58A".
    [GeneratedRegex(@"[0-9A-F]{32}(\\|$)", RegexOptions.IgnoreCase)]
    private static partial Regex ChecksumFolder();

    // One or two extensions (".state.auto"), VisualBoyAdvance's numbered states ("Game1.sgm"), or the music tracks
    // of a SNES hack with added music ("Game-1.pcm").
    [GeneratedRegex(@"^((\.[^.\s]+){1,2}|\d{1,2}\.sgm|-\d+\.pcm)$", RegexOptions.IgnoreCase)]
    private static partial Regex EndingPattern();

    [GeneratedRegex(@"\.(sav|srm|sgm|dsv|ds\d|dst|eep|sra|fla|mpk|rtc|sa1|state\d*|state\.auto|fc[0-9s]|st\d|gs\d|\d{3})$", RegexOptions.IgnoreCase)]
    private static partial Regex SavePattern();
}
