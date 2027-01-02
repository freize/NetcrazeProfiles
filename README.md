<div align="center">

# Netcraze Profiles

**One-click policy switching & real-time multi-WAN monitoring for Netcraze / Keenetic routers — crafted for Windows 11.**

[English](README.md) • **[Русский](README.ru.md)**

![Platform](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D4?style=flat-square&logo=windows)
![Size](https://img.shields.io/badge/size-~339%20KB-10B981?style=flat-square)
![Dependencies](https://img.shields.io/badge/dependencies-zero-6366F1?style=flat-square)
![Runtime](https://img.shields.io/badge/.NET-Framework%204.x-512BD4?style=flat-square)
![Languages](https://img.shields.io/badge/UI-EN%20%7C%20RU-0EA5E9?style=flat-square)
[![Build & Release](https://github.com/freize/NetcrazeProfiles/actions/workflows/release.yml/badge.svg)](https://github.com/freize/NetcrazeProfiles/actions/workflows/release.yml)
[![Release](https://img.shields.io/github/v/release/freize/NetcrazeProfiles?style=flat-square&color=22C55E)](https://github.com/freize/NetcrazeProfiles/releases)

<br>

<img src="docs/screenshots/en-flyout.png" alt="Netcraze Profiles — Windows 11 Quick Settings Flyout" width="380" />

</div>

---

Tired of opening your router web panel every time you launch a torrent client, game, or VPN?

**Netcraze Profiles** lives quietly in your Windows system tray (**~339 KB**, single executable, **zero external libraries**) and connects directly to your **Netcraze / Keenetic** router via its built-in **RCI API**. Switch connection policies (ISPs / XKeen / WireGuard / Default) in one click, automate rules by running apps or schedule, watch live multi-WAN speeds, ping loss, and router CPU/RAM — all wrapped in true **Windows 11 smoky Acrylic** glass with crisp **Per-Monitor V2 HiDPI** rendering.

---

## Visual Tour

### Live Monitoring Dashboard
Click the sparkline inside the flyout — or choose **Monitoring...** from the tray menu — to open the full real-time dashboard with **`1m` / `5m` / `15m`** time ranges, automatic **2-second refresh**, per-WAN cards (**`↓ / ↑`**, peak, session totals), **Ping & packet loss** with red timeout markers, and **Router CPU & RAM** (`GET /rci/show/system`).

<div align="center">
<img src="docs/screenshots/en-monitor.png" alt="Netcraze Profiles — Real-time Monitoring Dashboard" width="760" />
</div>

### Smart Firmware-Aware Settings (Token *or* Login/Password — never both)
Click **Detect** and the utility performs a **single safe read-only `GET /auth`** probe (zero credentials sent, zero lockout attempts used). Depending on your router firmware, Settings shows **only the matching login method**:

| KeeneticOS / Netcraze **5.2+** (`x-ndw4`) — Access Token | KeeneticOS **≤ 5.1** (`x-ndw2`) — Login & Password |
| :---: | :---: |
| <img src="docs/screenshots/en-settings-token.png" alt="Settings — Token mode for firmware 5.2+" width="420" /> | <img src="docs/screenshots/en-settings-password.png" alt="Settings — Login and password mode for firmware 5.1 and older" width="420" /><br><sub>Only Login & Password fields are shown — token stays hidden.</sub> |

---

## Highlights

### True Windows 11 Look & Feel
- **Smoky Acrylic glass** — native `SetWindowCompositionAttribute` (`ACCENT_ENABLE_ACRYLICBLURBEHIND`) on 32-bit premultiplied DIB surfaces with **Segoe UI Variable** & **Segoe Fluent Icons**, automatic **Light / Dark mode**, and Windows **Accent Color** sync.
- **Per-Monitor V2 HiDPI** — razor-sharp text, borders, icons, and charts at 125% / 150% / 200% scaling.
- **Monochrome tray icons** — crisp white icon on dark taskbars (dark on light), subtle corner dot when Auto / Timer / Failover is active, dimmed when offline or away.
- **Custom Acrylic right-click menu** — replaces legacy WinForms menus with modern Win11 styling for policies, providers, pinned devices, monitoring, log, and settings.

### Quick Flyout (Left-Click)
- **Live ping badge** + active device & policy header.
- **Multi-WAN provider list** — online status dot, default gateway star, **click-to-copy IP**.
- **Interactive sparkline card** — switch inline between **`All`**, any connected WAN, **`Ping`**, and **`CPU`** without closing the flyout.
- **Balanced policy tiles** — accent-highlighted active tile with custom badge letters and colors.
- **Clear automation controls** — **Auto-switch** toggle, symmetric **Pause auto (`30 min` / `1 hour`)**, and explicit **Timed switch (`15m` / `30m` / `1h` → target policy)**.
- **Flat footer bar** — **Router**, **Log**, **Sync**, **Setup**.

### Automation & Networking
- **Auto-switch by running apps** — built-in P2P/torrent → `Default` list plus unlimited custom `process → policy` rules.
- **Time & day schedule** — `HH:mm–HH:mm` rules with day-of-week pills (supports overnight ranges like `23:00–07:00`).
- **Timed policy override** — switch temporarily for `15 min`, `30 min`, or `1 hour` with automatic revert and one-click cancel.
- **WAN alerts & failover** — Windows notifications when a WAN goes up/down, plus optional automatic switch to a backup policy when your primary WAN drops.
- **Wake-on-LAN (`WoL`)** — wake sleeping LAN devices from the tray menu (UDP magic packet + `/rci/ip/hotspot/wake`).
- **Home Network Mode** — for laptops: remembers your home gateway and silently pauses polling (`Away`) outside your home network.
- **Pinned LAN devices** — keep favorite devices (TV, console, phone) at the top level of the tray menu; everything else stays tidy under **Other devices**.
- **Global hotkeys** — toggle primary policy ↔ `Default` or cycle through all policies from any app (`Ctrl+Alt+P` by default).
- **Custom badges & colors** — personalize every policy (including `Default`).
- **Export / Import (no secrets)** — back up settings as JSON while strictly excluding tokens and passwords.
- **Built-in Event Log & Update Checker** — live log viewer (never prints secrets) and optional daily check against GitHub Releases.
- **Bilingual UI** — **English**, **Русский**, or **Auto (Windows)** switchable anytime.

---

## Anti-Ban & Security

KeeneticOS / Netcraze routers ban source IPs for **15 minutes** after **5 failed logins in 3 minutes** by default. Netcraze Profiles protects you automatically:

- **Firmware-aware pre-flight** — detects `x-ndw4-interactive` vs `x-ndw2-interactive` with a safe read-only `GET /auth`. Never fires legacy password hashes at `ndw4`-only firmware.
- **Strict 3-failure / 3-minute circuit breaker** — pauses all auth attempts locally with a live countdown **before** hitting the router's ban threshold.
- **Same-credential cooldown (30s)** — blocks accidental double-clicks or retrying unchanged bad credentials (compared via SHA-256 fingerprint only).
- **HTTPS-only tokens** — refuses to send `X-NDMA-TKN` over plain HTTP (except loopback `127.0.0.1` / `localhost`).
- **Single-flight re-auth lock** — prevents parallel WAN stat polls from triggering multiple simultaneous `POST /auth` requests when a session cookie expires.
- **Smart save & pause** — saving Settings without changing credentials keeps auth paused instead of wasting another login attempt.
- **Windows DPAPI encryption** — tokens and passwords are encrypted per Windows user inside `%APPDATA%\NetcrazeProfiles\config.json`.
- **Self-signed LAN certs** — automatically accepted *only* for private/local hosts (`192.168.*`, `10.*`, `127.*`, `*.local`).

---

## Download & Install

Grab the latest build from **[Releases](https://github.com/freize/NetcrazeProfiles/releases)**:

- **`NetcrazeProfiles-Setup.exe`** — per-user installer (**no admin rights required**). Installs to `%LOCALAPPDATA%\Programs\NetcrazeProfiles` with Start Menu shortcut, optional Desktop shortcut and autostart, EN/RU wizard, and clean uninstall.
- **`NetcrazeProfiles.exe`** — portable single-file executable.

### Build from Source
Uses the built-in .NET Framework 4.x compiler (`csc.exe`) — **no NuGet packages or SDK downloads needed**:

```bat
build.bat
```

Build the installer (requires [Inno Setup 6](https://jrsoftware.org/isinfo.php)):

```bat
"C:\Program Files (x86)\Inno Setup 6\ISCC.exe" installer\NetcrazeProfiles.iss
```

---

## Router Setup

### Netcraze / KeeneticOS 5.2+ (Access Token over HTTPS)
> `X-NDMA-TKN` tokens are allowed **only over HTTPS** (or plain HTTP on `127.0.0.1:79`).

1. Enable a local HTTPS management port (e.g. `8443`):
   ```text
   ip http ssl enable
   ip http ssl port 8443
   system configuration save
   ```
2. Open the router web UI → **Management → Users and Access → Access Tokens** → create a permanent token.
3. Launch **Netcraze Profiles**, enter `https://192.168.1.1:8443`, click **Detect**, paste your token, and click **Load from router**.
4. Pick your primary policy and device, then click **Save**.

### KeeneticOS 4.x / 5.0–5.1 (Login & Password)
1. Launch **Netcraze Profiles**, enter your router URL (e.g. `http://192.168.1.1`), and click **Detect**.
2. Settings automatically switches to **Login & Password** (MD5+SHA256 challenge-response).
3. Enter your credentials, click **Load from router**, choose your policy and device, and click **Save**.

---

## Requirements
- Windows 10 or Windows 11 (Acrylic backdrop shines best on Windows 11)
- .NET Framework 4.7.2+ (preinstalled on modern Windows)
- Netcraze or Keenetic router with HTTP/HTTPS RCI access on your LAN

---

## Code Signing Policy & Privacy

- **Build integrity:** Official releases are built transparently on GitHub-hosted Windows runners via [`.github/workflows/release.yml`](.github/workflows/release.yml). Every release publishes **SHA-256** checksums and cryptographic **GitHub Artifact Attestations (SLSA Build Provenance)**. Verify a downloaded file with:
  ```powershell
  Get-FileHash -Algorithm SHA256 .\NetcrazeProfiles.exe
  gh attestation verify .\NetcrazeProfiles.exe --repo freize/NetcrazeProfiles
  ```
- **Authenticode signing:** CI is pre-wired for free open-source Windows code signing via [SignPath Foundation](https://signpath.org/) (`signpath/github-action-submit-signing-request@v3`) once enrolled.
- **Team roles:**
  - Committers / Reviewers / Approvers: [`@freize`](https://github.com/freize)
- **Privacy:** This program does **not** collect telemetry, analytics, or crash reports. Router credentials are encrypted locally with Windows DPAPI and never leave your machine except to communicate with the router URL you configure. The only external request is an optional daily check against the GitHub Releases API (can be disabled in Settings).
- **License:** [MIT License](LICENSE)

<div align="center">
<sub>All screenshots use synthetic demo data — no real router addresses, IPs, or tokens.</sub>
</div>
