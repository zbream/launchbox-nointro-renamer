namespace NoIntroRenamer;

/// <summary>
/// Undoes the different ways a ROM can be stored, in memory only, so its checksum matches the list.
/// </summary>
public static class RomForms
{
    private const int CopierHeader = 512;
    private const int SmdBlock = 16384;

    public static IEnumerable<byte[]> Alternatives(byte[] rom)
    {
        if (rom.AsSpan().StartsWith("NES\x1a"u8)) yield return rom[16..];
        if (rom.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x37, 0x80, 0x40, 0x12])) yield return ReverseGroups(rom, 2); // .v64
        if (rom.AsSpan().StartsWith((ReadOnlySpan<byte>)[0x40, 0x12, 0x37, 0x80])) yield return ReverseGroups(rom, 4); // .n64

        if (rom.Length % 1024 != CopierHeader) yield break;
        var body = rom[CopierHeader..];
        yield return body;
        if (body.Length > 0 && body.Length % SmdBlock == 0) yield return Uninterleave(body);
    }

    private static byte[] ReverseGroups(byte[] rom, int groupSize)
    {
        var result = (byte[])rom.Clone();
        for (var i = 0; i + groupSize <= result.Length; i += groupSize) Array.Reverse(result, i, groupSize);
        return result;
    }

    // Each 16 KB block of an .smd holds its odd-position bytes first, then its even ones.
    private static byte[] Uninterleave(byte[] body)
    {
        const int half = SmdBlock / 2;
        var result = new byte[body.Length];
        for (var block = 0; block < body.Length; block += SmdBlock)
        {
            for (var i = 0; i < half; i++)
            {
                result[block + 2 * i + 1] = body[block + i];
                result[block + 2 * i] = body[block + half + i];
            }
        }
        return result;
    }
}
