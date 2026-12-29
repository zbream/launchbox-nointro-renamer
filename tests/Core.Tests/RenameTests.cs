using System.IO.Compression;
using System.Text;

namespace NoIntroRenamer.Core.Tests;

public sealed class RenameTests : TestFiles
{
    private const string NewName = "Game, The (USA)";
    private static readonly byte[] Rom = Random(2048);
    private static readonly byte[] Hack = Random(3000);
    private static readonly byte[] SaveData = [1, 2, 3];
    private EmulatorInfo NoSaveFolders => new(At("no-emulator/emulator.exe"), ExtractsZips: false);

    // ---------- Renaming ----------

    [Fact]
    public void Renames_the_zip_the_file_inside_and_the_save_beside_it()
    {
        var rom = Zip("roms/Old.zip", ("Inside.smc", Rom));
        Save("roms/Old.sav", SaveData);
        Save("roms/Other.sav", [9]);

        Rename(MakePlan(rom));

        Assert.Equal([$"{NewName}.sav", $"{NewName}.zip", "Other.sav"], FilesIn("roms"));
        var (innerName, contents) = ReadZip($"roms/{NewName}.zip");
        Assert.Equal($"{NewName}.smc", innerName);
        Assert.Equal(Rom, contents);
        Assert.Equal(SaveData, File.ReadAllBytes(At($"roms/{NewName}.sav")));
    }

    [Fact]
    public void Renames_a_loose_file()
    {
        Rename(MakePlan(Save("roms/Old.sfc", Rom)));
        Assert.Equal([$"{NewName}.sfc"], FilesIn("roms"));
    }

    // ---------- The zip is already correct, but the file inside isn't ----------

    [Fact]
    public void Renames_only_the_inside_when_the_zip_is_already_correct()
    {
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom)));
        Assert.Equal(plan.RomPath, plan.NewRomPath);
        Rename(plan);

        Assert.Equal([$"{NewName}.zip"], FilesIn("roms"));
        var (innerName, contents) = ReadZip($"roms/{NewName}.zip");
        Assert.Equal($"{NewName}.smc", innerName);
        Assert.Equal(Rom, contents);
    }

    [Fact]
    public void Correct_zip_renames_a_save_named_after_the_inside()
    {
        var emulator = Emulator("fceux.exe");
        Save("emu/sav/Inside.sav", SaveData);
        Rename(MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom)), emulator));
        Assert.Equal([$"{NewName}.sav"], FilesIn("emu/sav"));
    }

    [Fact]
    public void Correct_zip_with_a_correct_save_has_no_warning()
    {
        var emulator = Emulator("snes9x.exe");
        Save($"emu/Saves/{NewName}.srm", SaveData);
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom)), emulator);
        Assert.Empty(plan.Warnings);
        Rename(plan);
        Assert.Equal(SaveData, File.ReadAllBytes(At($"emu/Saves/{NewName}.srm")));
    }

    [Fact]
    public void Correct_zip_with_a_correct_save_leaves_an_older_save_alone()
    {
        var emulator = Emulator("snes9x.exe");
        Save($"emu/Saves/{NewName}.srm", [1]);
        File.SetLastWriteTimeUtc(Save("emu/Saves/Inside.srm", [2]), DateTime.UtcNow.AddDays(-1));
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom)), emulator);
        Assert.Contains("left alone", Assert.Single(plan.Warnings));
        Rename(plan);
        Assert.Equal(["Inside.srm", $"{NewName}.srm"], FilesIn("emu/Saves").Order(StringComparer.Ordinal).Reverse());
        Assert.Equal([1], File.ReadAllBytes(At($"emu/Saves/{NewName}.srm")));
    }

    [Fact]
    public void Correct_zip_is_refused_when_the_other_save_is_newer()
    {
        File.SetLastWriteTimeUtc(Save($"emu/Saves/{NewName}.srm", [1]), DateTime.UtcNow.AddDays(-1));
        Save("emu/Saves/Inside.srm", [2]);
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom)), Emulator("emulator.exe"));
        Assert.Equal(PlanStatus.CannotRename, plan.Status);
    }

    [Fact]
    public void Correct_zip_is_put_back_when_not_committed()
    {
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom)));
        var before = Snapshot();
        using (RenameTransaction.Apply(plan)) Assert.NotEqual(before, Snapshot());
        Assert.Equal(before, Snapshot());
    }

    // ---------- Other renames ----------

    [Fact]
    public void Renames_when_only_capital_letters_change()
    {
        Rename(MakePlan(Zip("roms/game, the (usa).zip", ("game, the (usa).smc", Rom))));
        Assert.Equal([$"{NewName}.zip"], FilesIn("roms"));
    }

    [Fact]
    public void Leaves_a_correct_game_alone()
    {
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ($"{NewName}.smc", Rom)));
        Assert.Equal(PlanStatus.AlreadyCorrect, plan.Status);
        Assert.False(plan.HasSaves);
    }

    [Fact]
    public void Lists_everything_checked_for_a_correct_game()
    {
        var emulator = Emulator("snes9x.exe");
        var beside = Save($"roms/{NewName}.sav", SaveData);
        var inEmulator = Save($"emu/Saves/{NewName}.srm", SaveData);
        var plan = MakePlan(Zip($"roms/{NewName}.zip", ($"{NewName}.smc", Rom)), emulator);
        Assert.Equal(PlanStatus.AlreadyCorrect, plan.Status);
        Assert.Equal($"{NewName}.smc", plan.InnerName);
        Assert.Equal([beside, inEmulator], plan.CorrectCompanions);
        Assert.True(plan.HasSaves);
    }

    // ---------- Saves in the emulator's folder ----------

    [Theory]
    [InlineData("snes9x.exe", "Saves/Old.srm", "Saves/Game, The (USA).srm")]
    [InlineData("snes9x.exe", "Saves/Old.000", "Saves/Game, The (USA).000")]
    [InlineData("fceux.exe", "sav/Inside.sav", "sav/Game, The (USA).sav")]
    [InlineData("retroarch.exe", "saves/Core/Old.srm", "saves/Core/Game, The (USA).srm")]
    [InlineData("retroarch.exe", "states/Old.state.auto", "states/Game, The (USA).state.auto")]
    [InlineData("fusion.exe", "Old.srm", "Game, The (USA).srm")]
    public void Renames_saves_in_known_emulator_folders(string exe, string save, string expected)
    {
        var emulator = Emulator(exe);
        Save($"emu/{save}", SaveData);
        var plan = MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), emulator);
        Assert.DoesNotContain(RenamePlanner.NoSavesWarning, plan.Warnings);
        Rename(plan);
        Assert.False(File.Exists(At($"emu/{save}")));
        Assert.Equal(SaveData, File.ReadAllBytes(At($"emu/{expected}")));
    }

    [Theory]
    [InlineData("Old 2.srm")]
    [InlineData("Older.srm")]
    [InlineData("Old. Part Two.srm")]
    public void Leaves_similarly_named_saves_alone(string save)
    {
        Save($"emu/Saves/{save}", SaveData);
        var plan = MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), Emulator("snes9x.exe"));
        Assert.Empty(plan.Companions);
        Assert.Contains(RenamePlanner.NoSavesWarning, plan.Warnings);
    }

    [Theory]
    [InlineData("Old.srm", "Inside.srm", false, "Old.srm")]
    [InlineData("Inside.srm", "Old.srm", false, "Inside.srm")]
    [InlineData("Old.srm", "Inside.srm", true, "Inside.srm")] // the emulator never sees the zip's name
    public void Picks_one_save_when_both_names_have_one(string newer, string older, bool extractsZips, string expected)
    {
        File.SetLastWriteTimeUtc(Save($"emu/Saves/{older}", [1]), DateTime.UtcNow.AddDays(-1));
        Save($"emu/Saves/{newer}", [2]);
        var emulator = Emulator("emulator.exe") with { ExtractsZips = extractsZips };
        var plan = MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), emulator);
        Assert.Equal(expected, Path.GetFileName(Assert.Single(plan.Companions).From));
        Assert.Contains(plan.Warnings, w => w.Contains("left alone"));
    }

    [Fact]
    public void Leaves_a_save_alone_when_another_game_has_the_same_name()
    {
        Save("roms/Old.sav", SaveData);
        var plan = MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), others: [At("elsewhere/Old.zip")]);
        Assert.Empty(plan.Companions);
        Assert.Contains(plan.Warnings, w => w.Contains("another game"));
    }

    [Fact]
    public void Leaves_saves_in_checksum_folders_alone()
    {
        Save("emu/Save/OLD-BC5E1F81400AD41F195C8B2D3BCFD58A/Old.eep", SaveData);
        var plan = MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), Emulator("emulator.exe"));
        Assert.Empty(plan.Companions);
        Assert.DoesNotContain(RenamePlanner.NoSavesWarning, plan.Warnings);
    }

    [Fact]
    public void Renames_every_file_beside_the_rom_whatever_its_type()
    {
        string[] endings = [".sav", ".pdf", ".sfc", ".unheard-of-save-type", ".state.auto"];
        foreach (var ending in endings) Save($"roms/Old{ending}", SaveData);
        Rename(MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom))));
        Assert.Equal(endings.Append(".zip").Select(e => NewName + e).Order(StringComparer.Ordinal), FilesIn("roms"));
    }

    [Fact]
    public void Leaves_another_library_game_with_the_same_name_alone()
    {
        var other = Save("roms/Old.sfc", [5]);
        Assert.Empty(MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), others: [other]).Companions);
    }

    [Fact]
    public void Leaves_games_without_an_emulator_alone()
    {
        var plan = MakePlan(Save("roms/setup.exe", Rom), new EmulatorInfo(null, false));
        Assert.Equal(PlanStatus.CannotRename, plan.Status);
    }

    // ---------- Hacks ----------

    [Fact]
    public void Marks_an_unknown_rom_as_a_hack_with_its_saves()
    {
        var emulator = Emulator("snes9x.exe");
        Save("emu/Saves/Old.srm", SaveData);
        Save("roms/Old-1.pcm", SaveData);
        Rename(PlanAsHack(Zip("roms/Old.zip", ("Inside.smc", Hack)), emulator));

        Assert.Equal(["Old [Hack]-1.pcm", "Old [Hack].zip"], FilesIn("roms"));
        Assert.Equal(["Old [Hack].srm"], FilesIn("emu/Saves"));
        var (innerName, contents) = ReadZip("roms/Old [Hack].zip");
        Assert.Equal("Old [Hack].smc", innerName);
        Assert.Equal(Hack, contents);
        Assert.Equal(PlanStatus.AlreadyCorrect, MakePlan(At("roms/Old [Hack].zip"), emulator).Status);
    }

    [Fact]
    public void Fixes_the_inside_of_a_zip_already_marked_as_a_hack()
    {
        Rename(MakePlan(Zip("roms/Old [Hack].zip", ("Inside.smc", Hack))));
        Assert.Equal("Old [Hack].smc", ReadZip("roms/Old [Hack].zip").Name);
    }

    [Fact]
    public void A_known_release_wrongly_marked_as_a_hack_gets_its_own_name()
    {
        Rename(MakePlan(Save("roms/Old [Hack].sfc", Rom)));
        Assert.Equal([$"{NewName}.sfc"], FilesIn("roms"));
    }

    [Fact]
    public void Only_unknown_roms_can_be_marked_as_hacks()
    {
        Assert.Null(MakePlan(Save("roms/Old.7z", Hack)).IsHack);
        Assert.Null(MakePlan(At("roms/missing.sfc")).IsHack);
        Assert.Null(MakePlan(Save("roms/setup.exe", Hack), new EmulatorInfo(null, false)).IsHack);
        Save($"roms/{NewName}.sfc", [7]);
        Assert.Null(MakePlan(Save("roms/Old.sfc", Rom)).IsHack);
    }

    [Theory]
    [InlineData("Old [Hack]", "Old")]
    [InlineData("Old [hack] (v1.2)", "Old (v1.2)")]
    [InlineData("[Hack] Old", "Old")]
    public void Unmarks_a_hack_with_its_saves(string marked, string expected)
    {
        var emulator = Emulator("snes9x.exe");
        Save($"emu/Saves/{marked}.srm", SaveData);
        var planner = new RenamePlanner(Pack((NewName, Rom)));
        var current = planner.Plan(Zip($"roms/{marked}.zip", ($"{marked}.smc", Hack)), emulator, []);
        Assert.Equal((PlanStatus.AlreadyCorrect, true), (current.Status, current.IsHack));

        Rename(planner.PlanHack(current, false, emulator, []));

        Assert.Equal([$"{expected}.zip"], FilesIn("roms"));
        Assert.Equal($"{expected}.smc", ReadZip($"roms/{expected}.zip").Name);
        Assert.Equal([$"{expected}.srm"], FilesIn("emu/Saves"));
        Assert.False(MakePlan(At($"roms/{expected}.zip"), emulator).IsHack);
    }

    [Theory]
    [InlineData("Old", PlanStatus.CannotRename, PlanStatus.Ready)]
    [InlineData("Old [Hack]", PlanStatus.AlreadyCorrect, PlanStatus.Ready)]
    public void Changing_your_mind_about_a_hack_gives_the_same_plans_again(string name, PlanStatus before, PlanStatus switched)
    {
        var planner = new RenamePlanner(Pack((NewName, Rom)));
        var plan = planner.Plan(Zip($"roms/{name}.zip", ($"{name}.smc", Hack)), NoSaveFolders, []);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(before, plan.Status);
            plan = planner.PlanHack(plan, !plan.IsHack!.Value, NoSaveFolders, []);
            Assert.Equal(switched, plan.Status);
            plan = planner.PlanHack(plan, !plan.IsHack!.Value, NoSaveFolders, []);
        }
        Assert.Equal(before, plan.Status);
    }

    [Fact]
    public void Refuses_a_hack_name_that_is_taken()
    {
        Save("roms/Old [Hack].sfc", [7]);
        Assert.Equal(PlanStatus.CannotRename, PlanAsHack(Save("roms/Old.sfc", Hack)).Status);
    }

    [Fact]
    public void Marking_a_hack_leaves_files_just_renamed_for_another_game_alone()
    {
        var planner = new RenamePlanner(Pack((NewName, Rom)));
        var hack = Zip($"roms/{NewName}.zip", ("Inside.smc", Hack));
        var original = Save("roms/Old.sfc", Rom);
        var unknown = planner.Plan(hack, NoSaveFolders, [original]);
        Rename(planner.Plan(original, NoSaveFolders, [hack]));

        Rename(planner.PlanHack(unknown, true, NoSaveFolders, [original]));

        Assert.Equal([$"{NewName} [Hack].zip", $"{NewName}.sfc"], FilesIn("roms"));
    }

    // ---------- Never overwriting ----------

    [Theory]
    [InlineData("roms/Game, The (USA).zip")]
    [InlineData("roms/Game, The (USA).sav")]
    [InlineData("emu/Saves/Game, The (USA).srm")]
    public void Refuses_when_a_new_name_is_taken(string existing)
    {
        var emulator = Emulator("snes9x.exe");
        Save("roms/Old.sav", SaveData);
        Save("emu/Saves/Old.srm", SaveData);
        Save(existing, [7]);
        Assert.Equal(PlanStatus.CannotRename, MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), emulator).Status);
    }

    [Fact]
    public void Refuses_the_second_of_two_copies_in_one_batch()
    {
        var planner = new RenamePlanner(Pack((NewName, Rom)));
        Assert.Equal(PlanStatus.Ready, planner.Plan(Zip("roms/A.zip", ("a.smc", Rom)), NoSaveFolders, []).Status);
        Assert.Equal(PlanStatus.CannotRename, planner.Plan(Zip("roms/B.zip", ("b.smc", Rom)), NoSaveFolders, []).Status);
    }

    // ---------- Putting things back ----------

    [Fact]
    public void Puts_everything_back_when_not_committed()
    {
        var plan = PlanWithSave();
        var before = Snapshot();
        using (RenameTransaction.Apply(plan)) Assert.NotEqual(before, Snapshot());
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Puts_everything_back_when_a_save_is_locked()
    {
        var plan = PlanWithSave();
        var before = Snapshot();
        using (File.Open(At("roms/Old.sav"), FileMode.Open, FileAccess.Read, FileShare.Read))
            Assert.ThrowsAny<IOException>(() => RenameTransaction.Apply(plan));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Puts_everything_back_when_a_name_is_taken_after_planning()
    {
        var plan = PlanWithSave();
        Save($"roms/{NewName}.sav", [7]);
        var before = Snapshot();
        Assert.ThrowsAny<IOException>(() => RenameTransaction.Apply(plan));
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Logs_enough_to_reverse_a_rename()
    {
        var log = At("log.jsonl");
        new RenameLog(log).Starting(PlanWithSave());
        var text = File.ReadAllText(log);
        Assert.Contains("Old.zip", text);
        Assert.Contains($"{NewName}.sav", text);
    }

    // ---------- Helpers ----------

    private RenamePlan MakePlan(string rom, EmulatorInfo? emulator = null, string[]? others = null) =>
        new RenamePlanner(Pack((NewName, Rom))).Plan(rom, emulator ?? NoSaveFolders, others ?? []);

    private RenamePlan PlanAsHack(string rom, EmulatorInfo? emulator = null)
    {
        var planner = new RenamePlanner(Pack((NewName, Rom)));
        return planner.PlanHack(planner.Plan(rom, emulator ?? NoSaveFolders, []), true, emulator ?? NoSaveFolders, []);
    }

    private RenamePlan PlanWithSave()
    {
        Save("roms/Old.sav", SaveData);
        return MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)));
    }

    private static void Rename(RenamePlan plan)
    {
        Assert.Equal(PlanStatus.Ready, plan.Status);
        using var transaction = RenameTransaction.Apply(plan);
        Assert.Null(transaction.Commit());
    }

    private EmulatorInfo Emulator(string exe) => new(Save($"emu/{exe}", []), ExtractsZips: false);

    private string At(string name) => Path.GetFullPath(name, Folder);

    private string[] FilesIn(string folder) =>
        [.. Directory.EnumerateFiles(At(folder)).Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal)];

    // Every file with its contents, so a rollback has to restore both.
    private string Snapshot()
    {
        var text = new StringBuilder();
        foreach (var file in Directory.EnumerateFiles(At("roms")).Order(StringComparer.Ordinal))
            text.AppendLine($"{file} {Convert.ToHexString(File.ReadAllBytes(file))}");
        return text.ToString();
    }

    private (string Name, byte[] Contents) ReadZip(string name)
    {
        using var zip = ZipFile.OpenRead(At(name));
        var entry = Assert.Single(zip.Entries);
        using var stream = entry.Open();
        using var contents = new MemoryStream();
        stream.CopyTo(contents);
        return (entry.Name, contents.ToArray());
    }
}
