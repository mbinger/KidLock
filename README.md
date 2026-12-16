# KidLock

**English** | [Русский](README.ru.md)

A small tray app for Windows 11 that locks the keyboard and mouse so little kids can watch cartoons without breaking anything, and shuts the computer down on a timer.

## Features

- Locks the keyboard and mouse while the screen stays on
- Unlocks with a key combination (`Ctrl+Alt+Shift+U` by default)
- Moves the cursor out of the way while locked
- Shuts the computer down in 15, 30, 45, 60 or 90 minutes
- Shows a tray notification 30 seconds before shutdown
- Lives in the system tray, can start with Windows
- English and Russian interface

## How to use

1. Run `KidLock.exe`.
2. If you want a shutdown timer, pick the number of minutes.
3. Click **Lock**. The window closes to the tray.
4. To unlock, press `Ctrl+Alt+Shift+U`. Opening the `Ctrl+Alt+Del` screen also unlocks.

Closing the window keeps the app running in the tray. **Exit** in the tray menu quits the app and cancels the shutdown timer.

> [!WARNING]
> The shutdown is forced (`shutdown /s /f /t 0`): programs are closed and **unsaved work is lost**.

## Configuration

`config.json` is located next to `KidLock.exe`:

```json
{
  "Language": "en",
  "UnlockHotkey": "Ctrl+Alt+Shift+U",
  "TimerPresetsMinutes": [ 15, 30, 45, 60, 90 ]
}
```

| Option | Description |
|---|---|
| `Language` | `en` or `ru`, can also be changed in the app window |
| `UnlockHotkey` | Any of `Ctrl`, `Alt`, `Shift`, `Win` plus one main key |
| `TimerPresetsMinutes` | Timer options shown in the window and in the tray menu |

## Command line

```
KidLock.exe --lock
KidLock.exe --shutdown 45
KidLock.exe --cancel
KidLock.exe --tray
```

If KidLock is already running, the command is sent to the running instance.

## Build

Requirements: Windows 11, [.NET 9 SDK](https://dotnet.microsoft.com/download/dotnet/9.0) or Visual Studio 2022 (17.12+).

```
dotnet build KidLock.sln -c Release
```

The executable will be in `KidLock\bin\Release\net9.0-windows\`.

## Known limitations

- KidLock is designed for toddlers. It is not a parental control system and will not stop someone who knows how to use a computer.
- Input to windows of programs running as administrator is not blocked unless KidLock also runs as administrator.
- The power button is not blocked. You can disable it in the Windows power settings.
- If the computer is asleep when the timer expires, it shuts down right after waking up.
- Windows may hide notifications in Do Not Disturb mode, including during fullscreen video.

## License

KidLock is licensed under the [PolyForm Noncommercial License 1.0.0](LICENSE).

You are free to use, modify and share it for noncommercial purposes, including at home. Commercial use and reselling are not allowed. The summary above is for convenience only, the [LICENSE](LICENSE) text is what applies.
