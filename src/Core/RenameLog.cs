using System.Text.Encodings.Web;
using System.Text.Json;

namespace NoIntroRenamer;

/// <summary>One JSON line per step, written before the files change, so any rename can be traced and reversed by hand.</summary>
public sealed class RenameLog(string path)
{
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public void Starting(RenamePlan plan) => Write(new
    {
        time = DateTimeOffset.Now, step = "starting", from = plan.RomPath, to = plan.NewRomPath,
        newInnerName = plan.NewInnerName, companions = plan.Companions,
    });

    public void Finished(RenamePlan plan) => Write(new { time = DateTimeOffset.Now, step = "finished", from = plan.RomPath });

    public void Failed(RenamePlan plan, Exception error) =>
        Write(new { time = DateTimeOffset.Now, step = "failed", from = plan.RomPath, error = error.Message });

    private void Write(object entry) => File.AppendAllText(path, JsonSerializer.Serialize(entry, Json) + Environment.NewLine);
}
