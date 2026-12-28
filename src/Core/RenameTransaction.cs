using System.IO.Compression;
using System.Security.Cryptography;

namespace NoIntroRenamer;

/// <summary>
/// Carries out one plan. Everything is put back if any step fails, or if the caller disposes it without calling
/// <see cref="Commit"/>, for example because LaunchBox couldn't be updated.
/// </summary>
public sealed class RenameTransaction : IDisposable
{
    private readonly Stack<Action> _undo = new();
    private string? _original;

    private RenameTransaction() { }

    public static RenameTransaction Apply(RenamePlan plan)
    {
        if (plan.Status != PlanStatus.Ready) throw new ArgumentException("This plan can't be carried out.", nameof(plan));
        var transaction = new RenameTransaction();
        try
        {
            transaction.Run(plan);
            return transaction;
        }
        catch
        {
            transaction.Dispose();
            throw;
        }
    }

    /// <summary>Keeps the changes and deletes the original zip, if it was replaced.</summary>
    /// <returns>The original zip's path if it couldn't be deleted. The rename itself still worked.</returns>
    public string? Commit()
    {
        _undo.Clear();
        if (_original is null) return null;
        try
        {
            File.Delete(_original);
            return null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return _original;
        }
    }

    public void Dispose()
    {
        var failures = new List<Exception>();
        while (_undo.TryPop(out var undo))
        {
            try { undo(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { failures.Add(e); }
        }
        if (failures.Count > 0) throw new AggregateException("Some files couldn't be put back.", failures);
    }

    private void Run(RenamePlan plan)
    {
        if (plan.NewInnerName is null)
        {
            Move(plan.RomPath, plan.NewRomPath);
        }
        else
        {
            // Build and check the new zip first. The original stays, under another name, until Commit.
            var unique = Guid.NewGuid().ToString("N")[..8];
            var rebuilt = $"{plan.RomPath}.{unique}.new";
            _undo.Push(() => File.Delete(rebuilt));
            RebuildZip(plan.RomPath, rebuilt, plan.NewInnerName);

            _original = $"{plan.RomPath}.{unique}.original";
            Move(plan.RomPath, _original);
            Move(rebuilt, plan.NewRomPath);
        }

        foreach (var companion in plan.Companions) Move(companion.From, companion.To);
    }

    private void Move(string from, string to)
    {
        File.Move(from, to, overwrite: false);
        _undo.Push(() => File.Move(to, from, overwrite: false));
    }

    // .NET can't rename a file inside a zip, so write a new zip with the same contents.
    private static void RebuildZip(string source, string destination, string newInnerName)
    {
        using (var from = ZipFile.Open(source, ZipArchiveMode.Read, RomIdentifier.ZipNames))
        using (var to = ZipFile.Open(destination, ZipArchiveMode.Create))
        {
            var entry = from.Entries.Single(e => e.Name.Length > 0);
            var copy = to.CreateEntry(newInnerName, CompressionLevel.Optimal);
            copy.LastWriteTime = entry.LastWriteTime;
            using var input = entry.Open();
            using var output = copy.Open();
            input.CopyTo(output);
        }
        if (!HashContents(source).SequenceEqual(HashContents(destination)))
            throw new IOException("The rebuilt zip doesn't match the original.");
        File.SetLastWriteTimeUtc(destination, File.GetLastWriteTimeUtc(source));
    }

    private static byte[] HashContents(string zipPath)
    {
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Read, RomIdentifier.ZipNames);
        using var stream = zip.Entries.Single(e => e.Name.Length > 0).Open();
        return SHA1.HashData(stream);
    }
}
