using System.IO.Compression;
using System.Text.RegularExpressions;
using System.Xml;

namespace NoIntroRenamer;

/// <summary>A No-Intro daily pack (.zip). Lists are read the first time a platform needs them.</summary>
public sealed partial class DatPack(string zipPath)
{
    private readonly Dictionary<string, DatIndex> _loaded = [];
    private readonly Lock _lock = new();

    public DatIndex Load(IReadOnlyList<string> listNames)
    {
        lock (_lock)
        {
            var key = string.Join('|', listNames);
            if (_loaded.TryGetValue(key, out var index)) return index;

            index = new DatIndex();
            using var zip = ZipFile.OpenRead(zipPath);
            foreach (var name in listNames)
            {
                var entry = zip.Entries.FirstOrDefault(e => ListName(e.FullName) == name)
                    ?? throw new InvalidDataException($"The No-Intro pack has no list named \"{name}\".");
                using var stream = entry.Open();
                index.Add(stream);
            }
            return _loaded[key] = index;
        }
    }

    /// <summary>"No-Intro/Sega - 32X (20261225-012559).dat" gives "Sega - 32X". Other folders give null.</summary>
    internal static string? ListName(string entryPath)
    {
        var match = ListPath().Match(entryPath);
        return match.Success ? match.Groups[1].Value : null;
    }

    [GeneratedRegex(@"^No-Intro/(.+) \(\d{8}-\d{6}\)\.dat$")]
    private static partial Regex ListPath();
}

/// <summary>Finds release names by a ROM's size and SHA-1.</summary>
public sealed class DatIndex
{
    private readonly Dictionary<(long Size, string Sha1), HashSet<string>> _names = [];
    private readonly HashSet<long> _sizes = [];

    public void Add(Stream xml)
    {
        var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        using var reader = XmlReader.Create(xml, settings);
        string? game = null;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element) continue;
            if (reader.Name == "game") game = reader.GetAttribute("name");
            if (reader.Name != "rom" || game is null) continue;
            if (reader.GetAttribute("sha1") is not { Length: 40 } sha1) continue;
            if (!long.TryParse(reader.GetAttribute("size"), out var size)) continue;

            var key = (size, sha1.ToLowerInvariant());
            if (!_names.TryGetValue(key, out var names)) _names[key] = names = [];
            names.Add(game);
            _sizes.Add(size);
        }
    }

    /// <summary>Lets callers skip hashing when nothing in the list is this size.</summary>
    public bool HasSize(long size) => _sizes.Contains(size);

    public IReadOnlyCollection<string> Find(long size, string sha1) =>
        _names.TryGetValue((size, sha1), out var names) ? names : [];
}
