namespace NoIntroRenamer.Core.Tests;

public sealed class RomIdentifierTests : TestFiles
{
    // ---------- Storage formats ----------

    [Fact]
    public void Matches_a_file_stored_exactly_as_listed()
    {
        var rom = Random(2048);
        AssertMatches(Snes, "Nintendo - Super Nintendo Entertainment System", listed: rom, stored: rom);
    }

    [Fact]
    public void Ignores_the_NES_header()
    {
        var rom = Random(2048);
        AssertMatches("Nintendo Entertainment System", "Nintendo - Nintendo Entertainment System (Headerless)",
            rom, [.. "NES\x1a"u8, .. new byte[12], .. rom]);
    }

    [Fact]
    public void Undoes_both_N64_byte_orders()
    {
        const string list = "Nintendo - Nintendo 64 (BigEndian)";
        byte[] z64 = [0x80, 0x37, 0x12, 0x40, 1, 2, 3, 4];
        AssertMatches("Nintendo 64", list, z64, [0x37, 0x80, 0x40, 0x12, 2, 1, 4, 3]);
        AssertMatches("Nintendo 64", list, z64, [0x40, 0x12, 0x37, 0x80, 4, 3, 2, 1]);
    }

    [Fact]
    public void Ignores_a_SNES_copier_header()
    {
        var rom = Random(2048);
        AssertMatches(Snes, "Nintendo - Super Nintendo Entertainment System", rom, [.. new byte[512], .. rom]);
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
        AssertMatches("Sega Genesis", "Sega - Mega Drive - Genesis", rom, [.. smd]);
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0xFF)]
    public void Restores_a_trimmed_end(byte blank)
    {
        var start = Random(3000);
        AssertMatches(Snes, "Nintendo - Super Nintendo Entertainment System",
            [.. start, .. Enumerable.Repeat(blank, 4096 - 3000)], start);
    }

    // ---------- Things that can't be renamed ----------

    [Fact]
    public void Reports_unknown_contents()
    {
        var result = Pack(Snes, ("Game (USA)", Random(2048))).Identify(Save("a.sfc", new byte[2048]), Snes);
        Assert.Equal(IdentifyStatus.NotRecognised, result.Status);
    }

    [Fact]
    public void Reports_every_name_when_the_same_contents_are_listed_twice()
    {
        var rom = Random(2048);
        var result = Pack(Snes, ("B (USA)", rom), ("A (USA)", rom)).Identify(Save("a.sfc", rom), Snes);
        Assert.Equal(IdentifyStatus.Ambiguous, result.Status);
        Assert.Equal(["A (USA)", "B (USA)"], result.Names);
    }

    [Theory]
    [InlineData("a.iso", IdentifyStatus.Disc)]
    [InlineData("a.7z", IdentifyStatus.UnsupportedArchive)]
    [InlineData("broken.zip", IdentifyStatus.Unreadable)]
    [InlineData("empty.sfc", IdentifyStatus.NotRecognised)]
    public void Reports_files_it_cannot_use(string name, IdentifyStatus expected)
    {
        var contents = name == "empty.sfc" ? [] : Random(100);
        Assert.Equal(expected, Pack(Snes, ("Game", Random(2048))).Identify(Save(name, contents), Snes).Status);
    }

    [Fact]
    public void Reports_missing_files_and_unknown_platforms()
    {
        var identifier = Pack(Snes, ("Game", Random(2048)));
        Assert.Equal(IdentifyStatus.MissingFile, identifier.Identify(Path.Combine(Folder, "none.sfc"), Snes).Status);
        Assert.Equal(IdentifyStatus.UnknownPlatform, identifier.Identify(Save("a.bin", [1]), "My Platform").Status);
    }

    // ---------- Zips ----------

    [Fact]
    public void Looks_inside_a_zip_and_reports_the_inner_name()
    {
        var rom = Random(2048);
        var result = Pack(Snes, ("Game (USA)", rom)).Identify(Zip("Outer.zip", ("Inner.sfc", rom)), Snes);
        Assert.Equal(IdentifyStatus.Matched, result.Status);
        Assert.Equal(["Game (USA)"], result.Names);
        Assert.Equal("Inner.sfc", result.InnerName);
    }

    [Fact]
    public void Skips_zips_with_several_files_or_a_disc()
    {
        var identifier = Pack(Snes, ("Game", Random(2048)));
        Assert.Equal(IdentifyStatus.NotOneFileInArchive, identifier.Identify(Zip("two.zip", ("a.sfc", [1]), ("b.sfc", [2])), Snes).Status);
        Assert.Equal(IdentifyStatus.Disc, identifier.Identify(Zip("disc.zip", ("a.iso", [1])), Snes).Status);
    }

    [Theory]
    [InlineData("No-Intro/Sega - 32X (20261225-012559).dat", "Sega - 32X")]
    [InlineData("No-Intro/Nintendo - Nintendo 64 (BigEndian) (20261112-143258).dat", "Nintendo - Nintendo 64 (BigEndian)")]
    [InlineData("Unofficial/Sega - 32X (20261225-012559).dat", null)]
    public void Reads_list_names_from_the_pack(string path, string? expected) => Assert.Equal(expected, DatPack.ListName(path));

    // ---------- Helpers ----------

    private void AssertMatches(string platform, string list, byte[] listed, byte[] stored)
    {
        Assert.Contains(list, PlatformLists.For(platform)!);
        var result = Pack(platform, ("Game & Co (USA)", listed)).Identify(Save("whatever.bin", stored), platform);
        Assert.Equal(IdentifyStatus.Matched, result.Status);
        Assert.Equal(["Game & Co (USA)"], result.Names);
    }
}
