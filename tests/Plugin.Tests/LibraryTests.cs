using Unbroken.LaunchBox.Plugins.Data;

namespace NoIntroRenamer.Plugin.Tests;

public class LibraryTests
{
    private const string Root = @"C:\LB";
    private readonly FakeData _data = new();

    [Fact]
    public void Updates_every_entry_that_uses_the_file_and_keeps_each_path_style()
    {
        var relative = _data.Add(new FakeGame("1") { ApplicationPath = @"Games\Old.zip", ManualPath = @"Games\Old.pdf" });
        var absolute = _data.Add(new FakeGame("2") { ApplicationPath = @"C:\LB\Games\Old.zip" });
        var app = new FakeApp("a") { ApplicationPath = @"games\old.zip", UseEmulator = true };
        var viaApp = _data.Add(new FakeGame("3") { ApplicationPath = @"Games\Else.zip", Apps = [app] });
        var library = new Library(_data, Root);

        library.Update(new RenamePlan(@"C:\LB\Games\Old.zip", PlanStatus.Ready, "")
        {
            NewRomPath = @"C:\LB\Games\New.zip", Companions = [new(@"C:\LB\Games\Old.pdf", @"C:\LB\Games\New.pdf")],
        });

        Assert.Equal(@"Games\New.zip", relative.ApplicationPath);
        Assert.Equal(@"Games\New.pdf", relative.ManualPath);
        Assert.Equal(@"C:\LB\Games\New.zip", absolute.ApplicationPath);
        Assert.Equal(@"Games\New.zip", app.ApplicationPath);
        Assert.Equal(@"Games\Else.zip", viaApp.ApplicationPath);
    }

    [Fact]
    public void Updates_the_file_name_stored_in_playlists()
    {
        _data.Add(new FakeGame("1") { ApplicationPath = @"Games\Old.zip" });
        var entry = new FakePlaylistGame { GameId = "1", GameFileName = "Old.zip" };
        var other = new FakePlaylistGame { GameId = "2", GameFileName = "Old.zip" };
        _data.Playlist.Entries = [entry, other];

        new Library(_data, Root).Update(new RenamePlan(@"C:\LB\Games\Old.zip", PlanStatus.Ready, "") { NewRomPath = @"C:\LB\Games\New.zip" });

        Assert.Equal("New.zip", entry.GameFileName);
        Assert.Equal("Old.zip", other.GameFileName);
    }

    [Fact]
    public void Finds_each_rom_once_with_its_emulator_and_platform()
    {
        _data.Emulators = [new FakeEmulator("emu") { ApplicationPath = @"..\Emu\x.exe", Platforms = [new FakeEmulatorPlatform { Platform = "My SNES", IsDefault = true, AutoExtract = true }] }];
        _data.ScrapeAs["My SNES"] = "Super Nintendo Entertainment System";
        var game = _data.Add(new FakeGame("1")
        {
            Platform = "My SNES", ApplicationPath = @"Games\A.zip",
            Apps = [new FakeApp("same") { ApplicationPath = @"Games\A.zip", UseEmulator = true }, new FakeApp("guide") { ApplicationPath = @"Games\A.pdf" }],
        });
        _data.Add(new FakeGame("2") { Platform = "My SNES", ApplicationPath = @"Games\B.zip" });

        var rom = Assert.Single(new Library(_data, Root).RomsOf([game]));

        Assert.Equal(@"C:\LB\Games\A.zip", rom.Path);
        Assert.Equal("Super Nintendo Entertainment System", rom.Platform);
        Assert.Equal(new EmulatorInfo(@"C:\Emu\x.exe", true), rom.Emulator);
        Assert.Equal([@"C:\LB\Games\B.zip"], rom.OtherRoms);
    }
}
