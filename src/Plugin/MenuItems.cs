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
    private const string Title = "Rename to No-Intro name";

    public string Caption => "Rename to No-Intro name...";
    public Image? IconImage => null;
    public bool SupportsMultipleGames => true;
    public bool ShowInLaunchBox => true;
    public bool ShowInBigBox => false;
    public bool GetIsValidForGame(IGame selectedGame) => !string.IsNullOrWhiteSpace(selectedGame.ApplicationPath);
    public bool GetIsValidForGames(IGame[] selectedGames) => selectedGames.Any(GetIsValidForGame);
    public void OnSelected(IGame selectedGame) => OnSelected([selectedGame]);

    public void OnSelected(IGame[] selectedGames)
    {
        try
        {
            var settings = new Settings(store);
            var pack = settings.PackPath ?? AskForPack(settings);
            if (pack is null) return;

            var library = new Library(PluginHelper.DataManager, LaunchBoxFolder);
            var window = new RenameWindow(library, library.RomsOf(selectedGames), new DatPack(pack), settings.Log)
            {
                Owner = Application.Current?.MainWindow,
            };
            window.ShowDialog();
        }
        catch (Exception e) // an error here would otherwise reach LaunchBox itself
        {
            MessageBox.Show(e.Message, Title, MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // This DLL is in LaunchBox\Plugins\<plugin>.
    private static string LaunchBoxFolder =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(typeof(RenameMenuItem).Assembly.Location)!, "..", ".."));

    private static string? AskForPack(Settings settings)
    {
        var answer = MessageBox.Show(
            $"This needs No-Intro's list of games. Download the daily pack from:\n\n{Settings.DownloadPage}\n\nThen choose the .zip in the next window.",
            Title, MessageBoxButton.OKCancel, MessageBoxImage.Information);
        return answer == MessageBoxResult.OK ? settings.ChoosePack() : null;
    }
}

/// <summary>The Tools menu option for switching to a newer No-Intro pack.</summary>
public sealed class ChoosePackMenuItem(IPluginFileSystemStore store) : ISystemMenuItemPlugin
{
    public string Caption => "Choose No-Intro pack...";
    public Image? IconImage => null;
    public bool ShowInLaunchBox => true;
    public bool ShowInBigBox => false;
    public bool AllowInBigBoxWhenLocked => false;
    public void OnSelected() => new Settings(store).ChoosePack();
}
