using System.IO.Compression;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace NoIntroRenamer;

public enum IdentifyStatus
{
    Matched,
    NotRecognised,
    Ambiguous,
    UnsupportedArchive,
    NotOneFileInArchive,
    MissingFile,
    Unreadable,
}

/// <param name="Names">The No-Intro name, or every candidate when ambiguous. Has no file extension.</param>
/// <param name="InnerName">The name of the file inside the archive, if it is one. Some emulators name saves after it.</param>
/// <param name="Problem">Extra detail when the file couldn't be read.</param>
public sealed record IdentifyResult(
    IdentifyStatus Status, IReadOnlyList<string> Names, string? InnerName = null, string? Problem = null)
{
    /// <summary>Why there's no single name for it.</summary>
    public string Explanation => Status switch
    {
        IdentifyStatus.NotRecognised => "Not a known release. It may be a disc game, a hack, or a modified copy.",
        IdentifyStatus.Ambiguous => $"It has more than one standard name: {string.Join(", ", Names)}.",
        IdentifyStatus.UnsupportedArchive => "Only .zip archives are supported.",
        IdentifyStatus.NotOneFileInArchive => "The zip must contain exactly one file.",
        IdentifyStatus.MissingFile => "The file doesn't exist.",
        IdentifyStatus.Unreadable => $"The file couldn't be read: {Problem}",
        _ => throw new InvalidOperationException($"{Status} needs no explanation."),
    };
}

/// <summary>Works out a ROM's No-Intro name from its contents. Never writes to the ROM.</summary>
public sealed class RomIdentifier(DatPack pack)
{
    // Every format that needs converting is a small cartridge. Larger files are only streamed.
    private const long MaxSizeToConvert = 128 * 1024 * 1024;

    // The largest DS cartridge. Without a limit, multi-gigabyte disc images would be read in full for nothing.
    private const long MaxSizeToPad = 512 * 1024 * 1024;

    private static readonly HashSet<string> OtherArchives = new(StringComparer.OrdinalIgnoreCase) { ".7z", ".rar" };

    // Zips that don't declare UTF-8 names use the original DOS character set.
    internal static readonly Encoding ZipNames = CodePagesEncodingProvider.Instance.GetEncoding(437)!;

    public IdentifyResult Identify(string path, CancellationToken cancel = default)
    {
        if (!File.Exists(path)) return Failed(IdentifyStatus.MissingFile);
        var extension = Path.GetExtension(path);
        if (OtherArchives.Contains(extension)) return Failed(IdentifyStatus.UnsupportedArchive);

        try
        {
            if (!extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                return Match(() => File.OpenRead(path), new FileInfo(path).Length, null, cancel);

            using var zip = ZipFile.Open(path, ZipArchiveMode.Read, ZipNames);
            var files = zip.Entries.Where(e => e.Name.Length > 0).ToList();
            if (files.Count != 1) return Failed(IdentifyStatus.NotOneFileInArchive);
            return Match(files[0].Open, files[0].Length, files[0].Name, cancel);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return Failed(IdentifyStatus.Unreadable) with { Problem = e.Message };
        }
    }

    private IdentifyResult Match(Func<Stream> open, long size, string? innerName, CancellationToken cancel)
    {
        var names = Find(open, size, cancel);
        var status = names.Count switch
        {
            0 => IdentifyStatus.NotRecognised,
            1 => IdentifyStatus.Matched,
            _ => IdentifyStatus.Ambiguous,
        };
        return new IdentifyResult(status, [.. names.Order(StringComparer.Ordinal)], innerName);
    }

    private IReadOnlyCollection<string> Find(Func<Stream> open, long size, CancellationToken cancel)
    {
        if (pack.HasSize(size) && pack.Find(size, Hash(open, 0, [0x00], cancel)[0]) is { Count: > 0 } asIs) return asIs;

        if (size <= MaxSizeToConvert)
        {
            foreach (var form in RomForms.Alternatives(ReadAll(open, size)))
            {
                cancel.ThrowIfCancellationRequested();
                if (!pack.HasSize(form.Length)) continue;
                var sha1 = Convert.ToHexStringLower(SHA1.HashData(form));
                if (pack.Find(form.Length, sha1) is { Count: > 0 } converted) return converted;
            }
        }

        // Some copies have the blank space at the end cut off. Try this last: doing it first hides other matches.
        var fullSize = size > 0 ? (long)BitOperations.RoundUpToPowerOf2((ulong)size) : 0;
        if (fullSize == size || fullSize > MaxSizeToPad || !pack.HasSize(fullSize)) return [];
        return Hash(open, fullSize - size, [0x00, 0xFF], cancel)
            .Select(sha1 => pack.Find(fullSize, sha1)).FirstOrDefault(names => names.Count > 0, []);
    }

    private static byte[] ReadAll(Func<Stream> open, long size)
    {
        using var stream = open();
        var bytes = new byte[size];
        stream.ReadExactly(bytes);
        return bytes;
    }

    /// <summary>Reads the file once and returns its SHA-1 for each kind of blank space added to the end.</summary>
    private static List<string> Hash(Func<Stream> open, long padding, byte[] blanks, CancellationToken cancel)
    {
        using var stream = open();
        var hashes = blanks.Select(_ => IncrementalHash.CreateHash(HashAlgorithmName.SHA1)).ToList();
        try
        {
            var buffer = new byte[1024 * 1024];
            int read;
            while ((read = stream.Read(buffer)) > 0)
            {
                cancel.ThrowIfCancellationRequested();
                foreach (var hash in hashes) hash.AppendData(buffer, 0, read);
            }
            foreach (var (blank, hash) in blanks.Zip(hashes))
            {
                Array.Fill(buffer, blank);
                for (var left = padding; left > 0; left -= buffer.Length)
                    hash.AppendData(buffer, 0, (int)Math.Min(left, buffer.Length));
            }
            return [.. hashes.Select(h => Convert.ToHexStringLower(h.GetHashAndReset()))];
        }
        finally
        {
            hashes.ForEach(h => h.Dispose());
        }
    }

    private static IdentifyResult Failed(IdentifyStatus status) => new(status, []);
}
