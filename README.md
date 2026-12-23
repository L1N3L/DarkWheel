# DarkWheel

**A lightweight Gothic gesture launcher for Windows.** Hold a key, move your mouse toward a sector, and release to execute a configured action. No external keypad needed.

![DarkWheel radial menu](docs/wheel.png)

## Features

- 3–8 sectors per wheel; up to 20 named profiles, with actions for switching between them.
- Launch apps, shortcuts, folders, documents, web links, Steam or Discord.
- Media playback, accelerating hold-to-adjust volume with percentage display, output mute, and selectable Windows microphone mute with state display.
- Per-sector custom pictures and short animated GIFs with live previews.
- Monochrome Gothic theme, customizable accent, wheel size and dead zone. Optional slow glow, accent sheen, or RGB on built-in icons.
- Native Windows tray icon; no admin rights, accounts, browser extension, telemetry, or network service.
- Mouse movement selects a direction; nothing is executed inside the dead zone. Escape cancels. The wheel does not use game macros.

![DarkWheel editor](docs/editor.png)

## Install

1. Download the Windows x64 ZIP from the [Releases](../../releases) page.
2. Extract its contents to a folder, then run `DarkWheel.exe`.
3. Install the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) if Windows asks for it. No administrator access needed to run DarkWheel itself.
4. Save the settings and hold **Right Alt** (default), move the mouse, then release. Esc cancels; releasing without moving does nothing. For volume sectors, briefly select and release for ±5% (configurable to 1, 2, 5 or 10%); keep holding to adjust continuously with acceleration. Moving away or releasing stops it. Escape stops further changes but does not undo volume already applied.
5. Double-click the tray icon to edit, or right-click it for profiles / Exit.

The activation key is intercepted while the wheel is enabled. Choose F8/F9/F10/F12 if Right Alt is used as AltGr on your keyboard or conflicts with another application. Close the editor before using the wheel. The gesture is relative to the starting cursor position; the displayed wheel is kept on-screen. It is not designed for exclusive fullscreen games.

### Configure actions

Select a profile and click a sector on the interactive wheel. Drag a local shortcut, file, Steam URL shortcut or image onto a sector; choose installed Start menu apps without making desktop shortcuts. Dropped local app shortcuts can supply an automatic icon; custom pictures are preserved. Edit only the relevant fields on the right, with general settings on a separate tab. Drag sectors onto each other to swap their positions. Labels, order, and images are editable. A **Launch** target must be an existing local file or folder (optional executable arguments). **Link** accepts HTTP(S), Steam and Discord links. **Profile** uses an existing profile name. To change profiles without releasing the trigger, swipe to the profile sector, return to the center, then repeat the same swipe within 2.5 seconds. Return to the center once more after the transition before selecting a new action. Smooth transitions can be disabled. The **Mic mute** action toggles a chosen Windows capture endpoint (default: communications microphone). Choose the same input your voice application uses. A disconnected named endpoint fails without muting another device. This is not a Discord-specific mute.

GIFs are limited to 40 frames, 768×768 pixels, 8 MiB; static pictures up to 4096×4096, 8 MiB. Imported images are copied into the local settings folder; other apps and original files are untouched. Only the displayed wheel/editor advances animations. The editor supports Russian and English depending on Windows UI language.

## Build and test

Windows 10/11 x64, .NET 10 SDK:
```powershell
dotnet build src/DarkWheel/DarkWheel.csproj -c Release
dotnet publish src/DarkWheel/DarkWheel.csproj -c Release -r win-x64 --self-contained false -o publish
$p = Start-Process .\publish\DarkWheel.exe -ArgumentList '--self-test' -Wait -PassThru
Get-Content .\self-test-result.txt
$p.ExitCode
```
The test mode checks geometry, dead zone, profile editing, settings persistence, pictures, and approved URI schemes without installing keyboard hooks or executing user actions. Normal execution uses a lightweight global keyboard hook plus a fallback polling check for the configured activation key. Escape cancels while held; other keyboard chords cancel the gesture. It does not record typed keys or send them anywhere.

Settings are stored locally at `%LOCALAPPDATA%\DarkWheel\settings.json`. Autostart is optional in the Settings tab and disabled by default. To uninstall, disable autostart in Settings, exit from the tray, and delete the extracted folder; optionally delete the settings folder.

## Status

First public beta. Test your own playback applications and keyboard layout. System media commands depend on the active Windows media session. Microphone mute is device-wide. Third-party app launching depends on local installation and URI handlers.

[Русское описание](README.ru.md) · [License](LICENSE)

### Build trust
Check the release SHA-256 hashes and inspect the CI build. The beta is unsigned; SmartScreen may show a reputation prompt. Do not disable antivirus, and report a named malware detection before running. DarkWheel does not capture audio or typed text, use a network client, or enable autostart without an explicit choice in Settings. A compact framework-dependent build and an optional self-contained Windows x64 CI artifact are available after successful builds.
