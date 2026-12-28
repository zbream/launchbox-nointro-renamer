# LaunchBox No-Intro Renamer

A LaunchBox plugin that renames ROMs to their [No-Intro](https://no-intro.org) names, without importing them again.

Select one or more games, right-click and choose **Rename to No-Intro name...** You see every change first, and nothing happens until you press **Rename**.

## What it does

- Identifies each ROM by its contents, not its name.
- Renames the file, and the ROM inside if it's a `.zip`. The ROM's contents never change.
- Renames files beside it with the same name, such as saves.
- Looks for matching saves in the emulator's own folder (`Saves`, `sav`, `Battery` and similar) and warns you if it finds none.
- Updates LaunchBox so the game still launches. Display titles stay as they are.
- Never overwrites a file. If a step fails, that game's files are put back.

Disc games, `.7z` files, hacks and modified copies can't be renamed.

## Install

Needs LaunchBox 14.1 or later.

1. Close LaunchBox.
2. Extract `NoIntroRenamer.zip` into `LaunchBox\Plugins`.
3. Download the [No-Intro daily pack](https://datomatic.no-intro.org/index.php?page=download&op=daily&s=64). The plugin asks for it the first time. To use a newer one later, choose **Tools > Choose No-Intro pack...**

Every rename is recorded in `renames.jsonl`, in the plugin's folder under `LaunchBox\Local\Plugins\.data`.

## Development

Install [mise](https://mise.jdx.dev) 2026.12.21 or later, then:

    mise install
    mise run test
    mise run package

`package` creates `artifacts/NoIntroRenamer.zip`. Pushing a tag such as `v1.0.0` publishes it as a GitHub release.

| Folder | Contents |
|---|---|
| `src/Core` | Identifying and renaming. Knows nothing about LaunchBox |
| `src/Plugin` | The menu options, the window and LaunchBox updates |
| `src/LaunchBoxSdkStub` | Stand-in for LaunchBox's SDK, so it can be built without LaunchBox. Not shipped |
| `tools/Identify` | Command-line check of a whole folder. Changes nothing |
