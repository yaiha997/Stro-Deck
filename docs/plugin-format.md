# Stro-Deck extension manifest

Save a UTF-8 JSON file (maximum 16 KB), then use **Plugin Store > Import / update JSON**. Review the action and target before confirming. Importing the same ID replaces the stored manifest. Applying an extension replaces the selected tile; removing it from the library does not remove existing tiles.

```json
{
  "id": "example.website",
  "name": "Example",
  "version": "1.0.0",
  "icon": "◇",
  "color": "#83E4D4",
  "action": "url",
  "target": "https://example.com/"
}
```

Allowed actions: `url` (HTTPS only, no credentials), `media` (play, next, prev, stop, mute, volup, voldown), `app` (explorer.exe, taskmgr.exe, notepad.exe, ms-settings:, spotify:). Executables, scripts and arbitrary keystroke injection are not allowed in imported manifests. The desktop editor still provides its existing manually configured actions.