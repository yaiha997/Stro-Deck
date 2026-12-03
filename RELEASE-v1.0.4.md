## Stro-Deck v1.0.4

Native Windows window restoration and taskbar behavior; a redesigned glass deck and 16-metric PC monitor; silent video backgrounds; full-screen screen sharing; configurable multi-finger trackpad; cast-safe icons and eight clock designs.

### Smart display connection refresh

- Discover compatible displays on the Windows Mobile Hotspot network.
- Select and save a display by device identity; reconnect when its IP changes.
- Optional Windows hotspot startup at sign-in, independently configurable.
- Native Windows tethering API, bounded discovery, and no changes to script execution policy.

This is a refreshed v1.0.4 package. Existing v1.0.4 users should download the ZIP again and upgrade manually. A full physical reboot and hotspot-off-to-on test have not yet been performed.

### Reliability and security

- Coordinated update checks with network timeouts and SHA-256 verification.
- Remote shell actions disabled; local shell actions honor Windows PowerShell policy.
- Bounded HTTP requests and safer media file serving.
- Lower idle UI polling and GPU counter overhead.
- Clean ZIP excludes personal configuration and media. Preserve existing settings when upgrading.

### Notes

This package is unsigned. Updates are verified downloads with manual installation. Remote access is for trusted private LANs only; network traffic is not encrypted. NVIDIA FrameView telemetry requires the optional local helper and installed SDK. Actual streaming performance and device support vary.
