using System.IO.Compression;
using System.Xml;

namespace NoIntroRenamer;

/// <summary>
/// Finds release names by a ROM's size and SHA-1, in every No-Intro list in a .zip.
/// No platform is needed: the contents alone say which game it is.
/// </summary>
public sealed class DatPack
{
    private readonly record struct Listing(long Size, string Sha1, string Name);

    private readonly Dictionary<(long Size, string Sha1), HashSet<string>> _names = [];
    private readonly HashSet<long> _sizes = [];

    private DatPack() { }

    public int Count => _names.Count;

    public static DatPack Load(string zipPath, CancellationToken cancel = default)
    {
        List<string> lists;
        using (var zip = ZipFile.OpenRead(zipPath))
            lists = [.. zip.Entries.Select(e => e.FullName).Where(n => n.EndsWith(".dat", StringComparison.OrdinalIgnoreCase))];
        if (lists.Count == 0) throw new InvalidDataException($"There are no lists in {zipPath}.");

        var pack = new DatPack();
        // A ZipArchive can only be used by one thread, so each list opens its own.
        foreach (var listing in lists.AsParallel().WithCancellation(cancel).SelectMany(list => Read(zipPath, list)))
        {
            var key = (listing.Size, listing.Sha1);
            if (!pack._names.TryGetValue(key, out var names)) pack._names[key] = names = [];
            names.Add(listing.Name);
            pack._sizes.Add(listing.Size);
        }
        return pack;
    }

    /// <summary>Lets callers skip hashing when nothing listed is this size.</summary>
    public bool HasSize(long size) => _sizes.Contains(size);

    public IReadOnlyCollection<string> Find(long size, string sha1) =>
        _names.TryGetValue((size, sha1), out var names) ? names : [];

    private static List<Listing> Read(string zipPath, string list)
    {
        using var zip = ZipFile.OpenRead(zipPath);
        using var stream = zip.GetEntry(list)!.Open();
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(stream, settings);
        var listings = new List<Listing>();
        string? game = null;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.Name == "game") game = reader.GetAttribute("name");
            if (reader.Name != "rom" || game is null) continue;
            if (reader.GetAttribute("sha1") is not { Length: 40 } sha1) continue;
            if (!long.TryParse(reader.GetAttribute("size"), out var size)) continue;
            listings.Add(new Listing(size, sha1.ToLowerInvariant(), game));
        }
        return listings;
    }
}
