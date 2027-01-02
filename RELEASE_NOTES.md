## Что нового

- **Автообновление с GitHub Releases**
  - Загрузка новой версии напрямую из GitHub Releases с проверкой контрольной суммы **SHA-256**, размера и заголовка исполняемого файла.
  - Безопасная замена и перезапуск (с резервной копией `.bak`) для portable-версии и установки в `%LOCALAPPDATA%`; для папок только для чтения автоматически используется установщик `NetcrazeProfiles-Setup.exe`.
  - Ограничение загрузок и редиректов доверенными HTTPS-хостами (`github.com` / `*.githubusercontent.com`).
  - Быстрый пункт **«Установить обновление vX.Y.Z»** в меню трея после фоновой проверки и диалог выбора при ручной проверке.
- **Исправлена центровка иконок в трее и окне**
  - Исправлен сдвиг буквы `X` (и других символов бейджей) влево на 1.5 px из-за метрик GDI+ `DrawString`.
  - Все монохромные иконки трея, статусные иконки и бейджи политик теперь центрируются математически точно по реальному контуру глифа.
- **Целостность и происхождение сборок**
  - К каждому релизу автоматически публикуются **SHA-256** контрольные суммы и бесплатная криптографическая аттестация сборки **GitHub Artifact Attestations (SLSA Build Provenance)**.
  - Подготовлена конфигурация CI для бесплатной Authenticode-подписи через **SignPath Foundation**, добавлены `LICENSE` (MIT) и раздел политики подписи кода и приватности.

---

## What's New

- **In-app GitHub Releases auto-updater**
  - Downloads updates directly from GitHub Releases with **SHA-256** checksum, size, and PE (`MZ`) header verification.
  - Safe self-replacement and restart (keeping a `.bak` rollback copy) for portable and per-user installs; automatically falls back to `NetcrazeProfiles-Setup.exe` when the app directory is read-only.
  - Enforces HTTPS allowlist (`github.com` / `*.githubusercontent.com`) across downloads and redirects.
  - Adds a highlighted **Install update vX.Y.Z** action in the tray menu after background checks and a direct install prompt on manual checks.
- **Centered tray & policy badge icons**
  - Fixed the `X` glyph (and other badge characters) appearing shifted 1.5 px left due to GDI+ `DrawString` advance-box alignment.
  - Tray icons, status icons, and flyout policy emblems now center using exact glyph path bounds.
- **Build provenance & signing readiness**
  - Releases now include **SHA-256** checksums and free cryptographic **GitHub Artifact Attestations (SLSA Build Provenance)**.
  - Pre-wired GitHub Actions workflow for free open-source Authenticode signing via **SignPath Foundation**, plus `LICENSE` (MIT) and Code Signing & Privacy policy documentation.
