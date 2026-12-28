using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace NoIntroRenamer.Core.Tests;

/// <summary>A temporary folder with helpers for making ROMs, zips and No-Intro packs.</summary>
public abstract class TestFiles : IDisposable
{
    protected const string Snes = "Super Nintendo Entertainment System";

    protected string Folder { get; } = Directory.CreateTempSubdirectory("nointro-tests-").FullName;

    public void Dispose()
    {
        Directory.Delete(Folder, recursive: true);
        GC.SuppressFinalize(this);
    }

    protected RomIdentifier Pack(string platform, params (string Name, byte[] Rom)[] games)
    {
        var xml = "<datafile>" + string.Concat(games.Select(g =>
            $"<game name=\"{g.Name.Replace("&", "&amp;")}\"><rom name=\"x\" size=\"{g.Rom.Length}\" sha1=\"{Convert.ToHexString(SHA1.HashData(g.Rom))}\"/></game>"))
            + "</datafile>";
        var entries = PlatformLists.For(platform)!
            .Select(list => ($"No-Intro/{list} (20261225-012559).dat", Encoding.UTF8.GetBytes(xml)));
        return new RomIdentifier(new DatPack(Zip($"packs/{Guid.NewGuid()}.zip", [.. entries])));
    }

    protected string Zip(string name, params (string Name, byte[] Contents)[] files)
    {
        var path = PathTo(name);
        using var zip = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryName, contents) in files)
        {
            using var stream = zip.CreateEntry(entryName).Open();
            stream.Write(contents);
        }
        return path;
    }

    protected string Save(string name, byte[] contents)
    {
        var path = PathTo(name);
        File.WriteAllBytes(path, contents);
        return path;
    }

    protected static byte[] Random(int size)
    {
        var bytes = new byte[size];
        new Random(size).NextBytes(bytes);
        return bytes;
    }

    private string PathTo(string name)
    {
        var path = Path.GetFullPath(name, Folder);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }
}
