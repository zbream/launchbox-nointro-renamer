// Only the members this plugin uses, with signatures copied from LaunchBox 14.1.
// Interfaces the plugin implements (the *Plugin ones) must be complete. The others may be partial.
#pragma warning disable CA1050
using System.Drawing;
using Unbroken.LaunchBox.Plugins.Data;

namespace Unbroken.LaunchBox.Plugins
{
    public interface IGameMenuItemPlugin
    {
        bool SupportsMultipleGames { get; }
        string Caption { get; }
        Image? IconImage { get; }
        bool ShowInLaunchBox { get; }
        bool ShowInBigBox { get; }
        bool GetIsValidForGame(IGame selectedGame);
        bool GetIsValidForGames(IGame[] selectedGames);
        void OnSelected(IGame selectedGame);
        void OnSelected(IGame[] selectedGames);
    }

    public interface ISystemMenuItemPlugin
    {
        string Caption { get; }
        Image? IconImage { get; }
        bool ShowInLaunchBox { get; }
        bool ShowInBigBox { get; }
        bool AllowInBigBoxWhenLocked { get; }
        void OnSelected();
    }

    public static class PluginHelper
    {
        public static IDataManager DataManager { get; set; } = null!;
    }
}

namespace Unbroken.LaunchBox.Plugins.Data
{
    public interface IDataManager
    {
        IGame[] GetAllGames();
        IGame? GetGameById(string id);
        IEmulator[] GetAllEmulators();
        IPlatform? GetPlatformByName(string name);
        IPlaylist[] GetAllPlaylists();
        void BackgroundReloadSave(Action changes);
    }

    public interface IGame
    {
        string Id { get; }
        string Title { get; set; }
        string? Platform { get; set; }
        string? EmulatorId { get; set; }
        string? ApplicationPath { get; set; }
        string? ManualPath { get; set; }
        string? MusicPath { get; set; }
        string? VideoPath { get; set; }
        IAdditionalApplication[] GetAllAdditionalApplications();
    }

    public interface IAdditionalApplication
    {
        string Id { get; }
        string? ApplicationPath { get; set; }
        string? EmulatorId { get; set; }
        bool UseEmulator { get; set; }
    }

    public interface IEmulator
    {
        string Id { get; }
        string? ApplicationPath { get; set; }
        bool AutoExtract { get; set; }
        IEmulatorPlatform[] GetAllEmulatorPlatforms();
    }

    public interface IEmulatorPlatform
    {
        string? Platform { get; set; }
        bool IsDefault { get; set; }
        bool? AutoExtract { get; set; }
    }

    public interface IPlatform
    {
        string? ScrapeAs { get; set; }
    }

    public interface IPlaylist
    {
        IPlaylistGame[] GetAllPlaylistGames();
    }

    public interface IPlaylistGame
    {
        string? GameId { get; set; }
        string? GameFileName { get; set; }
    }
}

namespace Unbroken.LaunchBox.Plugins.Services.Storage
{
    public interface IPluginFileSystemStore
    {
        string RootDirectory { get; }
    }
}
