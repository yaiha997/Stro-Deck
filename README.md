<div align="center">

<img src="app-256.png" width="90" alt="Stro-Deck logo">

# Stro-Deck
**Your Windows PC. One touch away.**

A lightweight, local-first control surface for phones, tablets and smart displays.

[Download v1.0.3](https://github.com/yaiha997/Stro-Deck/releases/tag/v1.0.3) | [All releases](https://github.com/yaiha997/Stro-Deck/releases)

</div>

![Stro-Deck v1.0.3 desktop editor](docs/images/stro-deck-desktop-app-redacted.png)

## v1.0.4 development preview

- Custom dark selectors and grid steppers replace native dropdown and spinner chrome.
- PC Monitor: CPU, memory, system-drive usage, network throughput, GPU 3D counters, optional LibreHardwareMonitor/OpenHardwareMonitor temperatures and NVIDIA temperature/VRAM/power. Missing sensors show N/A.
- Plugin Store: curated actions and local JSON extension import, update and removal. Imported actions are limited to HTTPS websites, approved Windows applications and media controls. No external executable code.
- Device Profiles: named browser display links with independent view, columns, rows, clock, background visibility and color theme. Preferences persist per named browser profile; shortcut definitions and PC media sources remain shared.
- Updates: manual or opt-in daily release checks and automatic downloads, verifying ZIP files against the published SHA-256 file. Install manually; no unsigned automatic execution.

These are development features pending Windows and browser validation. Signed auto-install, fully independent video sources and executable external plugin APIs are not included yet. Temperature readings require compatible sensors or NVIDIA driver tools.

## What's new in v1.0.3

| Feature | What it does |
| --- | --- |
| Redesigned Windows workspace | Integrated window controls, sidebar, shortcut grid and dedicated tile inspector |
| Responsive web deck | Lightweight cards, numbered pages, touch navigation and fewer expensive visual effects |
| Touch pairing | Enter the four-digit code using the on-screen keypad; no physical keyboard required |
| Silent video backgrounds | Use supported public YouTube, Twitch or direct video URLs; select 360p, 480p or 720p |
| Fullscreen video mode | Hide the deck and show only video; cached clips loop without audio |
| Local media relay | The Windows PC prepares media; display devices load it over the LAN |
| Security improvements | Private-network firewall scope, bounded requests, safe asset paths and atomic configuration writes |

## See it in action

| Touch dashboard | Touch pairing |
| --- | --- |
| ![Responsive web dashboard](docs/images/stro-deck-multi-page-grid.png) | ![On-screen numeric keypad](docs/images/stro-deck-pairing.png) |

| Video display settings | Background preview |
| --- | --- |
| ![Video settings](docs/images/stro-deck-video-settings.png) | ![Background behind shortcuts](docs/images/stro-deck-video-display.png) |

![Fullscreen media controls (demonstration data)](docs/images/spotify-now-playing.jpg)

Screenshots show the current application with demonstration settings, not a user's private network or media library.

## Get started

1. Download the Windows ZIP from [Releases](https://github.com/yaiha997/Stro-Deck/releases), extract it to a writable folder, and run **Stro-Deck.exe**.
2. Use the desktop editor to customize your shortcuts. Select **Copy link** and open it on a device connected to the same trusted local network.
3. Tap a shortcut to pair the browser. Open **Settings** in the Windows app for the four-digit pairing code; use the on-screen keypad or keyboard.
4. If needed, permit the app through Windows Firewall on a **private** network only.

The basic deck requires Windows and .NET Framework 4.x. The optional online video feature requires Python 3 (with the Windows launcher), yt-dlp and FFmpeg on the PC's PATH.

## Control your PC

- Launch applications, folders and websites; send key combinations and media controls.
- Configure labels, icons, colors and actions; arrange up to four pages.
- View Windows media sessions, including compatible Spotify playback, artwork and track controls. Fullscreen Now Playing uses the current album cover as a softly shaded backdrop.
- Use local images, GIFs or video backgrounds, adjust background position and clock style.
- Start with Windows or minimize to the system tray. Closing the window hides it to the tray; choose Quit to stop the service.
- Display the deck on supported Google Cast devices. Actual support depends on the receiver, firmware and network.

## Silent online video

Install the optional tools once from the extracted folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\setup-video.ps1
```

Open **Video display** in the desktop sidebar, paste a supported public URL, choose quality and either **Video background behind deck** or **Fullscreen video only**, then select **Play video**. Select **Stop video** to return to the normal background.

360p is useful for slower displays, 480p is the default, and 720p is intended for capable devices. The PC caches supported on-demand clips and serves a silent H.264 MP4; supported live streams use HLS. Playback remains subject to the source, codecs, network and browser capabilities. Cached clips repeat continuously while the display and application are active. Supported live streams retry after interruptions. Initial preparation may take time. Protected/private media and arbitrary websites are not guaranteed. Only play content you have permission to use. The feature does not bypass DRM or login restrictions.

## Security and privacy

Stro-Deck is intended for a trusted private LAN, not the public internet. The local server uses HTTP, not encrypted HTTPS. Viewing the deck and selected video is available on the LAN; actions require an four-digit pairing code and session cookie. Do not expose the port through your router. Keep pairing codes, local configurations and server keys private. After five incorrect pairing attempts across the server, restart the server to generate a fresh four-digit code and allow new pairings. Existing sessions retain their normal expiration. To revoke paired sessions, quit the app, delete `%LOCALAPPDATA%\Stro-Deck\server.key` and restart.

## Build and test

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
powershell -ExecutionPolicy Bypass -File .\test_network_selection.ps1
powershell -ExecutionPolicy Bypass -File .\test_deck_server.ps1
powershell -ExecutionPolicy Bypass -File .\package-release.ps1
```

Use Inno Setup 6 with `build-installer.ps1` for an optional installer. For Google Cast/MCP setup see [setup_mcp.ps1](setup_mcp.ps1) and [hub-check.ps1](hub-check.ps1). The HLS player is bundled with its license in [hls.LICENSE.txt](hls.LICENSE.txt).


## Roadmap

Ideas under consideration: per-device profiles, QR pairing, secure session management, adaptive streaming quality, an import/export wizard, and an optional plugin API. These are planned ideas, not shipped features.

The Windows workspace uses adaptive cards and scrollable settings. Browser profile preferences expose direct choices instead of cycling values.

## Screen Sharing (preview)

Select an existing Windows display and explicitly enable sharing in the desktop app. Sharing continues until stopped or the app exits. Paired browsers can view a persistent MJPEG stream targeting 30 FPS at 720p, 1080p or 1440p (actual rate depends on hardware and network). Remote input is separately opt-in. Native single-finger Windows touch, a continuous scroll fallback, drag mode and basic keyboard keys are supported. No virtual display driver, native multi-touch gestures or encrypted remote desktop are included. Use only on a trusted private LAN.

Screen Sharing uses low-latency fragmented H.264 video when FFmpeg and the browser's Media Source Extensions support it; NVIDIA NVENC is attempted first, with software/JPEG fallbacks. Smart Touch scrolls on a quick swipe and starts a live drag after holding for 280 ms. Sharing and input still require explicit desktop consent and browser pairing.

## Precision Trackpad

Enable the Trackpad from the desktop application, then select its card in the browser Profile menu. One paired controller is allowed at a time. The persistent WebSocket channel sends coalesced relative pointer, scroll and zoom commands; no screen video is needed. One-finger tap/move/hold-drag, two-finger scroll/pinch and taps, and configurable three/four-finger swipes and taps are available. Preferences persist per browser profile. Reported RTT is the command-channel round trip, not physical touch-to-display latency. The PC can disable the channel at any time; it is off at startup. Screen sharing with remote control and trackpad control are mutually exclusive. Browser/OS gesture interception and Windows application support may vary. Pinch maps to Ctrl+wheel, not native Windows Precision Touchpad hardware.
