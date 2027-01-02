## Что нового в v1.5.0

- **Живой мониторинг 2.0**
  - Интерактивное перекрестие и всплывающие подсказки при наведении мыши на графики во flyout и окне мониторинга.
  - Вертикальные маркеры переключения политик прямо на графиках скорости, пинга и CPU/RAM.
  - Расчёт джиттера (`jitter`), процента потерь пакетов и параллельный пинг шлюза роутера (vs интернет).
  - Кнопка закрепления окна мониторинга поверх остальных (`Always on Top`), уведомление о высоком пинге (не чаще раза в 3 мин) и сохранение выбранного графика/диапазона.
- **Интерфейс 2.0 и нативный Fluent-стиль везде**
  - Встроенная панель **«Устройства и WoL»** прямо во flyout: закреплённые и онлайн-устройства, кликабельный чип политики и кнопка Wake-on-LAN.
  - Плавная анимация появления flyout.
  - Все всплывающие диалоги переведены со стандартного `MessageBox` на стилизованный **`FluentMessageBox`** (с тёмной/светлой темой Windows, акцентным цветом, иконками, прокруткой и DPI-масштабированием).
  - Живое обновление темы оформления (тёмная ↔ светлая Windows) для открытых окон мониторинга, мини-виджета и иконки трея без перезапуска.
  - В настройках добавлены порог тревоги пинга, переключатель мини-виджета, отображение текущей версии и кнопка **«Проверить обновления»**.
  - Исправлены баги масштабирования на 125–150% DPI в кнопках с иконками, числовых полях (`- / +`) и редактируемых выпадающих списках.
- **Новые возможности (без опасных кнопок перезагрузки роутера)**
  - **Мини-виджет поверх всех окон** (`MiniWidgetForm`): компактная перетаскиваемая Acrylic-пилюля с бейджем политики (переключение в 1 клик), пингом, скоростью `↓ / ↑` и фирменным контекстным меню.
  - **Сценарии** (`ScenesForm`): применение политик сразу к нескольким устройствам одним кликом из меню трея.
  - **Гостевой Wi-Fi**: быстрое включение/выключение и таймеры (1 час / 2 часа) прямо из трея (показывается, только если роутер поддерживает гостевой интерфейс).
  - **Диагностический отчёт без секретов**: кнопка **«Копировать отчёт»** в журнале событий — маскирует IP (`198.51.x.x`), очищает URL и вырезает токены/пароли.

---

## What's New in v1.5.0

- **Live Monitoring 2.0**
  - Interactive hover crosshair and tooltips on charts in both the flyout and Monitor dashboard.
  - Vertical policy-switch markers directly on WAN speed, ping, and CPU/RAM charts.
  - Jitter, packet loss %, and parallel router-gateway vs internet ping readouts.
  - Always-on-top **Pin** button on the Monitor window, rate-limited high-ping alerts, and persisted chart/range/pin selection.
- **UI 2.0 & Consistent Fluent Popups**
  - Built-in **Devices & WoL** drill-in panel right inside the flyout with inline policy switching and Wake-on-LAN buttons.
  - Smooth fade-in animation for the flyout.
  - Replaced all stock Windows `MessageBox` dialogs with themed **`FluentMessageBox`** dialogs (dark/light Windows theme, accent color, badges, scrollable text, DPI scaling).
  - Live Windows light/dark theme switching updates the tray icon, mini widget, and Monitor window immediately without restarting.
  - Settings now includes high-ping alert threshold, mini widget toggle, current version label, and a **Check updates** button.
  - Fixed high-DPI (125–150%) clipping/overlap bugs in icon buttons, numeric steppers (`- / +`), and editable combo boxes.
- **Power-User Features (No Router Reboot Button)**
  - **Always-on-top Mini PiP Widget** (`MiniWidgetForm`): draggable Acrylic pill with clickable policy badge, live ping, `↓ / ↑` speed, and themed context menu.
  - **Multi-device Scenes** (`ScenesForm`): apply policy presets across multiple devices in one click from the tray menu.
  - **Guest Wi-Fi Quick Toggle**: turn on/off or set a 1h/2h timer from the tray menu (shown only when the router exposes a guest Wi-Fi interface).
  - **Sanitized Diagnostic Report**: **Copy report** button in the Event Log that masks IPs (`198.51.x.x`), strips URL credentials/paths, and redacts tokens/passwords.
