namespace NoIntroRenamer.Plugin.Tests;

public class PlanRowTests
{
    [Fact]
    public void Lists_each_folder_once_with_the_files_renamed_in_it()
    {
        var row = new PlanRow("Game", new RenamePlan(@"C:\Roms\Old.zip", PlanStatus.Ready, "")
        {
            NewRomPath = @"C:\Roms\New.zip", InnerName = "Inside.sfc", NewInnerName = "New.sfc",
            Companions = [new(@"C:\Emu\Saves\Old.srm", @"C:\Emu\Saves\New.srm"), new(@"C:\Roms\Old.sav", @"C:\Roms\New.sav")],
        });

        Assert.Equal([@"C:\Roms", @"C:\Emu\Saves"], row.Folders.Select(f => f.Folder));
        Assert.Equal(["Old.zip → New.zip", "Inside.sfc → New.sfc", "Old.sav → New.sav"], row.Folders[0].Files.Split(Environment.NewLine));
        Assert.Equal("Old.srm → New.srm", row.Folders[1].Files);
        Assert.Equal(RowGroup.Ready, row.Group);
    }

    [Fact]
    public void Lists_every_file_of_a_correct_game()
    {
        var row = new PlanRow("Game", new RenamePlan(@"C:\Roms\Game.zip", PlanStatus.AlreadyCorrect, "")
        {
            InnerName = "Game.sfc", CorrectCompanions = [@"C:\Emu\Saves\Game.srm"], HasSaves = true,
        });

        Assert.Equal(["Game.zip", "Game.sfc"], row.Folders[0].Files.Split(Environment.NewLine));
        Assert.Equal(new FolderFiles(@"C:\Emu\Saves", "Game.srm"), row.Folders[1]);
        Assert.Null(row.Note);
    }

    [Fact]
    public void A_heading_ticks_and_clears_only_its_own_games()
    {
        PlanRow Row(string name) => new(name, new RenamePlan($@"C:\Roms\{name}.zip", PlanStatus.Ready, ""));
        var (a, b, elsewhere) = (Row("A"), Row("B"), Row("C"));
        var section = new RowSection(RowGroup.Ready, [a, b]);
        _ = new RowSection(RowGroup.ReadyWithWarnings, [elsewhere]);
        Assert.True(section.IsSelected);

        section.IsSelected = false;
        Assert.False(a.IsSelected || b.IsSelected);
        Assert.True(elsewhere.IsSelected);

        a.IsSelected = true;
        Assert.Null(section.IsSelected);
        section.IsSelected = false; // what a checkbox sends when some are ticked
        Assert.True(a.IsSelected && b.IsSelected);

        a.Outcome = b.Outcome = "✓ Renamed";
        Assert.False(section.CanSelect);
    }

    [Fact]
    public void Leaves_out_a_zip_that_keeps_its_name()
    {
        var row = new PlanRow("Game", new RenamePlan(@"C:\Roms\New.zip", PlanStatus.Ready, "")
        {
            InnerName = "Inside.sfc", NewInnerName = "New.sfc", Warnings = [RenamePlanner.NoSavesWarning],
        });

        Assert.Equal("Inside.sfc → New.sfc", Assert.Single(row.Folders).Files);
        Assert.Equal(RowGroup.ReadyWithWarnings, row.Group);
    }

    [Theory]
    [InlineData(2, 5, 9, "2 of 9 games can be renamed. Nothing changes until you press Rename.")]
    [InlineData(0, 75, 113, "75 already correct, 38 can't be renamed.")]
    [InlineData(0, 75, 75, "All 75 games are already correct.")]
    [InlineData(0, 1, 1, "This game is already correct.")]
    [InlineData(0, 0, 4, "None of these games can be renamed.")]
    [InlineData(0, 0, 1, "This game can't be renamed.")]
    public void Summarizes_the_check(int ready, int correct, int total, string expected) =>
        Assert.Equal(expected, RenameWindow.Summarize(ready, correct, total));
}
