using Unbroken.LaunchBox.Plugins.Data;

namespace NoIntroRenamer.Plugin.Tests;

internal sealed class FakeData : IDataManager
{
    private readonly List<IGame> _games = [];
    public IEmulator[] Emulators { get; set; } = [];
    public Dictionary<string, string> ScrapeAs { get; } = [];
    public FakePlaylist Playlist { get; } = new();

    public FakeGame Add(FakeGame game)
    {
        _games.Add(game);
        return game;
    }

    public IGame[] GetAllGames() => [.. _games];
    public IGame? GetGameById(string id) => _games.FirstOrDefault(g => g.Id == id);
    public IEmulator[] GetAllEmulators() => Emulators;
    public IPlatform? GetPlatformByName(string name) => ScrapeAs.TryGetValue(name, out var real) ? new FakePlatform { ScrapeAs = real } : null;
    public IPlaylist[] GetAllPlaylists() => [Playlist];

    // LaunchBox 14.1 really does run the callback twice.
    public void BackgroundReloadSave(Action changes)
    {
        changes();
        changes();
    }
}

internal sealed class FakeGame(string id) : IGame
{
    public string Id => id;
    public string Title { get; set; } = "";
    public string? Platform { get; set; }
    public string? EmulatorId { get; set; }
    public string? ApplicationPath { get; set; }
    public string? ManualPath { get; set; }
    public string? MusicPath { get; set; }
    public string? VideoPath { get; set; }
    public FakeApp[] Apps { get; init; } = [];
    public IAdditionalApplication[] GetAllAdditionalApplications() => [.. Apps];
}

internal sealed class FakeApp(string id) : IAdditionalApplication
{
    public string Id => id;
    public string? ApplicationPath { get; set; }
    public string? EmulatorId { get; set; }
    public bool UseEmulator { get; set; }
}

internal sealed class FakeEmulator(string id) : IEmulator
{
    public string Id => id;
    public string? ApplicationPath { get; set; }
    public bool AutoExtract { get; set; }
    public IEmulatorPlatform[] Platforms { get; init; } = [];
    public IEmulatorPlatform[] GetAllEmulatorPlatforms() => Platforms;
}

internal sealed class FakeEmulatorPlatform : IEmulatorPlatform
{
    public string? Platform { get; set; }
    public bool IsDefault { get; set; }
    public bool? AutoExtract { get; set; }
}

internal sealed class FakePlatform : IPlatform
{
    public string? ScrapeAs { get; set; }
}

internal sealed class FakePlaylist : IPlaylist
{
    public IPlaylistGame[] Entries { get; set; } = [];
    public IPlaylistGame[] GetAllPlaylistGames() => Entries;
}

internal sealed class FakePlaylistGame : IPlaylistGame
{
    public string? GameId { get; set; }
    public string? GameFileName { get; set; }
}
