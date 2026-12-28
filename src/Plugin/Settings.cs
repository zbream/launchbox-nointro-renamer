using System.IO;
using Microsoft.Win32;
using Unbroken.LaunchBox.Plugins.Services.Storage;

namespace NoIntroRenamer.Plugin;

/// <summary>Remembers where the No-Intro pack is, in the folder LaunchBox keeps for this plugin.</summary>
public sealed class Settings(IPluginFileSystemStore store)
{
    public const string DownloadPage = "https://datomatic.no-intro.org/index.php?page=download&op=daily&s=64";

    private string PackSetting => Path.Combine(store.RootDirectory, "no-intro-pack.txt");

    public RenameLog Log => new(Path.Combine(store.RootDirectory, "renames.jsonl"));

    public string? PackPath
    {
        get
        {
            var path = File.Exists(PackSetting) ? File.ReadAllText(PackSetting).Trim() : null;
            return File.Exists(path) ? path : null;
        }
    }

    /// <returns>The chosen pack, or null if the user cancelled.</returns>
    public string? ChoosePack()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose the No-Intro daily pack",
            Filter = "No-Intro pack (*.zip)|*.zip",
            FileName = PackPath ?? "",
        };
        if (dialog.ShowDialog() != true) return null;
        File.WriteAllText(PackSetting, dialog.FileName);
        return dialog.FileName;
    }
}
