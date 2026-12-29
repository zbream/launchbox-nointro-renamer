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
    [InlineData(2, 5, 1, 9, "2 of 9 games can be renamed. Nothing changes until you press Rename.")]
    [InlineData(0, 75, 20, 113, "75 already correct, 20 not recognized, and 18 can't be renamed.")]
    [InlineData(0, 75, 0, 113, "75 already correct and 38 can't be renamed.")]
    [InlineData(0, 75, 0, 75, "All 75 games are already correct.")]
    [InlineData(0, 1, 0, 1, "This game is already correct.")]
    [InlineData(0, 0, 3, 3, "None of these games are recognized.")]
    [InlineData(0, 0, 1, 1, "This game isn't recognized.")]
    [InlineData(0, 0, 0, 4, "None of these games can be renamed.")]
    [InlineData(0, 0, 0, 1, "This game can't be renamed.")]
    public void Summarizes_the_check(int ready, int correct, int unknown, int total, string expected) =>
        Assert.Equal(expected, RenameWindow.Summarize(ready, correct, unknown, total));

    [Fact]
    public void An_unknown_game_has_its_own_section_until_it_is_named()
    {
        var plan = new RenamePlan(@"C:\Roms\Old.zip", PlanStatus.NotRecognised, "Why") { CanChooseName = true };
        var row = new PlanRow("Game", plan);
        Assert.Equal((RowGroup.NotRecognised, "Why", true, false), (row.Group, row.Note, row.CanChooseName, row.CanSelect));

        row = new PlanRow("Game", plan with { Status = PlanStatus.Ready });
        Assert.Equal((RowGroup.Ready, true, true), (row.Group, row.CanChooseName, row.CanSelect));
        row.Outcome = "✓ Renamed";
        Assert.False(row.CanChooseName);
    }

    [Theory]
    [InlineData("Old", "Old", false)]
    [InlineData("Old [Hack]", "Old", true)]
    [InlineData("Old [hack]", "Old", true)]
    [InlineData("Old [Hack] (v1.2)", "Old [Hack] (v1.2)", false)]
    public void Shows_a_hack_tag_at_the_end_as_a_tick(string name, string shown, bool ticked) =>
        Assert.Equal((shown, ticked), CustomNameWindow.Split(name));

    [Theory]
    [InlineData(" Legend of Zelda, The - XXX ", true, "Legend of Zelda, The - XXX [Hack]")]
    [InlineData("Old", false, "Old")]
    [InlineData("Old [Hack]", true, "Old [Hack]")] // typed by hand as well
    public void Adds_the_hack_tag_once(string typed, bool ticked, string expected) =>
        Assert.Equal(expected, CustomNameWindow.Join(typed, ticked));

    [Theory]
    [InlineData("Legend of Zelda, The - XXX", true)]
    [InlineData("Zelda: XXX", false)]
    [InlineData("  ", false)]
    public void Checks_a_typed_name(string typed, bool usable) => Assert.Equal(usable, CustomNameWindow.Problem(typed) is null);
}
