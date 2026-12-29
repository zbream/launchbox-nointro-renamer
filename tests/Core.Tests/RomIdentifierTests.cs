namespace NoIntroRenamer.Core.Tests;

public sealed class RomIdentifierTests : TestFiles
{
    // ---------- Storage formats ----------

    [Fact]
    public void Matches_a_file_stored_exactly_as_listed()
    {
        var rom = Random(2048);
        AssertMatches(listed: rom, stored: rom);
    }

    [Fact]
    public void Ignores_the_NES_header()
    {
        var rom = Random(2048);
        AssertMatches(rom, [.. "NES\x1a"u8, .. new byte[12], .. rom]);
    }

    [Fact]
    public void Undoes_both_N64_byte_orders()
    {
        byte[] z64 = [0x80, 0x37, 0x12, 0x40, 1, 2, 3, 4];
        AssertMatches(z64, [0x37, 0x80, 0x40, 0x12, 2, 1, 4, 3]);
        AssertMatches(z64, [0x40, 0x12, 0x37, 0x80, 4, 3, 2, 1]);
    }

    [Fact]
    public void Ignores_a_SNES_copier_header()
    {
        var rom = Random(2048);
        AssertMatches(rom, [.. new byte[512], .. rom]);
    }

    [Fact]
    public void Uninterleaves_a_Genesis_smd()
    {
        var rom = Random(32768);
        var smd = new List<byte>(new byte[512]);
        foreach (var block in rom.Chunk(16384))
        {
            smd.AddRange(block.Where((_, i) => i % 2 == 1));
            smd.AddRange(block.Where((_, i) => i % 2 == 0));
        }
        AssertMatches(rom, [.. smd]);
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0xFF)]
    public void Restores_a_trimmed_end(byte blank)
    {
        var start = Random(3000);
        AssertMatches([.. start, .. Enumerable.Repeat(blank, 4096 - 3000)], start);
    }

    // ---------- Things that can't be renamed ----------

    [Fact]
    public void Reports_unknown_contents()
    {
        var result = Pack(("Game (USA)", Random(2048))).Identify(Save("a.sfc", new byte[2048]));
        Assert.Equal(IdentifyStatus.NotRecognised, result.Status);
    }

    [Fact]
    public void Reports_every_name_when_the_same_contents_are_listed_twice()
    {
        var rom = Random(2048);
        var result = Pack(("B (USA)", rom), ("A (USA)", rom)).Identify(Save("a.sfc", rom));
        Assert.Equal(IdentifyStatus.Ambiguous, result.Status);
        Assert.Equal(["A (USA)", "B (USA)"], result.Names);
    }

    [Theory]
    [InlineData("a.7z", IdentifyStatus.UnsupportedArchive)]
    [InlineData("broken.zip", IdentifyStatus.Unreadable)]
    [InlineData("empty.sfc", IdentifyStatus.NotRecognised)]
    public void Reports_files_it_cannot_use(string name, IdentifyStatus expected)
    {
        var contents = name == "empty.sfc" ? [] : Random(100);
        Assert.Equal(expected, Pack(("Game", Random(2048))).Identify(Save(name, contents)).Status);
    }

    [Fact]
    public void Reports_missing_files()
    {
        Assert.Equal(IdentifyStatus.MissingFile, Pack(("Game", Random(2048))).Identify(Path.Combine(Folder, "none.sfc")).Status);
    }

    // ---------- Zips ----------

    [Fact]
    public void Looks_inside_a_zip_and_reports_the_inner_name()
    {
        var rom = Random(2048);
        var result = Pack(("Game (USA)", rom)).Identify(Zip("Outer.zip", ("Inner.sfc", rom)));
        Assert.Equal(IdentifyStatus.Matched, result.Status);
        Assert.Equal(["Game (USA)"], result.Names);
        Assert.Equal("Inner.sfc", result.InnerName);
    }

    [Fact]
    public void Skips_zips_with_several_files()
    {
        var identifier = Pack(("Game", Random(2048)));
        Assert.Equal(IdentifyStatus.NotOneFileInArchive, identifier.Identify(Zip("two.zip", ("a.sfc", [1]), ("b.sfc", [2]))).Status);
    }

    [Fact]
    public void The_shipped_lists_load_and_name_a_known_game()
    {
        var pack = DatPack.Load(Path.Combine(AppContext.BaseDirectory, "no-intro.zip"));
        Assert.True(pack.Count > 100_000);
        Assert.Equal(["Super Mario World (USA)"], pack.Find(524288, "6b47bb75d16514b6a476aa0c73a683a2a4c18765"));
    }

    // ---------- Helpers ----------

    private void AssertMatches(byte[] listed, byte[] stored)
    {
        var result = Pack(("Game & Co (USA)", listed)).Identify(Save("whatever.bin", stored));
        Assert.Equal(IdentifyStatus.Matched, result.Status);
        Assert.Equal(["Game & Co (USA)"], result.Names);
    }
}
