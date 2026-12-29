using System.Text.RegularExpressions;

namespace NoIntroRenamer;

/// <summary>What the emulator does with save names.</summary>
public enum SaveNaming
{
    /// <summary>Named after the file LaunchBox opens, which is the zip if there is one.</summary>
    RomFile,

    /// <summary>Named after the file inside the zip.</summary>
    FileInsideZip,

    /// <summary>Named after something other than the file, so renaming a ROM doesn't affect its saves.</summary>
    NotFileName,
}

/// <param name="ExePath">Full path to the emulator, or null when LaunchBox has none for the game.</param>
/// <param name="ExtractsZips">LaunchBox unpacks the zip and gives the emulator the file inside.</param>
public sealed record EmulatorInfo(string? ExePath, bool ExtractsZips)
{
    public SaveNaming Naming
    {
        get
        {
            var exe = Path.GetFileNameWithoutExtension(ExePath ?? "");
            if (exe.StartsWith("Project64", StringComparison.OrdinalIgnoreCase)) return SaveNaming.NotFileName;
            if (ExtractsZips || exe.StartsWith("fceux", StringComparison.OrdinalIgnoreCase)) return SaveNaming.FileInsideZip;
            return SaveNaming.RomFile;
        }
    }
}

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

    /// <summary>The emulator's own folder, then everything in its save folders.</summary>
    public static IEnumerable<string> InEmulatorFolder(string? exePath)
    {
        var folder = Path.GetDirectoryName(exePath);
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder)
            .Concat(Directory.EnumerateDirectories(folder)
                .Where(d => SaveFolders.Contains(Path.GetFileName(d)))
                .SelectMany(d => Directory.EnumerateFiles(d, "*", TwoLevels)));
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

    // One or two extensions (".state.auto"), or VisualBoyAdvance's numbered states ("Game1.sgm").
    [GeneratedRegex(@"^((\.[^.\s]+){1,2}|\d{1,2}\.sgm)$", RegexOptions.IgnoreCase)]
    private static partial Regex EndingPattern();

    [GeneratedRegex(@"\.(sav|srm|sgm|dsv|ds\d|dst|eep|sra|fla|mpk|rtc|sa1|state\d*|state\.auto|fc[0-9s]|st\d|gs\d|\d{3})$", RegexOptions.IgnoreCase)]
    private static partial Regex SavePattern();
}
