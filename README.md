# LaunchBox No-Intro Renamer

A LaunchBox plugin that renames ROMs to their [No-Intro](https://no-intro.org) names, without importing them again.

Select one or more games, right-click, and choose **Standardize File Names**. You see every change first, and nothing happens until you press **Rename**.

## What it does

- Identifies each ROM by its contents, not its name.
- Renames the file, and the ROM inside if it's a `.zip`. The ROM's contents never change.
- Renames every file beside it with the same name, such as saves and manuals.
- Looks for matching saves in the emulator's own folder (`Saves`, `sav`, `Battery`, and similar) and warns you if it finds none.
- Updates LaunchBox so the game still launches. Display titles stay as they are.
- Never overwrites a file. If a step fails, that game's files are put back.

It works for any platform No-Intro covers, which is mostly cartridge systems. Disc games, hacks, modified copies, `.7z` files, and games that don't use an emulator can't be renamed.

## Install

Needs LaunchBox 14.1 or later.

1. Close LaunchBox.
2. Extract `NoIntroRenamer.zip` into `LaunchBox\Plugins`.

The No-Intro lists are included, so there is nothing else to download. Updating the plugin updates them.

Every rename is recorded in `renames.jsonl`, in the plugin's folder under `LaunchBox\Local\Plugins\.data`.

## Checking a ROM before you import it

`NoIntroRenamer.Identify.exe`, in `LaunchBox\Plugins\NoIntroRenamer`, shows a ROM's standard name without changing anything. Drag files or folders onto it, or run it from a terminal:

```powershell
.\NoIntroRenamer.Identify.exe "C:\Downloads\some game.zip"
```

It needs the [.NET 10 Runtime](https://dotnet.microsoft.com/download/dotnet/10.0), because LaunchBox keeps its own copy to itself. It also uses the files beside it, so leave it in that folder and make a shortcut to it instead. You can drag files onto the shortcut too.

## Development

Install [mise](https://mise.jdx.dev) 2026.12.21 or later, then:

```powershell
mise install
mise run test
mise run package
```

`package` creates `artifacts/NoIntroRenamer.zip`. To release, push a tag such as `v1.2.3`. GitHub Actions builds that version and publishes it.

| Folder | Contents |
|---|---|
| `src/Core` | Identifying and renaming. Knows nothing about LaunchBox |
| `src/Plugin` | The menu option, the window, and LaunchBox updates |
| `src/Identify` | The program that shows a ROM's standard name |
| `src/LaunchBoxSdkStub` | Stand-in for LaunchBox's SDK, so it can be built without LaunchBox. Not shipped |
| `data/no-intro.zip` | The No-Intro lists shipped with the plugin |
| `tools` | Installing into LaunchBox and updating the No-Intro lists, as described below. Not shipped |

### Installing into LaunchBox

Close LaunchBox, then run one of these. Each replaces the plugin's whole folder.

- `mise run dev-install-local` builds your working copy and installs it.
- `mise run dev-install-latest` installs the latest GitHub release.

Set `LAUNCHBOX_DIR` to your LaunchBox folder first. You can keep it in `mise.local.toml`, which Git ignores:

```toml
[env]
LAUNCHBOX_DIR = 'C:\path\to\LaunchBox'
```

While the repo is private, `dev-install-latest` needs you to sign in once with `mise exec gh -- gh auth login`.

### Updating the No-Intro lists

The plugin ships the lists in `data/no-intro.zip` and looks every ROM up in all of them. To refresh them:

1. Get the [No-Intro daily pack](https://datomatic.no-intro.org/index.php?page=download&op=daily&s=64). Choose **DAT**, tick only **No-Intro** and **Standard**, and leave the rest unticked.
2. Run `mise run dev-update-lists "C:\path\to\pack.zip"`.

It takes every list in the pack's `No-Intro` folder except download-store content and raw disk captures, which are most of its size.

Then check that real ROMs still get the right names, which the automated tests can't do:

```powershell
mise exec -- dotnet run --project src/Identify -- "C:\path\to\LaunchBox\Games"
```
