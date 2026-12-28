using System.IO.Compression;
using System.Text;

namespace NoIntroRenamer.Core.Tests;

public sealed class RenameTests : TestFiles
{
    private const string NewName = "Game, The (USA)";
    private static readonly byte[] Rom = Random(2048);
    private static readonly byte[] SaveData = [1, 2, 3];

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

    [Fact]
    public void Renames_only_the_inside_when_the_zip_is_already_correct()
    {
        Rename(MakePlan(Zip($"roms/{NewName}.zip", ("Inside.smc", Rom))));
        Assert.Equal([$"{NewName}.zip"], FilesIn("roms"));
        Assert.Equal($"{NewName}.smc", ReadZip($"roms/{NewName}.zip").Name);
    }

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
    [InlineData("snes9x.exe", "Old.srm")]
    [InlineData("fceux.exe", "Inside.srm")]
    public void Prefers_the_save_this_emulator_uses_when_both_names_have_one(string exe, string expected)
    {
        var emulator = Emulator(exe);
        Save("emu/Saves/Old.srm", [1]);
        Save("emu/Saves/Inside.srm", [2]);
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
    public void Ignores_saves_for_emulators_that_do_not_use_the_file_name()
    {
        Save("emu/Save/Old.pj.zip", SaveData);
        var plan = MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom)), Emulator("Project64.exe"));
        Assert.Empty(plan.Companions);
        Assert.DoesNotContain(RenamePlanner.NoSavesWarning, plan.Warnings);
    }

    [Fact]
    public void Does_not_treat_another_rom_as_a_companion()
    {
        Save("roms/Old.sfc", [5]);
        Assert.Empty(MakePlan(Zip("roms/Old.zip", ("Inside.smc", Rom))).Companions);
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
        var planner = new RenamePlanner(Pack(Snes, (NewName, Rom)));
        var none = new EmulatorInfo(null, false);
        Assert.Equal(PlanStatus.Ready, planner.Plan(Zip("roms/A.zip", ("a.smc", Rom)), Snes, none, []).Status);
        Assert.Equal(PlanStatus.CannotRename, planner.Plan(Zip("roms/B.zip", ("b.smc", Rom)), Snes, none, []).Status);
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
        new RenamePlanner(Pack(Snes, (NewName, Rom))).Plan(rom, Snes, emulator ?? new EmulatorInfo(null, false), others ?? []);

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
