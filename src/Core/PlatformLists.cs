namespace NoIntroRenamer;

/// <summary>Which No-Intro lists to search for each LaunchBox platform.</summary>
public static class PlatformLists
{
    // NES uses the headerless list: old and new header styles then match the same entry.
    private static readonly Dictionary<string, string[]> Lists = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Nintendo Entertainment System"] = ["Nintendo - Nintendo Entertainment System (Headerless)"],
        ["Super Nintendo Entertainment System"] = ["Nintendo - Super Nintendo Entertainment System"],
        ["Nintendo 64"] = ["Nintendo - Nintendo 64 (BigEndian)"],
        ["Nintendo 64DD"] = ["Nintendo - Nintendo 64DD"],
        ["Nintendo Game Boy"] = ["Nintendo - Game Boy"],
        ["Nintendo Game Boy Color"] = ["Nintendo - Game Boy Color"],
        ["Nintendo Game Boy Advance"] = ["Nintendo - Game Boy Advance"],
        ["Nintendo DS"] = ["Nintendo - Nintendo DS (Decrypted)", "Nintendo - Nintendo DS (Encrypted)"],
        ["Nintendo 3DS"] = ["Nintendo - Nintendo 3DS (Decrypted)", "Nintendo - Nintendo 3DS (Encrypted)"],
        ["Nintendo Virtual Boy"] = ["Nintendo - Virtual Boy"],
        ["Nintendo Pokemon Mini"] = ["Nintendo - Pokemon Mini"],
        ["Nintendo Famicom Disk System"] = ["Nintendo - Family Computer Disk System (FDS)"],
        ["Nintendo Satellaview"] = ["Nintendo - Satellaview"],
        ["Sega Genesis"] = ["Sega - Mega Drive - Genesis"],
        ["Sega Master System"] = ["Sega - Master System - Mark III"],
        ["Sega Game Gear"] = ["Sega - Game Gear"],
        ["Sega 32X"] = ["Sega - 32X"],
        ["Sega SG-1000"] = ["Sega - SG-1000 - SC-3000"],
        ["Sega SC-3000"] = ["Sega - SG-1000 - SC-3000"],
        ["Sega Pico"] = ["Sega - PICO"],
        ["Atari 2600"] = ["Atari - Atari 2600"],
        ["Atari 5200"] = ["Atari - Atari 5200"],
        ["Atari 7800"] = ["Atari - Atari 7800 (A78)", "Atari - Atari 7800 (BIN)"],
        ["Atari Lynx"] = ["Atari - Atari Lynx (LNX)", "Atari - Atari Lynx (LYX)", "Atari - Atari Lynx (BLL)"],
        ["NEC TurboGrafx-16"] = ["NEC - PC Engine - TurboGrafx-16"],
        ["PC Engine SuperGrafx"] = ["NEC - PC Engine SuperGrafx"],
        ["SNK Neo Geo Pocket"] = ["SNK - NeoGeo Pocket"],
        ["SNK Neo Geo Pocket Color"] = ["SNK - NeoGeo Pocket Color"],
        ["WonderSwan"] = ["Bandai - WonderSwan"],
        ["WonderSwan Color"] = ["Bandai - WonderSwan Color"],
        ["ColecoVision"] = ["Coleco - ColecoVision"],
        ["Mattel Intellivision"] = ["Mattel - Intellivision"],
        ["Magnavox Odyssey 2"] = ["Magnavox - Odyssey 2"],
        ["GCE Vectrex"] = ["GCE - Vectrex"],
        ["Fairchild Channel F"] = ["Fairchild - Channel F"],
        ["Watara Supervision"] = ["Watara - Supervision"],
    };

    public static IReadOnlyCollection<string> Platforms => Lists.Keys;

    public static IReadOnlyList<string>? For(string platform) => Lists.GetValueOrDefault(platform);
}
