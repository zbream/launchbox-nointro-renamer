// Read-only check: identifies every ROM in a folder. Each file's parent folder must be named after its platform.
// Usage: Identify <No-Intro pack.zip> <folder> [platform, if the folders are not named after it]
using NoIntroRenamer;

if (args.Length is not (2 or 3))
{
    Console.Error.WriteLine("Usage: Identify <No-Intro pack.zip> <folder> [platform]");
    return 1;
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
var identifier = new RomIdentifier(new DatPack(args[0]));
string[] notRoms = [".sav", ".srm", ".sgm", ".pdf"];
var files = Directory.EnumerateFiles(args[1], "*", SearchOption.AllDirectories)
    .Where(f => !notRoms.Contains(Path.GetExtension(f).ToLowerInvariant()));
foreach (var file in files.Order())
{
    var platform = args.Length == 3 ? args[2] : Path.GetFileName(Path.GetDirectoryName(file))!;
    var result = identifier.Identify(file, platform);
    var same = result.Names.Contains(Path.GetFileNameWithoutExtension(file)) ? "same" : "-";
    Console.WriteLine($"{result.Status}\t{same}\t{platform}\t{Path.GetFileName(file)}\t{string.Join(" | ", result.Names)}{result.Problem}");
}
return 0;
