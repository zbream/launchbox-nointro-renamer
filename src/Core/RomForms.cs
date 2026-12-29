namespace NoIntroRenamer;

/// <summary>
/// The same game can be stored in several ways, each with a different checksum. This undoes the known differences,
/// in memory only, to get the form No-Intro lists.
/// A wrong guess is harmless: the result still has to match a listed size and SHA-1 exactly.
/// </summary>
public static class RomForms
{
    /// <summary>
    /// Emulators need 16 bytes in front of a NES game that say what hardware the cartridge had. They aren't part of
    /// the game, and older and newer files have different ones. https://www.nesdev.org/wiki/INES
    /// </summary>
    private static ReadOnlySpan<byte> NesSignature => "NES\x1a"u8;
    private const int NesHeaderSize = 16;

    /// <summary>
    /// Every N64 game starts with the bytes 80 37 12 40. Some copying devices saved each group of 2 or 4 bytes
    /// in a different order, which shows in how those first four come out.
    /// </summary>
    private static ReadOnlySpan<byte> N64PairsSwapped => [0x37, 0x80, 0x40, 0x12]; // usually .v64
    private static ReadOnlySpan<byte> N64FoursReversed => [0x40, 0x12, 0x37, 0x80]; // usually .n64

    /// <summary>
    /// Old SNES and Genesis copying devices added 512 bytes of their own in front. Games are a whole number of
    /// kilobytes, so 512 left over gives it away.
    /// </summary>
    private const int CopierHeaderSize = 512;
    private const int Kilobyte = 1024;

    /// <summary>
    /// Genesis .smd files are also shuffled: each 16 KB block holds all its odd-position bytes, then all its even ones.
    /// </summary>
    private const int SmdBlockSize = 16 * Kilobyte;

    public static IEnumerable<byte[]> Alternatives(byte[] rom)
    {
        if (StartsWith(rom, NesSignature)) yield return rom[NesHeaderSize..];
        if (StartsWith(rom, N64PairsSwapped)) yield return ReverseGroups(rom, 2);
        if (StartsWith(rom, N64FoursReversed)) yield return ReverseGroups(rom, 4);

        if (rom.Length % Kilobyte != CopierHeaderSize) yield break;
        var withoutHeader = rom[CopierHeaderSize..];
        yield return withoutHeader;
        if (withoutHeader.Length > 0 && withoutHeader.Length % SmdBlockSize == 0) yield return UnshuffleSmd(withoutHeader);
    }

    private static bool StartsWith(byte[] rom, ReadOnlySpan<byte> signature) => rom.AsSpan().StartsWith(signature);

    private static byte[] ReverseGroups(byte[] rom, int groupSize)
    {
        var result = (byte[])rom.Clone();
        for (var i = 0; i + groupSize <= result.Length; i += groupSize) Array.Reverse(result, i, groupSize);
        return result;
    }

    private static byte[] UnshuffleSmd(byte[] shuffled)
    {
        const int half = SmdBlockSize / 2;
        var result = new byte[shuffled.Length];
        for (var block = 0; block < shuffled.Length; block += SmdBlockSize)
        {
            for (var i = 0; i < half; i++)
            {
                result[block + 2 * i + 1] = shuffled[block + i];
                result[block + 2 * i] = shuffled[block + half + i];
            }
        }
        return result;
    }
}
