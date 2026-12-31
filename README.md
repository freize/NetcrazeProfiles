# Netcraze Profiles

Lightweight Windows system tray utility (C# / WinForms, ~75 KB, zero external dependencies) for fast switching of connection policies (profiles / ISPs / XKeen) on **Netcraze / Keenetic** routers via the built-in **RCI API**.

## Features

- **Windows 11 Fluent UI** — authentic WinUI 3 look using native **Segoe UI Variable Text** & **Segoe Fluent Icons**, borderless rounded windows with custom title bar and elevated `FluentCard` panels, custom right-click **Fluent popup menu** & dropdowns (replacing legacy WinForms `ContextMenuStrip`), Windows **Light / Dark theme** and **Accent Color** sync, and pill toggle switches.
- **Windows 11 Quick Flyout (left-click)** — sleek rounded card above the taskbar with live **ping badge**, **multi-WAN provider status** (with click-to-copy IP), **real-time speed (`↓ / ↑`) + live-updating sparkline chart**, custom policy tiles, auto-switch toggle/pause, **timed switch (`15m / 30m / 1h`)**, and quick actions (Router UI, Event Log, Refresh, Settings). Right-click opens the full custom Fluent tray menu.
- **Live speed, ping & WAN alerts/failover** — polls per-interface KeeneticOS counters (`GET /rci/show/interface/stat?name=<ID>`) with instant `rxspeed`/`txspeed` seeding on poll #1 and 2s live refresh while the Flyout is open, async ping latency (`1.1.1.1` by default, configurable), Windows notifications on WAN up/down transitions, and optional automatic failover policy when the primary WAN drops.
- **Timed policy switch** — temporarily switch to another policy for `15 min`, `30 min`, or `1 hour` with automatic revert (and one-click cancel).
- **Time & day schedule** — define automatic `HH:mm–HH:mm` rules with day-of-week pills (including overnight ranges like `23:00–07:00`).
- **Wake-on-LAN (`WoL`)** — wake offline LAN devices right from the tray menu via UDP magic packet + router `/rci/ip/hotspot/wake`.
- **Home Network Mode (for laptops)** — remembers your home default gateway and silently pauses polling (`Away (paused)`) with zero error spam when you leave home.
- **Export / Import Settings (no secrets)** — save/restore policies, icons, auto-rules, schedules, pinned devices, hotkeys, and preferences as JSON while excluding tokens and passwords.
- **Custom icons & colors per policy** — assign any badge letter (1–2 chars) and color swatch to every policy including `Default`.
- **Global hotkeys** — toggle between your primary policy and `Default` (or cycle through all policies) from any app (`Ctrl+Alt+P` by default, configurable in Settings).
- **Flexible auto-switch rules** — define custom `process → policy` rules in addition to the P2P/torrent → `Default` list, with one-click **Pause 30m / 1h** override.
- **Pinned LAN devices** — pin favorite devices (TV, console, phone) to the top level of the tray menu while keeping all others under **Other devices**.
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
