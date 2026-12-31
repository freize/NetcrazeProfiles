# Netcraze Profiles

Lightweight Windows system tray utility (C# / WinForms, ~75 KB, zero external dependencies) for fast switching of connection policies (profiles / ISPs / XKeen) on **Netcraze / Keenetic** routers via the built-in **RCI API**.

## Features

- **Windows 11 Quick Flyout (left-click)** — sleek rounded card above the taskbar with custom policy tiles, active WAN IP copy button, auto-switch toggle/pause, and quick actions (Router UI, Event Log, Refresh, Settings). Right-click opens the full classic menu.
- **Native Windows 11 look & feel** — automatically adapts to your Windows **Light / Dark theme** and **Accent Color**, with DWM dark title bar, rounded corners, custom dropdown/stepper controls, and embedded multi-size app icon.
- **Custom icons & colors per policy** — assign any badge letter (1–2 chars) and color swatch to every policy including `Default`.
- **Global hotkeys** — toggle between your primary policy and `Default` (or cycle through all policies) from any app (`Ctrl+Alt+P` by default, configurable in Settings).
- **Flexible auto-switch rules** — define custom `process → policy` rules in addition to the P2P/torrent → `Default` list, with one-click **Pause 30m / 1h** override.
- **Pinned LAN devices** — pin favorite devices (TV, console, phone) to the top level of the tray menu while keeping all others under **Other devices**.
- **WAN status & quick router actions** — view active WAN interface & IP, copy IP, open the router web UI, or save router configuration (`system configuration save`) on demand.
- **Event Log & GitHub Update Checker** — built-in live log viewer (never logs tokens/passwords) and daily/manual update check against GitHub Releases.
- **English & Russian UI** — English by default, switchable anytime to **Русский** or **Auto (Windows)** right from the tray menu or Settings.
- **Encrypted local storage** — Access Token (`X-NDMA-TKN`) and password are encrypted with **Windows DPAPI** (`%APPDATA%\NetcrazeProfiles\config.json`).
- **Anti-lockout guard** — pauses background polling after any `401`/`403` auth error until manually refreshed or saved.

## Download or Build

Download from [Releases](https://github.com/freize/NetcrazeProfiles/releases):

- **`NetcrazeProfiles-Setup.exe`** — per-user installer (**no administrator rights required**). Installs to `%LOCALAPPDATA%\Programs\NetcrazeProfiles`, adds a Start Menu shortcut, optional Desktop shortcut and autostart, with English/Russian wizard and clean uninstall.
- **`NetcrazeProfiles.exe`** — portable single-file executable.

Or build locally (uses built-in .NET Framework 4.x):

```bat
build.bat
```

To build the installer locally, install [Inno Setup 6](https://jrsoftware.org/isinfo.php) and run:

```bat
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\NetcrazeProfiles.iss
```

## Setup (Netcraze / KeeneticOS 5.2+)

KeeneticOS / Netcraze **only allows `X-NDMA-TKN` tokens over HTTPS** (or plain HTTP on `127.0.0.1:79`).

1. Enable a local HTTPS management port on the router (e.g. `8443` to avoid conflicting with `443`):
   ```text
   ip http ssl enable
   ip http ssl port 8443
   system configuration save
   ```
2. In the router web UI, go to **Management → Users and Access → Access Tokens** and create a permanent token.
3. Launch `NetcrazeProfiles.exe`, enter your router URL (e.g. `https://192.168.1.1:8443`), paste the token into **Token (X-NDMA-TKN)**, and click **Load from router**.
4. Select your primary policy and device, then click **Save**.

> Self-signed router certificates are automatically accepted only for private LAN hosts (`192.168.*`, `10.*`, `127.*`, `*.local`).
