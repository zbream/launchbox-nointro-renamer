# LaunchBox No-Intro Renamer

A LaunchBox plugin that renames ROMs to their [No-Intro](https://no-intro.org) names, without importing them again.

Select one or more games, right-click and choose **Standardize File Names**. You see every change first, and nothing happens until you press **Rename**.

## What it does

- Identifies each ROM by its contents, not its name.
- Renames the file, and the ROM inside if it's a `.zip`. The ROM's contents never change.
- Renames every file beside it with the same name, such as saves and manuals.
- Looks for matching saves in the emulator's own folder (`Saves`, `sav`, `Battery` and similar) and warns you if it finds none.
- Updates LaunchBox so the game still launches. Display titles stay as they are.
- Never overwrites a file. If a step fails, that game's files are put back.

It works for any platform No-Intro covers, which is mostly cartridge systems. Disc games, hacks, modified copies, `.7z` files and games that don't use an emulator can't be renamed.

## Install

Needs LaunchBox 14.1 or later.

1. Close LaunchBox.
2. Extract `NoIntroRenamer.zip` into `LaunchBox\Plugins`.

The No-Intro lists are included, so there is nothing else to download. Updating the plugin updates them.

Every rename is recorded in `renames.jsonl`, in the plugin's folder under `LaunchBox\Local\Plugins\.data`.

## Development

Install [mise](https://mise.jdx.dev) 2026.12.21 or later, then:

    mise install
    mise run test
    mise run package

`package` creates `artifacts/NoIntroRenamer.zip`. To release, set `Version` in `Directory.Build.props`, then push a matching tag such as `v0.0.1`. GitHub Actions publishes it.

| Folder | Contents |
|---|---|
| `src/Core` | Identifying and renaming. Knows nothing about LaunchBox |
| `src/Plugin` | The menu option, the window and LaunchBox updates |
| `src/LaunchBoxSdkStub` | Stand-in for LaunchBox's SDK, so it can be built without LaunchBox. Not shipped |
| `data/no-intro.zip` | The No-Intro lists shipped with the plugin |
| `tools` | Development tools, described below. Not shipped |

### Updating the No-Intro lists

The plugin ships the lists in `data/no-intro.zip` and looks every ROM up in all of them. To refresh them:

1. Get the [No-Intro daily pack](https://datomatic.no-intro.org/index.php?page=download&op=daily&s=64). Choose **DAT**, tick only **No-Intro** and **Standard**, and leave the rest unticked.
2. Run `mise run update-lists "C:\path\to\pack.zip"`.

It takes every list in the pack's `No-Intro` folder except download-store content and raw disk captures, which are most of its size.

### Checking a folder without renaming

`tools/Identify` runs the plugin's matching on every file in a folder and prints the result, current name and standard name. It only reads files. Use it to check that new lists or matching changes still give the right names on real ROMs, which the automated tests don't have.

    mise exec -- dotnet run --project tools/Identify -- data/no-intro.zip "C:\path\to\LaunchBox\Games"
