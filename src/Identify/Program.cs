// Shows the standard name of ROMs without changing them.
// Drag files or folders onto the .exe, or run: NoIntroRenamer.Identify <file or folder>...
using System.Runtime.InteropServices;
using NoIntroRenamer;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var allKnown = true;
if (args.Length == 0)
{
    Console.WriteLine("Drag ROMs or folders onto NoIntroRenamer.Identify.exe to see their standard names. Nothing is renamed.");
    Console.WriteLine("From a terminal: NoIntroRenamer.Identify <file or folder>...");
    allKnown = false;
}
else
{
    var identifier = new RomIdentifier(DatPack.Load(Path.Combine(AppContext.BaseDirectory, "no-intro.zip")));
    foreach (var file in args.SelectMany(Files))
        allKnown &= Show(file, identifier.Identify(file));
}

// Started from Explorer, the window would close before anyone could read it.
if (Native.GetConsoleProcessList(new uint[1], 1) == 1)
{
    Console.WriteLine();
    Console.Write("Press any key to close.");
    Console.ReadKey(intercept: true);
}
return allKnown ? 0 : 1;

static IEnumerable<string> Files(string path) => Directory.Exists(path)
    ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Where(f => !SaveFiles.IsSave(f)).Order()
    : [path];

static bool Show(string path, IdentifyResult result)
{
    var file = Path.GetFileName(path);
    if (result.Status != IdentifyStatus.Matched)
    {
        Console.WriteLine($"{file}: {result.Explanation}");
        return false;
    }

    ShowName(file, result.Names[0], "");
    if (result.InnerName is not null) ShowName(result.InnerName, result.Names[0], "  inside: ");
    return true;
}

static void ShowName(string file, string name, string indent)
{
    var standard = name + Path.GetExtension(file);
    Console.WriteLine(indent + (file == standard ? $"{file} (already correct)" : $"{file} → {standard}"));
}

internal static class Native
{
    [DllImport("kernel32.dll")]
    internal static extern uint GetConsoleProcessList(uint[] processIds, uint count);
}
