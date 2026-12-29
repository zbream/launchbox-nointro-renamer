using System.Drawing;
using System.IO;
using System.Windows;
using Unbroken.LaunchBox.Plugins;
using Unbroken.LaunchBox.Plugins.Data;
using Unbroken.LaunchBox.Plugins.Services.Storage;

namespace NoIntroRenamer.Plugin;

/// <summary>The right-click option on one or more games.</summary>
public sealed class RenameMenuItem(IPluginFileSystemStore store) : IGameMenuItemPlugin
{
    // This DLL is in LaunchBox\Plugins\NoIntroRenamer.
    private static readonly string PluginFolder = Path.GetDirectoryName(typeof(RenameMenuItem).Assembly.Location)!;
    private static readonly string LaunchBoxFolder = Path.GetFullPath(Path.Combine(PluginFolder, "..", ".."));

    public string Caption => "Standardize File Names";
    public Image? IconImage => null;
    public bool SupportsMultipleGames => true;
    public bool ShowInLaunchBox => true;
    public bool ShowInBigBox => false;
    public bool GetIsValidForGame(IGame selectedGame) => !string.IsNullOrWhiteSpace(selectedGame.ApplicationPath);
    public bool GetIsValidForGames(IGame[] selectedGames) => selectedGames.Any(GetIsValidForGame);
    public void OnSelected(IGame selectedGame) => OnSelected([selectedGame]);

    // LaunchBox shows a wait cursor until this returns, so open the window afterwards.
    public void OnSelected(IGame[] selectedGames) =>
        Application.Current.Dispatcher.BeginInvoke(() => ShowWindow(selectedGames));

    private void ShowWindow(IGame[] games)
    {
        try
        {
            var library = new Library(PluginHelper.DataManager, LaunchBoxFolder);
            var log = new RenameLog(Path.Combine(store.RootDirectory, "renames.jsonl"));
            new RenameWindow(library, library.RomsOf(games), Path.Combine(PluginFolder, "no-intro.zip"), log) { Owner = Application.Current.MainWindow }.ShowDialog();
        }
        catch (Exception e) // an error here would otherwise crash LaunchBox
        {
            MessageBox.Show(e.Message, Caption, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
