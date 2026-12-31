# Netcraze Profiles

English | **[Русский](README.ru.md)**

Lightweight Windows system tray utility (C# / WinForms, ~315 KB, zero external dependencies) for fast switching of connection policies (profiles / ISPs / XKeen) and real-time monitoring on **Netcraze / Keenetic** routers via the built-in **RCI API**.

## Features

### Interface & Windows 11 Style
- **True Windows 11 Smoky Acrylic** — native `SetWindowCompositionAttribute` (`ACCENT_ENABLE_ACRYLICBLURBEHIND`) translucent glass rendered onto 32-bit premultiplied DIB surfaces with crisp **Segoe UI Variable** & **Segoe Fluent Icons**, automatic **Light / Dark theme** and Windows **Accent Color** (`AccentPalette`) sync.
- **Per-Monitor V2 HiDPI** — pixel-sharp typography, icons, borders, and charts at 125% / 150% / 200% display scaling without bilinear blur.
- **Windows 11 Monochrome Tray Icons** — crisp white icons on dark taskbars (and dark on light), with a subtle corner indicator dot for Auto/Timer/Failover states and dimmed appearance when offline or away.
- **Custom Acrylic Tray Menu (right-click)** — full custom Win11-style popup menu and dropdowns replacing legacy WinForms menus, with quick access to **Monitoring...**, policies, providers, pinned devices, automation, router actions, and settings.

### Quick Flyout & Live Monitoring
- **Windows 11 Quick Settings Flyout (left-click)** — sleek smoky Acrylic panel above the taskbar featuring:
  - Live **ping pill** and active device/policy header
  - **Multi-WAN provider status** (online/offline, default gateway star, click-to-copy IP)
  - Interactive **sparkline card** with mini selector chips (**`All`**, each connected WAN provider, **`Ping`**, **`CPU`**) — switch graphs inline without closing the flyout; click the chart or expand button to open the full dashboard
  - Balanced **policy tile grid** (accent-highlighted active tile, custom badges & colors)
  - Clear **Auto-switch** toggle, symmetric **Pause auto (`30 min` / `1 hour`)**, and explicit **Timed switch (`15m` / `30m` / `1h` → target policy)**
  - Flat footer bar: **Router**, **Log**, **Sync**, **Setup**
- **Monitoring Dashboard (`MonitorForm`)** — dedicated Acrylic dashboard window opened from the Flyout chart card or right-click tray menu (**`Monitoring...`**):
  - Time range selector: **`1m` / `5m` / `15m`**
  - Balanced grid of **per-WAN provider cards** (plus **All providers** total) with live **`↓ / ↑` speed**, window peak rate, and **session RX/TX totals** (KB / MB / GB)
  - **Ping & Latency** card with **`min / avg / max`**, **packet loss %**, and red timeout/loss markers
  - **Router CPU & RAM** card polling `GET /rci/show/system` with a dual **0–100%** area chart, used/total memory, router model, and uptime
  - Automatic **2-second live refresh** while the Flyout or Monitoring window is open (restores the normal polling interval when both close)

### Automation, Networking & Security
- **WAN alerts & automatic failover** — polls per-interface KeeneticOS counters (`GET /rci/show/interface/stat?name=<ID>`) with instant `rxspeed`/`txspeed` seeding on poll #1, Windows notifications on WAN up/down transitions, and optional automatic failover policy when the primary WAN drops.
- **Timed policy switch** — temporarily switch to another policy for `15 min`, `30 min`, or `1 hour` with automatic revert and one-click restore.
- **Time & day schedule** — automatic `HH:mm–HH:mm` rules with day-of-week pills (including overnight ranges like `23:00–07:00`).
- **Flexible auto-switch rules** — custom `process → policy` rules alongside the P2P/torrent → `Default` list, with one-click **Pause 30m / 1h** override.
- **Wake-on-LAN (`WoL`)** — wake offline LAN devices right from the tray menu via UDP magic packet + router `/rci/ip/hotspot/wake`.
- **Home Network Mode (for laptops)** — remembers your home default gateway and silently pauses polling (`Away (paused)`) with zero error spam outside your home network.
- **Pinned LAN devices** — pin favorite devices (TV, console, phone) to the top level of the tray menu while keeping others under **Other devices**.
- **Custom icons & colors per policy** — assign any badge letter (1–2 chars) and color swatch to every policy including `Default`.
- **Global hotkeys** — toggle between your primary policy and `Default` (or cycle through all policies) from any app (`Ctrl+Alt+P` by default, configurable in Settings).
- **Export / Import Settings (no secrets)** — back up and restore policies, icons, auto-rules, schedules, pinned devices, hotkeys, and preferences as JSON while excluding tokens and passwords.
- **Event Log & GitHub Update Checker** — built-in live log viewer (never logs tokens/passwords) and daily/manual update check against GitHub Releases.
- **English & Russian UI** — English by default, switchable anytime to **Русский** or **Auto (Windows)** right from the tray menu or Settings.
- **Encrypted local storage** — Access Token (`X-NDMA-TKN`) and password are encrypted with **Windows DPAPI** (`%APPDATA%\NetcrazeProfiles\config.json`).
- **Anti-lockout guard** — pauses background polling after any `401`/`403` auth error until manually refreshed or saved.

## Download or Build

Download from [Releases](https://github.com/freize/NetcrazeProfiles/releases):

- **`NetcrazeProfiles-Setup.exe`** — per-user installer (**no administrator rights required**). Installs to `%LOCALAPPDATA%\Programs\NetcrazeProfiles`, adds a Start Menu shortcut, optional Desktop shortcut and autostart, with English/Russian wizard and clean uninstall.
- **`NetcrazeProfiles.exe`** — portable single-file executable.

Or build locally (uses built-in .NET Framework 4.x `csc.exe`, zero external packages):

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
