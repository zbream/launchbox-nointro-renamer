# Notes for agents

Read `README.md` first. This file only holds what the code and README don't say. Keep it that way: add things learned by experiment and decisions with their reasons, not descriptions of the code.

## Safety

- Never test against someone's real LaunchBox library, ROMs, or saves. Use a copy. `.sandbox/` is git-ignored for this, and may already hold a LaunchBox test copy.
- Never commit ROMs, saves, or anything from LaunchBox itself.

## LaunchBox

Observed on LaunchBox 14.1.0.5. The official documentation doesn't cover most of it.

- The real SDK is `LaunchBox\Core\Unbroken.LaunchBox.Plugins.dll`, with documentation in the `.xml` beside it. It isn't on NuGet and we can't redistribute it, which is why the stub exists.
- When adding to the stub, copy signatures exactly from the real SDK. A mistake still compiles and passes the tests, then fails inside LaunchBox.
- Plugins need no manifest. LaunchBox passes `IPluginFileSystemStore` to the constructor without one.
- Plugins load at startup and their DLLs stay locked, so close LaunchBox before installing a new build.
- Changing a game's path through the SDK survives a restart, and its artwork is still found.
- Playlist entries link to games by ID. If an entry is added with only a title, file name, and platform, LaunchBox fills in the ID itself.
- LaunchBox loads its Dialog Theme for the whole app, so plain WPF controls in a plugin's window pick it up without any code. Don't restyle them. The window itself, a `ListBox`'s text color, and the title bar don't, which is what `Theme.cs` and the `Rows` binding are for.
- The theme's keys are in `LaunchBox.dll`, under `Unbroken.LaunchBox.Windows.Desktop.DialogTheming`. They're public but not in the SDK, so look them up by name and have a fallback.
- A window opened outside LaunchBox gets plain Windows controls, so only judge its looks in a test copy.

## Emulator save names

All tested by running the emulator with a zip whose name differs from the file inside:

- Snes9x and VisualBoyAdvance-M 2.1.11 name saves after the zip.
- FCEUX names them after the file inside it.
- Project64 3.0.1 ignores both names, so renaming doesn't affect its saves. It uses a folder named after the game's internal title and the MD5 of its contents, in little-endian (`.n64`) byte order. The same game in any byte order shares one folder.

If LaunchBox extracts the zip first, the emulator only ever sees the inner file's name.

These explain the rules in `SaveFiles.cs` and `RenamePlanner.cs`. The code never checks which emulator it is, and the owner wants it kept that way.

## Decisions

- **The plugin's UI doesn't mention No-Intro.** The owner asked for this. The menu option is "Standardize File Names".
- **The lists ship with the plugin.** Users shouldn't have to download or choose anything. No-Intro's license allows redistribution.
- **No platform table.** An earlier version mapped LaunchBox platforms to lists. Searching every list gave the same names on a real library, and works for more platforms.
- **Only the pack's `No-Intro` folder is used.** The `Unofficial` lists made Super Mario 64 and Mario Kart 64 ambiguous, because they include Wii U versions with identical contents.
- **Every file sharing the ROM's name is renamed, whatever its type.** The owner rejected a list of known save types. `IsSave` only decides whether to show a warning.
- **Zips are rebuilt with .NET, not LaunchBox's bundled 7-Zip.** 7-Zip's rename command reports success even when it matched nothing.
- **Games given a custom name stay under "Not recognized".** The owner chose this over remembering the names, which could go stale, or treating `[Hack]` in a name as a sign that it's finished.
- **Discs aren't supported.** Retail discs are in Redump, not No-Intro. Compressed formats such as `.gcz` would need unpacking to hash, many Wii copies have had data removed so can never match, and `.cue` files list other files by name.

## Checking changes

The tests use made-up ROMs and a fake library, so they can't catch everything:

- **Matching or list changes:** run `src/Identify` on a folder of real ROMs before and after, and compare the names.
- **Window or library changes:** try them in a LaunchBox test copy, then restart it to check the new paths were saved.

Release 0.1.0 passed this in a LaunchBox test copy: 25 N64 games renamed, including `.v64` and true `.n64` files, with paths and playlist entries still correct after a restart.

Don't trust N64 file extensions. Files named `.n64` are often in `.v64` byte order. The true `.n64` files in that test were converted from another byte order, and Project64 accepted them.

## Commits

Use [Conventional Commits](https://www.conventionalcommits.org), such as `feat: add a file picker` or `fix: keep the older save`. The first few commits don't, and that's fine. Don't rewrite them.
