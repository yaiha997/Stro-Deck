<div align="center">

<img src="app-256.png" width="88" alt="Stro-Deck logo">

# Stro-Deck

**Your Windows PC. One touch away.**

Lightweight, local-first control surface for phones, tablets and smart displays.

[Releases](https://github.com/yaiha997/Stro-Deck/releases) ? [Source](https://github.com/yaiha997/Stro-Deck)

</div>

## What's new in v1.0.4

| Workspace | Capabilities |
| --- | --- |
| Windows editor | Native window controls, taskbar and tray restoration, resize and Snap support |
| Deck | Custom shortcut grids, lightweight glass cards, touch pairing, per-device display profiles |
| PC Monitor | 16 configurable metrics, still background, optional NVIDIA FrameView CPU telemetry |
| Screen Sharing | Full-screen H.264 video targeting 30 FPS; explicit remote-input permission |
| Precision Trackpad | Relative pointer, one-to-four-finger gestures, configurable shortcuts over WebSocket |
| Clock | Eight visible styles, optional seconds, date/day, size and minute-change animations |
| Video | Silent supported media backgrounds and looping cached clips |
| Updates | Manual or daily GitHub checks (can be disabled); SHA-256 verified downloads, manual installation |

## Interface

![Windows desktop editor](docs/images/desktop-v104.png)

The following screenshots use demonstration data, not private device details.

| Shortcut deck | PC Monitor |
| --- | --- |
| ![Deck](docs/images/deck-v104.png) | ![Monitor](docs/images/monitor-v104.png) |
| **Display profiles** | **Precision Trackpad** |
| ![Profiles](docs/images/profiles-v104.png) | ![Trackpad](docs/images/trackpad-v104.png) |
| **Touch pairing** | **Screen Sharing** |
| ![Pairing](docs/images/pairing-v104.png) | ![Screen sharing concept with Windows and touch control](docs/images/screen-v104.png)<br>Illustrative screen-sharing preview |

## Getting started

Download the Windows ZIP from Releases, extract to a writable folder, and run Stro-Deck.exe. Open the deck link on a trusted local network, and pair using the four-digit code shown in Settings. On Windows, closing the editor hides it to the system tray; click its tray icon, or launch the app again, to restore it. Use Exit to stop the service. Startup in the tray is optional.

For updates, check the release SHA-256, close the application, and replace program files in the existing installation. Preserve deck-config.txt, icons, backgrounds and local settings. The app never automatically executes unsigned update packages.

## Requirements

Windows 10/11 with .NET Framework 4.x. Optional online video requires Python, FFmpeg and yt-dlp. H.264 screen streaming requires FFmpeg; NVIDIA NVENC is attempted where supported. Performance depends on hardware, browser and network. Optional CPU package readings use a locally built FrameView helper with an installed NVIDIA SDK (see build-frameview.ps1), or compatible hardware-monitor providers. The release does not redistribute NVIDIA SDK files or install kernel drivers. Unsupported sensors are marked unavailable.

## Security and privacy

Stro-Deck is designed for trusted private LANs. HTTP and WebSocket traffic are not encrypted; do not forward the port or expose it to the internet. Pairing uses an expiring HttpOnly SameSite cookie, rate-limited four-digit codes and same-origin checks. Screen sharing and remote control are explicitly enabled on the PC. Shell-command shortcuts are local-only in this release. Releases exclude personal settings, backgrounds, icons and server keys. Checksums verify integrity, not publisher identity. Unsigned Windows binaries may prompt SmartScreen or antivirus warnings; no zero-detection guarantee is made. Keep Windows protection enabled.

## Build and test

Run build.ps1, test_network_selection.ps1, test_deck_server.ps1, test_features.ps1 and test_ui_controls.ps1 from PowerShell. Run package-release.ps1 to create the release ZIP and SHA256SUMS.txt. Browser tests are in tests/browser_profiles.cjs. The optional video setup and installer scripts are separate from the basic application.
