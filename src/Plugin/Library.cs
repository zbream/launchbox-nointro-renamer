using System.IO;
using Unbroken.LaunchBox.Plugins.Data;

namespace NoIntroRenamer.Plugin;

/// <summary>A ROM to consider renaming, with what LaunchBox knows about it.</summary>
public sealed record RomRequest(string Path, string Platform, EmulatorInfo Emulator, IReadOnlyCollection<string> OtherRoms);

/// <summary>Reads ROM paths from LaunchBox's data and updates them. Use it on LaunchBox's UI thread.</summary>
public sealed class Library
{
    private sealed record Reference(string GameId, string Stored, Action<IGame, string> Update);

    private sealed record Rom(string Path, string? EmulatorId);

    private readonly IDataManager _data;
    private readonly string _launchBoxFolder;
    private readonly Dictionary<string, List<Reference>> _references = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Rom> _roms = [];
    private readonly Dictionary<string, IEmulator> _emulators;

    public Library(IDataManager data, string launchBoxFolder)
    {
        _data = data;
        _launchBoxFolder = launchBoxFolder;
        _emulators = data.GetAllEmulators().DistinctBy(e => e.Id).ToDictionary(e => e.Id);
        foreach (var game in data.GetAllGames()) AddReferences(game);
    }

    public List<RomRequest> RomsOf(IEnumerable<IGame> games)
    {
        var requests = new Dictionary<string, RomRequest>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
        {
            foreach (var rom in RomsOf(game))
            {
                var folder = Path.GetDirectoryName(rom.Path);
                var others = _roms
                    .Where(r => !r.Path.Equals(rom.Path, StringComparison.OrdinalIgnoreCase))
                    .Where(r => r.EmulatorId == rom.EmulatorId
                        || string.Equals(Path.GetDirectoryName(r.Path), folder, StringComparison.OrdinalIgnoreCase))
                    .Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
                requests.TryAdd(rom.Path, new RomRequest(rom.Path, ListPlatform(game), Emulator(rom.EmulatorId, game.Platform), others));
            }
        }
        return [.. requests.Values];
    }

    /// <summary>Points everything that used the old paths at the new ones, and saves.</summary>
    public void Update(RenamePlan plan)
    {
        var moves = plan.Companions.Prepend(new FileMove(plan.RomPath, plan.NewRomPath)).ToList();

        // LaunchBox runs this more than once, so it must only set values, never touch files.
        _data.BackgroundReloadSave(() =>
        {
            foreach (var move in moves)
            {
                foreach (var reference in _references.GetValueOrDefault(move.From, []))
                {
                    if (_data.GetGameById(reference.GameId) is { } game) reference.Update(game, InSameStyle(reference.Stored, move.To));
                }
            }
            UpdatePlaylists(plan);
        });
    }

    private void UpdatePlaylists(RenamePlan plan)
    {
        var gameIds = _references.GetValueOrDefault(plan.RomPath, []).Select(r => r.GameId).ToHashSet();
        foreach (var entry in _data.GetAllPlaylists().SelectMany(p => p.GetAllPlaylistGames()))
        {
            if (entry.GameId is null || !gameIds.Contains(entry.GameId)) continue;
            if (Same(entry.GameFileName, Path.GetFileName(plan.RomPath)))
                entry.GameFileName = Path.GetFileName(plan.NewRomPath);
            else if (Same(entry.GameFileName, Path.GetFileNameWithoutExtension(plan.RomPath)))
                entry.GameFileName = Path.GetFileNameWithoutExtension(plan.NewRomPath);
        }

        static bool Same(string? a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }

    private void AddReferences(IGame game)
    {
        Add(game.ApplicationPath, (g, path) => g.ApplicationPath = path);
        Add(game.ManualPath, (g, path) => g.ManualPath = path);
        Add(game.MusicPath, (g, path) => g.MusicPath = path);
        Add(game.VideoPath, (g, path) => g.VideoPath = path);
        foreach (var app in game.GetAllAdditionalApplications())
        {
            var id = app.Id;
            Add(app.ApplicationPath, (g, path) =>
            {
                if (g.GetAllAdditionalApplications().FirstOrDefault(a => a.Id == id) is { } current) current.ApplicationPath = path;
            });
        }
        _roms.AddRange(RomsOf(game));

        void Add(string? stored, Action<IGame, string> update)
        {
            if (string.IsNullOrWhiteSpace(stored)) return;
            var path = FullPath(stored);
            if (!_references.TryGetValue(path, out var list)) _references[path] = list = [];
            list.Add(new Reference(game.Id, stored, update));
        }
    }

    // Additional applications can be anything, such as a manual or a tool. The ones run by an emulator are ROMs.
    private IEnumerable<Rom> RomsOf(IGame game)
    {
        if (!string.IsNullOrWhiteSpace(game.ApplicationPath))
            yield return new Rom(FullPath(game.ApplicationPath), EmulatorId(game.EmulatorId, game.Platform));
        foreach (var app in game.GetAllAdditionalApplications())
        {
            if (app.UseEmulator && !string.IsNullOrWhiteSpace(app.ApplicationPath))
                yield return new Rom(FullPath(app.ApplicationPath), EmulatorId(app.EmulatorId, game.Platform) ?? game.EmulatorId);
        }
    }

    private string? EmulatorId(string? chosen, string? platform)
    {
        if (chosen is not null && _emulators.ContainsKey(chosen)) return chosen;
        return _emulators.Values.FirstOrDefault(e => e.GetAllEmulatorPlatforms().Any(p => p.IsDefault && p.Platform == platform))?.Id;
    }

    private EmulatorInfo Emulator(string? id, string? platform)
    {
        if (id is null || !_emulators.TryGetValue(id, out var emulator)) return new EmulatorInfo(null, false);
        var exe = string.IsNullOrWhiteSpace(emulator.ApplicationPath) ? null : FullPath(emulator.ApplicationPath);
        var extract = emulator.GetAllEmulatorPlatforms().FirstOrDefault(p => p.Platform == platform)?.AutoExtract;
        return new EmulatorInfo(exe, extract ?? emulator.AutoExtract);
    }

    // People can call a platform anything. "Scrape As" says which standard platform it really is.
    private string ListPlatform(IGame game)
    {
        var name = game.Platform ?? "";
        if (PlatformLists.For(name) is not null) return name;
        var scrapeAs = _data.GetPlatformByName(name)?.ScrapeAs;
        return string.IsNullOrEmpty(scrapeAs) ? name : scrapeAs;
    }

    private string FullPath(string stored) => Path.GetFullPath(stored, _launchBoxFolder);

    // LaunchBox saves whatever it is given, so keep relative paths relative.
    private string InSameStyle(string stored, string newPath) =>
        Path.IsPathFullyQualified(stored) ? newPath : Path.GetRelativePath(_launchBoxFolder, newPath);
}
