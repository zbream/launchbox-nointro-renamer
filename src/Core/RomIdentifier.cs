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
    UnknownPlatform,
    Disc,
    UnsupportedArchive,
    NotOneFileInArchive,
    MissingFile,
    Unreadable,
}

/// <param name="Names">The No-Intro name, or every candidate when ambiguous. Has no file extension.</param>
/// <param name="InnerName">The name of the file inside the archive, if it is one. Some emulators name saves after it.</param>
/// <param name="Problem">Extra detail when the file couldn't be read.</param>
public sealed record IdentifyResult(
    IdentifyStatus Status, IReadOnlyList<string> Names, string? InnerName = null, string? Problem = null);

/// <summary>Works out a ROM's No-Intro name from its contents. Never writes to the ROM.</summary>
public sealed class RomIdentifier(DatPack pack)
{
    // Every format that needs converting is a small cartridge. Larger files are only streamed.
    private const long MaxSizeToConvert = 128 * 1024 * 1024;

    private static readonly HashSet<string> Discs = new(StringComparer.OrdinalIgnoreCase)
    {
        ".iso", ".gcz", ".rvz", ".wia", ".wbfs", ".ciso", ".cso", ".chd", ".gdi", ".cdi", ".cue", ".ccd", ".mds", ".nrg", ".pbp",
    };

    private static readonly HashSet<string> OtherArchives = new(StringComparer.OrdinalIgnoreCase) { ".7z", ".rar" };

    // Zips that don't declare UTF-8 names use the original DOS character set.
    internal static readonly Encoding ZipNames = CodePagesEncodingProvider.Instance.GetEncoding(437)!;

    public IdentifyResult Identify(string path, string platform, CancellationToken cancel = default)
    {
        if (!File.Exists(path)) return Failed(IdentifyStatus.MissingFile);
        var extension = Path.GetExtension(path);
        if (Discs.Contains(extension)) return Failed(IdentifyStatus.Disc);
        if (OtherArchives.Contains(extension)) return Failed(IdentifyStatus.UnsupportedArchive);

        try
        {
            if (!extension.Equals(".zip", StringComparison.OrdinalIgnoreCase))
                return Match(() => File.OpenRead(path), new FileInfo(path).Length, platform, null, cancel);

            using var zip = ZipFile.Open(path, ZipArchiveMode.Read, ZipNames);
            var files = zip.Entries.Where(e => e.Name.Length > 0).ToList();
            if (files.Any(e => Discs.Contains(Path.GetExtension(e.Name)))) return Failed(IdentifyStatus.Disc);
            if (files.Count != 1) return Failed(IdentifyStatus.NotOneFileInArchive);
            return Match(files[0].Open, files[0].Length, platform, files[0].Name, cancel);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            return Failed(IdentifyStatus.Unreadable) with { Problem = e.Message };
        }
    }

    private IdentifyResult Match(Func<Stream> open, long size, string platform, string? innerName, CancellationToken cancel)
    {
        if (PlatformLists.For(platform) is not { } lists) return Failed(IdentifyStatus.UnknownPlatform) with { InnerName = innerName };
        var names = Find(open, size, pack.Load(lists), cancel);
        var status = names.Count switch
        {
            0 => IdentifyStatus.NotRecognised,
            1 => IdentifyStatus.Matched,
            _ => IdentifyStatus.Ambiguous,
        };
        return new IdentifyResult(status, [.. names.Order(StringComparer.Ordinal)], innerName);
    }

    private static IReadOnlyCollection<string> Find(Func<Stream> open, long size, DatIndex index, CancellationToken cancel)
    {
        if (index.HasSize(size) && index.Find(size, Hash(open, 0, 0, cancel)) is { Count: > 0 } asIs) return asIs;

        if (size <= MaxSizeToConvert)
        {
            foreach (var form in RomForms.Alternatives(ReadAll(open, size)))
            {
                cancel.ThrowIfCancellationRequested();
                if (!index.HasSize(form.Length)) continue;
                var sha1 = Convert.ToHexStringLower(SHA1.HashData(form));
                if (index.Find(form.Length, sha1) is { Count: > 0 } converted) return converted;
            }
        }

        // Some copies have the blank space at the end cut off. Try this last: doing it first hides other matches.
        var fullSize = size > 0 ? (long)BitOperations.RoundUpToPowerOf2((ulong)size) : 0;
        if (fullSize == size || !index.HasSize(fullSize)) return [];
        foreach (var blank in new byte[] { 0x00, 0xFF })
        {
            if (index.Find(fullSize, Hash(open, fullSize - size, blank, cancel)) is { Count: > 0 } padded) return padded;
        }
        return [];
    }

    private static byte[] ReadAll(Func<Stream> open, long size)
    {
        using var stream = open();
        var bytes = new byte[size];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static string Hash(Func<Stream> open, long padding, byte blank, CancellationToken cancel)
    {
        using var stream = open();
        using var sha1 = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        var buffer = new byte[1024 * 1024];
        int read;
        while ((read = stream.Read(buffer)) > 0)
        {
            cancel.ThrowIfCancellationRequested();
            sha1.AppendData(buffer, 0, read);
        }
        Array.Fill(buffer, blank);
        for (; padding > 0; padding -= buffer.Length)
            sha1.AppendData(buffer, 0, (int)Math.Min(padding, buffer.Length));
        return Convert.ToHexStringLower(sha1.GetHashAndReset());
    }

    private static IdentifyResult Failed(IdentifyStatus status) => new(status, []);
}
