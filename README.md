# BPSR Keybind Editor

[日本語](README.ja.md)

A Windows app that edits the key settings of *Blue Protocol: Star Resonance* without the limits of the in-game settings screen.

![Main window](docs/images/main-en.png)

- Assign several actions to one button
- Change actions that the in-game settings lock or do not show
- Assign several buttons to one action, and use any key or button as a modifier
- Save your settings as a profile, and apply it again after a game update or on another account or PC
- See which actions each button triggers, and get warnings about conflicts before you apply changes

The app is available in English and Japanese.

This is an unofficial tool that I made as a personal project. Check the terms of service for your region, and use it at your own risk.

## What it does to your PC

- It changes only the key settings in the save file (`localsave.bytes`) of the account you choose, and only while the game is closed.
- It backs up the original file to `%LOCALAPPDATA%\BpsrKeybindEditor\backups\` before every write.
- It reads the default key settings and action names from the installed game. It does not modify the game files or the running game process.
- It does not connect to the internet.

## Install

1. Download `BpsrKeybindEditor-<version>-win-x64.zip` from [Releases](../../releases). You can verify the file hash with `SHA256SUMS.txt`.
2. Extract it to a folder such as `%LOCALAPPDATA%\Programs\BpsrKeybindEditor\` and start `BpsrKeybindEditor.exe`.

You need 64-bit Windows. You do not need to install .NET. The app is not signed, so Windows may show a SmartScreen warning.

To uninstall, delete the folder and `%LOCALAPPDATA%\BpsrKeybindEditor\` (profiles and backups).

## Use

1. If no account appears, change one key in the in-game settings, save it, close the game, and restart the app.
2. Select an action, then click **Record** and press a button, or choose one from the lists. Changes are saved to your profile automatically.
3. Close the game and click **Apply to Game**. Check the list of changes and warnings, then click **Apply**.
4. The changes take effect the next time you start the game.

After a game update, start the game once and close it, and then open the app. If the update changed your settings, the app offers to reapply your profile.

To go back to earlier settings, click **Restore Backup**. You can change the display language in **Settings**.

## Limits

- Tested only with the Asia client (`StarASIA`). Other clients seem to use the same file layout, but they are untested.
- A binding can have one modifier. Hold-only bindings, rapid fire and using stick directions as buttons are not supported.
- You cannot choose keys that the game does not support, such as Insert, Delete, Home, End, Page Up and Page Down.
- Basic Attack can only be assigned to mouse and controller buttons.

## Command line

`keybind-editor.exe` (in a separate zip file) can show, compare, apply and restore settings. Its messages are in Japanese only.

```
keybind-editor show
keybind-editor diff --out my.json
keybind-editor apply my.json --dry-run
keybind-editor apply my.json
keybind-editor restore
```

## Build

You need the .NET 10 SDK, and `jq` for `publish.sh`. The scripts run on Linux or WSL.

```bash
./check.sh                                   # build, format check and tests
BPSR_GAME_FOLDER=<game folder> ./check.sh    # the same tests with the files of an installed game
./publish.sh                                 # Windows executables in publish/
```

The repository contains no game data, so GitHub Actions does not test reading the game files. [GAME-BEHAVIOR.md](GAME-BEHAVIOR.md) (Japanese) describes how the game handles key settings.

## License

[MIT](LICENSE). *Blue Protocol: Star Resonance* and its names belong to their owners. The licenses of the bundled libraries are in `THIRD-PARTY-NOTICES.txt` in each release.
