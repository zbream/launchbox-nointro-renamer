// Copies the lists worth shipping out of a No-Intro daily pack and into data/no-intro.zip.
// Usage, from the repo's root folder: UpdateLists <No-Intro pack.zip>
using System.IO.Compression;

const string destination = "data/no-intro.zip";
if (args.Length != 1 || !Directory.Exists("data"))
{
    Console.Error.WriteLine("Usage, from the repo's root folder: UpdateLists <No-Intro pack.zip>");
    return 1;
}

// Download-store content and raw disk captures: 90% of the pack's size, and not what people have in LaunchBox.
string[] skip = ["Digital", "PSN", "Vita", "Flux"];

using var pack = ZipFile.OpenRead(args[0]);
var wanted = pack.Entries
    .Where(e => e.FullName.StartsWith("No-Intro/") && e.Name.EndsWith(".dat") && !skip.Any(e.Name.Contains))
    .OrderBy(e => e.FullName, StringComparer.Ordinal).ToList();
if (wanted.Count == 0)
{
    Console.Error.WriteLine("That zip has no \"No-Intro\" folder with lists in it, so nothing was changed.");
    return 1;
}

var temporary = destination + ".new";
File.Delete(temporary);
using (var lists = ZipFile.Open(temporary, ZipArchiveMode.Create))
{
    foreach (var entry in wanted)
    {
        var copy = lists.CreateEntry(entry.FullName, CompressionLevel.SmallestSize);
        copy.LastWriteTime = entry.LastWriteTime;
        using var input = entry.Open();
        using var output = copy.Open();
        input.CopyTo(output);
    }
}
File.Move(temporary, destination, overwrite: true);
Console.WriteLine($"Wrote {wanted.Count} lists to {destination}.");
return 0;
