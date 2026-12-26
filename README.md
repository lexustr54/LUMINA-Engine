<div align="center">

<img src="assets/lumina.png" alt="LUMINA logo" width="112">

# LUMINA Engine

**Bring your Windows desktop to life — locally.**

[![Release](https://img.shields.io/badge/version-0.3.2-8BCBFF)](https://github.com/lexustr54/LUMINA-Engine/releases)
[![Platform](https://img.shields.io/badge/Windows-10%20%2F%2011-0078D4)](https://github.com/lexustr54/LUMINA-Engine)
[![Runtime](https://img.shields.io/badge/.NET-10-512BD4)](https://dotnet.microsoft.com/)
[![Build](https://github.com/lexustr54/LUMINA-Engine/actions/workflows/release.yml/badge.svg)](https://github.com/lexustr54/LUMINA-Engine/actions/workflows/release.yml)

[Download / Releases](https://github.com/lexustr54/LUMINA-Engine/releases) · [Türkçe](README.tr.md) · [Report a bug](https://github.com/lexustr54/LUMINA-Engine/issues)

</div>

LUMINA is a C# / WPF desktop wallpaper studio built for people who want animated backgrounds without a subscription, cloud service, AI API, or account. Import your own videos or images, personalize the clock, and keep your desktop icons fully usable.

## What you can do

| | Feature |
|---|---|
| <img src="assets/nav/wallpapers.png" width="44" alt=""> | **Wallpaper library** — import local MP4, WebM, MKV, GIF and supported images; preview and apply to selected displays. |
| <img src="assets/nav/clock.png" width="44" alt=""> | **Live clock** — six presets, independent day/time/date typography, colors, sizes and placement; 12/24-hour formats and seven date formats. |
| <img src="assets/nav/effects.png" width="44" alt=""> | **Mouse parallax** — gentle wallpaper movement with adjustable intensity. No click particles or distracting ambient overlays. |
| <img src="assets/nav/video.png" width="44" alt=""> | **Video controls** — GPU-accelerated MPV playback, fit modes, optional audio and FFmpeg-based resizing / optical-flow FPS preparation. |
| <img src="assets/nav/desktop.png" width="44" alt=""> | **Desktop tools** — reversible clean-desktop mode, multi-display selection, temporary custom cursors and recovery shortcuts. |
| <img src="assets/nav/settings.png" width="44" alt=""> | **Performance and preferences** — automatic pause when the desktop is covered, optional startup, English and Turkish UI, local Workshop import/export. |

## Installation

1. Open [Releases](https://github.com/lexustr54/LUMINA-Engine/releases) and get the v0.3.2 Windows setup or portable ZIP when the build is available.
2. Exit any older LUMINA instance from the tray. Run the setup, or extract the portable ZIP and open `LUMINA.exe`.
3. **MPV is required.** If it is already installed, LUMINA locates it automatically. Otherwise use the optional installer shortcut or `MPV_KUR.bat`, which installs MPV using WinGet (internet is required for this one-time dependency installation).
4. Import a wallpaper, choose your display, and click **Apply wallpaper**. Minimize Studio or press **Win+D** to reveal the desktop.

The distributed build is self-contained for Windows x64; it does not require a separate .NET SDK. FFmpeg and FFprobe are optional for poster extraction, compatibility conversion and optimized high-FPS copies. Get them from [the FFmpeg project](https://ffmpeg.org/download.html), add to PATH, or place their executables in the `tools` subfolder beside LUMINA.exe.

No personal wallpaper, video, cursor or font collection is included. User media and settings remain in `%LOCALAPPDATA%\LuminaEngine`. Uninstalling does not remove that data.

## How it works

- **WPF / C# / .NET 10** — lightweight native desktop studio.
- **MPV with D3D11** — embedded GPU display surfaces; decoded frames are not copied through managed code. Hardware decoding is requested where supported, with a software fallback.
- Explorer desktop integration keeps the wallpaper behind icons. If Windows rejects the safe desktop position, LUMINA removes its own surface rather than placing a fullscreen window over your files.
- The live clock updates independently of video frames and mouse movement.
- Live smoothing blends frames; optional FFmpeg optical-flow preparation generates intermediate frames to a chosen FPS. Actual visible FPS depends on source, decoder, GPU and display refresh rate.
- Everything runs locally after dependencies are installed. Workshop packs are local `.lumina` archives, not an online marketplace.

### Shortcuts

| Shortcut | Action |
|---|---|
| Ctrl + Alt + O | Open Studio |
| Ctrl + Alt + L | Clean desktop / restore |
| Ctrl + Alt + R | Restore desktop and cursor |
| Win + D | Show Windows desktop |

## Build from source

Windows with the .NET 10 SDK, MPV, and optionally Inno Setup 6/7:

```powershell
dotnet run --project Lumina.Tests -c Release
dotnet publish Lumina.App/Lumina.App.csproj -c Release -r win-x64 --self-contained true -o portable
```

Use `BUILD_EXE.bat` to run tests and publish with the runtime notices. Then run `SETUP_DERLE.bat` to build the installer from `Lumina.iss` with Inno Setup. CI builds are provided through [GitHub Actions](https://github.com/lexustr54/LUMINA-Engine/actions).

## v0.3.2 — Clean Motion

The stable feature set selected for this release: live clock fix, independent typography and date formats, illustrated navigation icons, hover animations, and gentle parallax without distracting particle/click effects. See [CHANGELOG.md](CHANGELOG.md).

The core suite passed 34 automated tests in the development environment. Windows desktop placement and installer execution can vary with Explorer/driver versions; report reproducible issues with playback logs (remove any personal paths before posting).

## Credits and usage

Original LUMINA code and visual assets were developed for this project. Third-party components have their own licenses; see [ASSET_CREDITS.md](ASSET_CREDITS.md). LUMINA is provided free for personal use. No additional permissive source-code license has been selected; please contact the owner before redistributing or commercially reusing the project.
