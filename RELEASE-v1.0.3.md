## Stro-Deck v1.0.3 - Control Surface Update

A redesigned Windows workspace, lighter browser dashboard and silent online video display.

### Highlights
- Integrated Windows-style window controls, sidebar navigation and tile inspector.
- Touch-friendly numbered pages and an eight-digit on-screen pairing keypad.
- Classic album-art backdrop in the fullscreen media player.
- Continuous silent looping for cached videos, plus reconnect attempts for compatible live streams.
- Silent video backgrounds and video-only display mode, with 360p/480p/720p quality options.
- Local PC media preparation and cached MP4 playback; HLS support for compatible live sources.
- LAN security hardening, private-subnet firewall rule, safer asset handling and atomic config writes.

### Installation
Download the ZIP, extract to a writable folder, and run Stro-Deck.exe. For online video, run setup-video.ps1 to install optional Python/yt-dlp/FFmpeg dependencies. For upgrades, keep your existing deck-config.txt, icons and backgrounds.

### Validation and limitations
Windows build and local network/authorization tests are included. Touch pairing and cached silent YouTube playback were exercised in Chrome in tablet and phone-sized viewports. Twitch/live sources and physical smart-display models have not all been validated. HTTP is for trusted private networks only. The binary is not code-signed.
