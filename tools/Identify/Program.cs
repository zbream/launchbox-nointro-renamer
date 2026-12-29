// Read-only check: identifies every file in a folder.
// Usage: Identify <lists.zip> <folder>
using NoIntroRenamer;

if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: Identify <lists.zip> <folder>");
    return 1;
}

Console.OutputEncoding = System.Text.Encoding.UTF8;
var identifier = new RomIdentifier(DatPack.Load(args[0]));
foreach (var file in Directory.EnumerateFiles(args[1], "*", SearchOption.AllDirectories).Where(f => !SaveFiles.IsSave(f)).Order())
{
    var timer = System.Diagnostics.Stopwatch.StartNew();
    var result = identifier.Identify(file);
    if (timer.ElapsedMilliseconds > 1000) Console.Error.WriteLine($"Slow ({timer.ElapsedMilliseconds} ms): {file}");
    Console.WriteLine($"{result.Status}\t{Path.GetRelativePath(args[1], file)}\t{string.Join(" | ", result.Names)}{result.Problem}");
}
return 0;
