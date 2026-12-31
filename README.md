# Netcraze Profiles

Lightweight Windows system tray utility (C# / WinForms, ~75 KB, zero external dependencies) for fast switching of connection policies (profiles / ISPs / XKeen) on **Netcraze / Keenetic** routers via the built-in **RCI API**.

## Features

- **Native Windows 11 look & feel** — automatically adapts to your Windows **Light / Dark theme** and **Accent Color**, with DWM dark title bar, rounded corners, custom tray menu renderer, and embedded multi-size app icon.
- **English & Russian UI** — English by default, switchable anytime to **Русский** or **Auto (Windows)** right from the tray menu or Settings.
- **One-click toggle** (double-click tray icon) between your primary policy (e.g. XKeen) and the `Default` policy.
- **Multi-policy & multi-device switching** — switch this PC or any LAN device to any router policy/ISP on the fly.
- **Automatic P2P / torrent bypass** — automatically moves this PC to `Default` while watched processes are running (`qbittorrent`, `lgc`, `wgc`, `utorrent`, `bittorrent`, `transmission-qt`, `deluge`, `tixati`, `mediaget`) and restores the primary policy afterward. Manual overrides always take priority.
- **Color-coded tray badges:**
  - 🟢 **X** — primary policy
  - 🔵 **D** — `Default` policy
  - 🟣 **A** — another router policy
  - 🟠 **P** — auto-switched to `Default` (P2P process detected)
  - ⚪ **?** — unconfigured or offline
- **Encrypted local storage** — Access Token (`X-NDMA-TKN`) and password are encrypted with **Windows DPAPI** (`%APPDATA%\NetcrazeProfiles\config.json`).
- **Anti-lockout guard** — pauses background polling after any `401`/`403` auth error until manually refreshed or saved.
- Optional router config persistence (`system configuration save`) and **Start with Windows**.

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
