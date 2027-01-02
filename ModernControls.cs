using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace NetcrazeProfiles
{
    public class ThemePalette
    {
        public bool IsDark { get; set; }
        public Color Accent { get; set; }
        public Color AccentHover { get; set; }
        public Color AccentText { get; set; }
        public Color Back { get; set; }
        public Color Surface { get; set; }
        public Color InputBack { get; set; }
        public Color HoverBack { get; set; }
        public Color Border { get; set; }
        public Color Separator { get; set; }
        public Color Text { get; set; }
        public Color MutedText { get; set; }
    }

    public static class ThemeHelper
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private const int DWMWA_USE_IMMUTABLE_DARK_MODE = 20;
        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
        private const int DWMWCP_ROUND = 2;

        public static bool IsSystemDark()
        {
            return !ReadPersonalizeBool("SystemUsesLightTheme", false);
        }

        public static bool IsAppsDark()
        {
            return !ReadPersonalizeBool("AppsUseLightTheme", false);
        }

        private static bool ReadPersonalizeBool(string valueName, bool fallback)
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (rk != null)
                    {
                        object v = rk.GetValue(valueName);
                        if (v is int) return ((int)v) != 0;
                    }
                }
            }
            catch
            {
            }
            return fallback;
        }

        public static Color GetAccentColor()
        {
            try
            {
                using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\DWM", false))
                {
                    if (rk != null)
                    {
                        object raw = rk.GetValue("AccentColor");
                        if (raw != null)
                        {
                            uint abgr = unchecked((uint)Convert.ToInt32(raw));
                            int r = (int)(abgr & 0xFF);
                            int g = (int)((abgr >> 8) & 0xFF);
                            int b = (int)((abgr >> 16) & 0xFF);
                            return Color.FromArgb(255, r, g, b);
                        }
                    }
                }
            }
            catch
            {
            }
            return Color.FromArgb(255, 0, 120, 212);
        }

        public static Color Blend(Color bg, Color fg, double fgRatio)
        {
            int r = (int)Math.Round(bg.R * (1 - fgRatio) + fg.R * fgRatio);
            int g = (int)Math.Round(bg.G * (1 - fgRatio) + fg.G * fgRatio);
            int b = (int)Math.Round(bg.B * (1 - fgRatio) + fg.B * fgRatio);
            return Color.FromArgb(255, Clamp(r), Clamp(g), Clamp(b));
        }

        private static int Clamp(int v)
        {
            if (v < 0) return 0;
            if (v > 255) return 255;
            return v;
        }

        private static bool _fontsChecked;
        private static string _uiFontName = "Segoe UI";
        private static string _displayFontName = "Segoe UI";
        private static string _iconFontName = "";

        private static void EnsureFonts()
        {
            if (_fontsChecked) return;
            _fontsChecked = true;
            try
            {
                using (System.Drawing.Text.InstalledFontCollection fc = new System.Drawing.Text.InstalledFontCollection())
                {
                    HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (FontFamily ff in fc.Families) names.Add(ff.Name);
                    if (names.Contains("Segoe UI Variable Text")) _uiFontName = "Segoe UI Variable Text";
                    if (names.Contains("Segoe UI Variable Display")) _displayFontName = "Segoe UI Variable Display";
                    else _displayFontName = _uiFontName;
                    if (names.Contains("Segoe Fluent Icons")) _iconFontName = "Segoe Fluent Icons";
                    else if (names.Contains("Segoe MDL2 Assets")) _iconFontName = "Segoe MDL2 Assets";
                }
            }
            catch { }
        }

        public static string UiFontName { get { EnsureFonts(); return _uiFontName; } }
        public static string DisplayFontName { get { EnsureFonts(); return _displayFontName; } }
        public static string IconFontName { get { EnsureFonts(); return _iconFontName; } }
        public static bool HasIconFont { get { EnsureFonts(); return !string.IsNullOrEmpty(_iconFontName); } }

        public static Font MakeFont(float size, FontStyle style)
        {
            return new Font(UiFontName, size, style);
        }

        public static Font MakeDisplayFont(float size, FontStyle style)
        {
            return new Font(DisplayFontName, size, style);
        }

        public static Font MakeIconFont(float size)
        {
            EnsureFonts();
            return new Font(string.IsNullOrEmpty(_iconFontName) ? _uiFontName : _iconFontName, size, FontStyle.Regular);
        }

        public static ThemePalette GetPalette(bool forSystemMenu)
        {
            bool dark = forSystemMenu ? IsSystemDark() : IsAppsDark();
            Color accent = GetAccentColor();
            if (dark)
            {
                double accLum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
                if (accLum < 0.42) accent = Blend(accent, Color.White, 0.28);
            }
            double lum = (0.299 * accent.R + 0.587 * accent.G + 0.114 * accent.B) / 255.0;
            Color accentText = lum > 0.48 ? Color.FromArgb(16, 16, 16) : Color.White;

            if (dark)
            {
                Color back = Color.FromArgb(32, 32, 32);
                Color surface = Color.FromArgb(43, 43, 43);
                return new ThemePalette
                {
                    IsDark = true,
                    Accent = accent,
                    AccentHover = Blend(accent, Color.White, 0.12),
                    AccentText = accentText,
                    Back = back,
                    Surface = surface,
                    InputBack = Color.FromArgb(51, 51, 51),
                    HoverBack = Color.FromArgb(58, 58, 58),
                    Border = Color.FromArgb(62, 62, 62),
                    Separator = Color.FromArgb(58, 58, 58),
                    Text = Color.FromArgb(255, 255, 255),
                    MutedText = Color.FromArgb(182, 182, 182)
                };
            }
            else
            {
                Color back = Color.FromArgb(243, 243, 243);
                Color surface = Color.FromArgb(251, 251, 251);
                return new ThemePalette
                {
                    IsDark = false,
                    Accent = accent,
                    AccentHover = Blend(accent, Color.Black, 0.10),
                    AccentText = accentText,
                    Back = back,
                    Surface = surface,
                    InputBack = Color.White,
                    HoverBack = Color.FromArgb(234, 234, 234),
                    Border = Color.FromArgb(224, 224, 224),
                    Separator = Color.FromArgb(229, 229, 229),
                    Text = Color.FromArgb(26, 26, 26),
                    MutedText = Color.FromArgb(95, 95, 95)
                };
            }
        }

        private const int DWMWA_BORDER_COLOR = 34;
        private const int DWMWA_CAPTION_COLOR = 35;
        private const int DWMWA_TEXT_COLOR = 36;
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;
        private const int DWMSBT_MAINWINDOW = 2; // Mica
        private const int DWMSBT_TRANSIENTWINDOW = 3; // Acrylic

        private static int ColorToColorRef(Color c)
        {
            return c.R | (c.G << 8) | (c.B << 16);
        }

        public static void ApplyWindowChrome(IntPtr handle, bool isDark)
        {
            ApplyWindowChrome(handle, isDark, false);
        }

        public static void ApplyWindowChrome(IntPtr handle, bool isDark, bool isTransient)
        {
            try
            {
                int darkVal = isDark ? 1 : 0;
                DwmSetWindowAttribute(handle, DWMWA_USE_IMMUTABLE_DARK_MODE, ref darkVal, sizeof(int));
            }
            catch { }
            try
            {
                int roundVal = DWMWCP_ROUND;
                DwmSetWindowAttribute(handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref roundVal, sizeof(int));
            }
            catch { }
            try
            {
                Color caption = isDark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
                Color border = isDark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(204, 204, 204);
                Color text = isDark ? Color.FromArgb(243, 243, 243) : Color.FromArgb(26, 26, 26);
                int capRef = ColorToColorRef(caption);
                int borRef = ColorToColorRef(border);
                int txtRef = ColorToColorRef(text);
                DwmSetWindowAttribute(handle, DWMWA_CAPTION_COLOR, ref capRef, sizeof(int));
                DwmSetWindowAttribute(handle, DWMWA_BORDER_COLOR, ref borRef, sizeof(int));
                DwmSetWindowAttribute(handle, DWMWA_TEXT_COLOR, ref txtRef, sizeof(int));
            }
            catch { }
            try
            {
                int backdrop = isTransient ? DWMSBT_TRANSIENTWINDOW : DWMSBT_MAINWINDOW;
                DwmSetWindowAttribute(handle, DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
            }
            catch { }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0)
            {
                path.AddRectangle(rect);
                return path;
            }
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    public class ModernToggleSwitch : Control
    {
        private readonly ThemePalette _p;
        private bool _checked;
        private bool _hovered;
        private bool _pressed;

        public event EventHandler CheckedChanged;

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked == value) return;
                _checked = value;
                Invalidate();
                EventHandler h = CheckedChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        public ModernToggleSwitch(ThemePalette palette)
        {
            _p = palette;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand;
            Height = 22;
            BackColor = palette.Back;
            ForeColor = palette.Text;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && _pressed)
            {
                _pressed = false;
                if (ClientRectangle.Contains(e.Location))
                {
                    Focus();
                    Checked = !Checked;
                }
                else
                {
                    Invalidate();
                }
            }
            base.OnMouseUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                Checked = !Checked;
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            int trackW = 40;
            int trackH = 20;
            int trackY = (Height - trackH) / 2;
            Rectangle track = new Rectangle(1, trackY, trackW, trackH);

            Color fill = _checked
                ? (_pressed ? ThemeHelper.Blend(_p.Accent, Color.Black, 0.14) : (_hovered ? _p.AccentHover : _p.Accent))
                : (_hovered ? ThemeHelper.Blend(_p.Surface, _p.Text, 0.08) : Color.Transparent);
            Color border = _checked ? fill : (_hovered ? _p.Text : _p.MutedText);

            using (GraphicsPath tp = ThemeHelper.CreateRoundedRect(track, trackH / 2))
            {
                if (fill.A > 0)
                {
                    using (Brush fb = new SolidBrush(fill))
                        g.FillPath(fb, tp);
                }
                if (!_checked)
                {
                    using (Pen bp = new Pen(border, 1.2f))
                        g.DrawPath(bp, tp);
                }
            }

            int thumbD = _pressed ? 14 : (_hovered ? 13 : 12);
            int thumbX = _checked ? (track.Right - thumbD - 4) : (track.X + 4);
            int thumbY = track.Y + (track.Height - thumbD) / 2;
            Color thumbColor = _checked ? _p.AccentText : (_hovered ? _p.Text : _p.MutedText);
            using (Brush tb = new SolidBrush(thumbColor))
                g.FillEllipse(tb, thumbX, thumbY, thumbD, thumbD);

            if (!string.IsNullOrEmpty(Text))
            {
                Rectangle tr = new Rectangle(track.Right + 10, 0, Math.Max(0, Width - track.Right - 10), Height);
                TextRenderer.DrawText(
                    g,
                    Text,
                    Font,
                    tr,
                    Enabled ? _p.Text : _p.MutedText,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }
        }
    }

    public class ModernFieldHost : Panel
    {
        private readonly ThemePalette _p;
        private readonly Control _child;
        private bool _focused;
        private bool _hovered;

        public ModernFieldHost(ThemePalette palette, Control child, int left, int top, int width, int height, Padding innerPad)
        {
            _p = palette;
            _child = child;
            Left = left;
            Top = top;
            Width = width;
            Height = height;
            BackColor = palette.Back;
            DoubleBuffered = true;

            child.BackColor = palette.InputBack;
            child.ForeColor = palette.Text;
            child.Left = innerPad.Left;
            child.Top = innerPad.Top;
            child.Width = Math.Max(10, width - innerPad.Left - innerPad.Right);
            if (child is TextBox && ((TextBox)child).Multiline)
            {
                child.Height = Math.Max(16, height - innerPad.Top - innerPad.Bottom);
            }

            Controls.Add(child);

            child.Enter += OnChildEnter;
            child.Leave += OnChildLeave;
            child.MouseEnter += OnAnyMouseEnter;
            child.MouseLeave += OnAnyMouseLeave;
            MouseEnter += OnAnyMouseEnter;
            MouseLeave += OnAnyMouseLeave;
            Click += (s, e) => { if (!_child.Focused) _child.Focus(); };
        }

        private void OnChildEnter(object sender, EventArgs e) { _focused = true; Invalidate(); }
        private void OnChildLeave(object sender, EventArgs e) { _focused = false; Invalidate(); }
        private void OnAnyMouseEnter(object sender, EventArgs e) { _hovered = true; Invalidate(); }
        private void OnAnyMouseLeave(object sender, EventArgs e)
        {
            if (!ClientRectangle.Contains(PointToClient(Cursor.Position)))
            {
                _hovered = false;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            Color borderColor = _focused
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 6))
            using (Brush bg = new SolidBrush(_p.InputBack))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (_focused)
            {
                using (Pen accentLine = new Pen(_p.Accent, 2f))
                {
                    accentLine.StartCap = LineCap.Round;
                    accentLine.EndCap = LineCap.Round;
                    g.DrawLine(accentLine, 7, Height - 2, Width - 8, Height - 2);
                }
            }
        }
    }

    public class ModernButton : Button
    {
        private readonly ThemePalette _p;
        private readonly bool _primary;
        private bool _hovered;
        private bool _pressed;

        public string IconGlyph { get; set; }

        public ModernButton(ThemePalette palette, bool primary)
        {
            _p = palette;
            _primary = primary;
            IconGlyph = "";
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs mevent) { if (mevent.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(mevent); }
        protected override void OnMouseUp(MouseEventArgs mevent) { _pressed = false; Invalidate(); base.OnMouseUp(mevent); }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            Graphics g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Color fill;
            Color border;
            Color textColor;

            if (!Enabled)
            {
                fill = ThemeHelper.Blend(_p.Surface, _p.Back, 0.5);
                border = _p.Separator;
                textColor = _p.MutedText;
            }
            else if (_primary)
            {
                fill = _pressed
                    ? ThemeHelper.Blend(_p.Accent, Color.Black, 0.14)
                    : (_hovered ? _p.AccentHover : _p.Accent);
                border = fill;
                textColor = _p.AccentText;
            }
            else
            {
                Color baseFill = Parent != null && Parent.BackColor == _p.Surface
                    ? (_p.IsDark ? Color.FromArgb(55, 55, 55) : Color.FromArgb(255, 255, 255))
                    : _p.Surface;
                fill = _pressed
                    ? _p.HoverBack
                    : (_hovered ? ThemeHelper.Blend(baseFill, _p.Text, 0.08) : baseFill);
                border = _hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.22) : (_p.IsDark ? Color.FromArgb(68, 68, 68) : _p.Border);
                textColor = _p.Text;
            }

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 6))
            using (Brush bg = new SolidBrush(fill))
            using (Pen pen = new Pen(border, 1f))
            {
                g.FillPath(bg, path);
                if (!_primary || !Enabled) g.DrawPath(pen, path);
            }

            // Signature WinUI 3 subtle top-edge sheen in dark mode
            if (_p.IsDark && !_primary && Enabled)
            {
                using (Pen sheen = new Pen(Color.FromArgb(24, 255, 255, 255), 1f))
                    g.DrawLine(sheen, 7, 1, Width - 8, 1);
            }

            if (Focused && ShowFocusCues && Enabled)
            {
                Rectangle fr = new Rectangle(2, 2, Width - 5, Height - 5);
                using (GraphicsPath fp = ThemeHelper.CreateRoundedRect(fr, 4))
                using (Pen fpen = new Pen(_primary ? _p.AccentText : _p.Accent, 1f))
                {
                    fpen.DashStyle = DashStyle.Dot;
                    g.DrawPath(fpen, fp);
                }
            }

            if (!string.IsNullOrEmpty(IconGlyph) && ThemeHelper.HasIconFont)
            {
                float scale = FluentNative.GetDpiScale(IsHandleCreated ? Handle : IntPtr.Zero);
                using (Font icf = ThemeHelper.MakeIconFont(9.0f))
                {
                    if (string.IsNullOrEmpty(Text))
                    {
                        TextRenderer.DrawText(g, IconGlyph, icf, ClientRectangle, textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    }
                    else
                    {
                        Size iconSz = TextRenderer.MeasureText(g, IconGlyph, icf, new Size(100, Height), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                        Size textSz = TextRenderer.MeasureText(g, Text, Font, new Size(Math.Max(10, Width), Height), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                        int iconW = Math.Max(iconSz.Width + 2, (int)Math.Round(16 * scale));
                        int gap = Math.Max(5, (int)Math.Round(6 * scale));
                        int padX = Math.Max(8, (int)Math.Round(8 * scale));
                        int totalW = iconW + gap + textSz.Width;
                        int maxAvail = Math.Max(10, Width - padX * 2);
                        int startX = totalW <= maxAvail ? (Width - totalW) / 2 : padX;
                        int textW = Math.Max(8, Width - padX - (startX + iconW + gap));
                        TextRenderer.DrawText(g, IconGlyph, icf, new Rectangle(startX, 0, iconW, Height), textColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                        TextRenderer.DrawText(g, Text, Font, new Rectangle(startX + iconW + gap, 0, textW, Height), textColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
                    }
                }
            }
            else
            {
                TextRenderer.DrawText(
                    g,
                    Text,
                    Font,
                    ClientRectangle,
                    textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }
        }
    }

    public class ModernSelect : Control
    {
        private int ChevronWidth
        {
            get { return Math.Max(26, (int)Math.Round(28 * FluentNative.GetDpiScale(IsHandleCreated ? Handle : IntPtr.Zero))); }
        }

        private readonly ThemePalette _p;
        private readonly bool _editable;
        private readonly TextBox _edit;
        private readonly List<object> _items = new List<object>();
        private FluentMenuForm _popup;

        private int _selectedIndex = -1;
        private bool _hovered;
        private bool _chevHovered;
        private bool _dropped;
        private bool _suppressTextChange;

        public int MinDropDownWidth { get; set; }
        public List<object> Items { get { return _items; } }
        public event EventHandler SelectedIndexChanged;

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int prev = _selectedIndex;
                if (value >= 0 && value < _items.Count)
                {
                    _selectedIndex = value;
                    string s = Convert.ToString(_items[value]) ?? "";
                    if (_editable && _edit != null)
                    {
                        _suppressTextChange = true;
                        _edit.Text = s;
                        _suppressTextChange = false;
                    }
                    base.Text = s;
                }
                else
                {
                    _selectedIndex = -1;
                }
                Invalidate();
                if (_selectedIndex != prev)
                {
                    EventHandler h = SelectedIndexChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public object SelectedItem
        {
            get { return (_selectedIndex >= 0 && _selectedIndex < _items.Count) ? _items[_selectedIndex] : null; }
            set
            {
                if (value == null)
                {
                    _selectedIndex = -1;
                    Invalidate();
                    return;
                }
                int idx = _items.IndexOf(value);
                if (idx >= 0) SelectedIndex = idx;
                else
                {
                    _selectedIndex = -1;
                    Text = Convert.ToString(value) ?? "";
                }
            }
        }

        public override string Text
        {
            get { return (_editable && _edit != null) ? _edit.Text : base.Text; }
            set
            {
                string val = value ?? "";
                base.Text = val;
                if (_editable && _edit != null)
                {
                    _suppressTextChange = true;
                    _edit.Text = val;
                    _suppressTextChange = false;
                }
                int match = -1;
                for (int i = 0; i < _items.Count; i++)
                {
                    if (string.Equals(Convert.ToString(_items[i]), val, StringComparison.Ordinal))
                    {
                        match = i;
                        break;
                    }
                }
                _selectedIndex = match;
                Invalidate();
            }
        }

        public ModernSelect(ThemePalette palette, bool editable)
        {
            _p = palette;
            _editable = editable;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            BackColor = palette.Back;
            ForeColor = palette.Text;
            Cursor = editable ? Cursors.Default : Cursors.Hand;

            if (_editable)
            {
                _edit = new TextBox
                {
                    BorderStyle = BorderStyle.None,
                    BackColor = palette.InputBack,
                    ForeColor = palette.Text,
                    Font = Font
                };
                _edit.TextChanged += OnEditTextChanged;
                _edit.Enter += (s, e) => Invalidate();
                _edit.Leave += (s, e) => Invalidate();
                _edit.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Down && e.Alt)
                    {
                        e.Handled = true;
                        e.SuppressKeyPress = true;
                        OpenPopup();
                    }
                };
                _edit.MouseEnter += (s, e) => { _hovered = true; Invalidate(); };
                _edit.MouseLeave += (s, e) => UpdateHover();
                Controls.Add(_edit);
            }
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_edit != null) _edit.Font = Font;
            LayoutEdit();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutEdit();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutEdit();
        }

        private void LayoutEdit()
        {
            if (_edit == null) return;
            int cw = ChevronWidth;
            float s = FluentNative.GetDpiScale(IsHandleCreated ? Handle : IntPtr.Zero);
            int padL = Math.Max(8, (int)Math.Round(9 * s));
            _edit.Left = padL;
            _edit.Width = Math.Max(20, Width - cw - padL - Math.Max(3, (int)Math.Round(4 * s)));
            _edit.Top = Math.Max(2, (Height - _edit.PreferredHeight) / 2);
        }

        private void OnEditTextChanged(object sender, EventArgs e)
        {
            if (_suppressTextChange) return;
            base.Text = _edit.Text;
            int match = -1;
            for (int i = 0; i < _items.Count; i++)
            {
                if (string.Equals(Convert.ToString(_items[i]), _edit.Text, StringComparison.Ordinal))
                {
                    match = i;
                    break;
                }
            }
            _selectedIndex = match;
        }

        private Rectangle ChevronRect
        {
            get { return new Rectangle(Width - ChevronWidth, 1, ChevronWidth - 1, Height - 2); }
        }

        private void UpdateHover()
        {
            Point pt = PointToClient(Cursor.Position);
            bool inside = ClientRectangle.Contains(pt);
            bool chev = inside && ChevronRect.Contains(pt);
            if (_hovered != inside || _chevHovered != chev)
            {
                _hovered = inside;
                _chevHovered = chev;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { UpdateHover(); base.OnMouseEnter(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            UpdateHover();
            if (_editable) Cursor = ChevronRect.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
            base.OnMouseMove(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            UpdateHover();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (!_editable || ChevronRect.Contains(e.Location))
            {
                Focus();
                if (_dropped && _popup != null && !_popup.IsDisposed) _popup.CloseAll();
                else OpenPopup();
            }
            else if (_edit != null)
            {
                _edit.Focus();
            }
        }

        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Down || keyData == Keys.Up || keyData == Keys.Enter || keyData == Keys.Space)
                return !_editable;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!_editable)
            {
                if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || (e.KeyCode == Keys.Down && e.Alt))
                {
                    e.Handled = true;
                    OpenPopup();
                }
                else if (e.KeyCode == Keys.Down && _selectedIndex < _items.Count - 1)
                {
                    SelectedIndex = _selectedIndex + 1;
                    e.Handled = true;
                }
                else if (e.KeyCode == Keys.Up && _selectedIndex > 0)
                {
                    SelectedIndex = _selectedIndex - 1;
                    e.Handled = true;
                }
            }
        }

        private void OpenPopup()
        {
            if (_popup != null && !_popup.IsDisposed)
            {
                _popup.CloseAll();
                _popup = null;
            }

            List<FluentMenuItemData> list = new List<FluentMenuItemData>();
            if (_items.Count == 0)
            {
                list.Add(new FluentMenuItemData { Text = L.EmptyDevices, Enabled = false });
            }
            else
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    int idx = i;
                    string label = Convert.ToString(_items[i]) ?? "";
                    bool sel = (i == _selectedIndex);
                    list.Add(new FluentMenuItemData
                    {
                        Text = label,
                        Checked = sel,
                        Bold = sel,
                        Enabled = true,
                        OnClick = () => SelectedIndex = idx
                    });
                }
            }

            _popup = new FluentMenuForm(_p, list, null, null);
            int targetW = Math.Max(Width, Math.Max(MinDropDownWidth, _popup.Width));
            if (targetW > 520) targetW = 520;
            _popup.Width = targetW;
            _popup.FormClosed += (s, e) =>
            {
                _dropped = false;
                _popup = null;
                if (!IsDisposed) Invalidate();
            };

            Point screenPt = PointToScreen(new Point(0, Height + 3));
            Screen scr = Screen.FromControl(this);
            Rectangle wa = scr.WorkingArea;
            int x = screenPt.X;
            int y = screenPt.Y;
            if (x + _popup.Width > wa.Right - 6) x = wa.Right - _popup.Width - 6;
            if (x < wa.Left + 6) x = wa.Left + 6;
            if (y + _popup.Height > wa.Bottom - 6) y = Math.Max(wa.Top + 6, PointToScreen(Point.Empty).Y - _popup.Height - 3);
            _popup.Location = new Point(x, y);

            _dropped = true;
            Invalidate();
            _popup.Show();
            _popup.Activate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            bool hasFocus = Focused || (_edit != null && _edit.Focused) || _dropped;
            Color borderColor = hasFocus
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush bg = new SolidBrush(_p.InputBack))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            // Subtle hover highlight on chevron area
            if (_chevHovered || _dropped || (!_editable && _hovered))
            {
                Rectangle cr = new Rectangle(Width - ChevronWidth + 1, 2, ChevronWidth - 3, Height - 4);
                using (GraphicsPath cp = ThemeHelper.CreateRoundedRect(cr, 4))
                using (Brush hb = new SolidBrush(_p.HoverBack))
                {
                    g.FillPath(hb, cp);
                }
            }

            if (_editable)
            {
                using (Pen div = new Pen(_p.Separator, 1f))
                {
                    g.DrawLine(div, Width - ChevronWidth, 6, Width - ChevronWidth, Height - 7);
                }
            }

            // Crisp chevron arrow
            float cx = Width - (ChevronWidth * 0.5f);
            float cy = Height * 0.5f;
            Color chevColor = (_chevHovered || _dropped || hasFocus) ? _p.Text : _p.MutedText;
            using (Pen cpen = new Pen(chevColor, 1.5f))
            {
                cpen.StartCap = LineCap.Round;
                cpen.EndCap = LineCap.Round;
                cpen.LineJoin = LineJoin.Round;
                PointF[] pts = _dropped
                    ? new PointF[] { new PointF(cx - 4f, cy + 1.8f), new PointF(cx, cy - 2.2f), new PointF(cx + 4f, cy + 1.8f) }
                    : new PointF[] { new PointF(cx - 4f, cy - 1.5f), new PointF(cx, cy + 2.5f), new PointF(cx + 4f, cy - 1.5f) };
                g.DrawLines(cpen, pts);
            }

            // Read-only selected text
            if (!_editable)
            {
                string display = SelectedItem != null ? (Convert.ToString(SelectedItem) ?? "") : base.Text;
                Rectangle tr = new Rectangle(10, 0, Math.Max(0, Width - ChevronWidth - 12), Height);
                TextRenderer.DrawText(
                    g,
                    display,
                    Font,
                    tr,
                    string.IsNullOrEmpty(display) ? _p.MutedText : _p.Text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Windows 11 bottom accent line on focus / open
            if (hasFocus)
            {
                using (Pen accentLine = new Pen(_p.Accent, 2f))
                {
                    accentLine.StartCap = LineCap.Round;
                    accentLine.EndCap = LineCap.Round;
                    g.DrawLine(accentLine, 6, Height - 2, Width - 7, Height - 2);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _popup != null && !_popup.IsDisposed)
            {
                _popup.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    public class ModernNumberBox : Control
    {
        private int BtnW
        {
            get { return Math.Max(22, (int)Math.Round(24 * FluentNative.GetDpiScale(IsHandleCreated ? Handle : IntPtr.Zero))); }
        }

        private readonly ThemePalette _p;
        private readonly TextBox _edit;
        private int _min = 2;
        private int _max = 60;
        private int _value = 5;
        private bool _hovered;
        private int _hoverPart; // 0 none, 1 minus, 2 plus

        public int Minimum { get { return _min; } set { _min = value; Value = _value; } }
        public int Maximum { get { return _max; } set { _max = value; Value = _value; } }

        public int Value
        {
            get
            {
                int parsed;
                if (int.TryParse(_edit.Text.Trim(), out parsed)) _value = Clamp(parsed);
                return _value;
            }
            set
            {
                _value = Clamp(value);
                _edit.Text = _value.ToString(CultureInfo.InvariantCulture);
                Invalidate();
            }
        }

        public ModernNumberBox(ThemePalette palette)
        {
            _p = palette;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = palette.Back;
            ForeColor = palette.Text;

            _edit = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = palette.InputBack,
                ForeColor = palette.Text,
                TextAlign = HorizontalAlignment.Center,
                Text = _value.ToString(CultureInfo.InvariantCulture)
            };
            _edit.Enter += (s, e) => Invalidate();
            _edit.Leave += (s, e) => { Value = Value; Invalidate(); };
            _edit.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Up) { Value = Value + 1; e.Handled = true; }
                else if (e.KeyCode == Keys.Down) { Value = Value - 1; e.Handled = true; }
            };
            _edit.MouseEnter += (s, e) => { _hovered = true; Invalidate(); };
            _edit.MouseLeave += (s, e) => UpdateHover();
            Controls.Add(_edit);
        }

        private int Clamp(int v)
        {
            if (v < _min) return _min;
            if (v > _max) return _max;
            return v;
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            _edit.Font = Font;
            LayoutEdit();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutEdit();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutEdit();
        }

        private void LayoutEdit()
        {
            int bw = BtnW;
            _edit.Left = bw + 2;
            _edit.Width = Math.Max(18, Width - bw * 2 - 4);
            _edit.Top = Math.Max(2, (Height - _edit.PreferredHeight) / 2);
        }

        private Rectangle MinusRect { get { return new Rectangle(1, 1, BtnW, Height - 2); } }
        private Rectangle PlusRect { get { return new Rectangle(Width - BtnW - 1, 1, BtnW, Height - 2); } }

        private void UpdateHover()
        {
            Point pt = PointToClient(Cursor.Position);
            bool inside = ClientRectangle.Contains(pt);
            int part = 0;
            if (inside)
            {
                if (MinusRect.Contains(pt)) part = 1;
                else if (PlusRect.Contains(pt)) part = 2;
            }
            if (_hovered != inside || _hoverPart != part)
            {
                _hovered = inside;
                _hoverPart = part;
                Cursor = part != 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseEnter(EventArgs e) { UpdateHover(); base.OnMouseEnter(e); }
        protected override void OnMouseMove(MouseEventArgs e) { UpdateHover(); base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { UpdateHover(); base.OnMouseLeave(e); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (MinusRect.Contains(e.Location)) Value = Value - 1;
            else if (PlusRect.Contains(e.Location)) Value = Value + 1;
            else _edit.Focus();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Value = Value + (e.Delta > 0 ? 1 : -1);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            bool hasFocus = _edit.Focused;
            Color borderColor = hasFocus
                ? _p.Accent
                : (_hovered ? ThemeHelper.Blend(_p.Border, _p.Text, 0.25) : _p.Border);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, 5))
            using (Brush bg = new SolidBrush(_p.InputBack))
            using (Pen pen = new Pen(borderColor, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(pen, path);
            }

            if (_hoverPart == 1)
            {
                Rectangle r = new Rectangle(2, 2, BtnW - 2, Height - 4);
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(r, 4))
                using (Brush hb = new SolidBrush(_p.HoverBack)) g.FillPath(hb, hp);
            }
            else if (_hoverPart == 2)
            {
                Rectangle r = new Rectangle(Width - BtnW, 2, BtnW - 2, Height - 4);
                using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(r, 4))
                using (Brush hb = new SolidBrush(_p.HoverBack)) g.FillPath(hb, hp);
            }

            using (Pen div = new Pen(_p.Separator, 1f))
            {
                g.DrawLine(div, BtnW + 1, 6, BtnW + 1, Height - 7);
                g.DrawLine(div, Width - BtnW - 1, 6, Width - BtnW - 1, Height - 7);
            }

            // Crisp minus and plus glyphs
            float s = FluentNative.GetDpiScale(IsHandleCreated ? Handle : IntPtr.Zero);
            float arm = 4f * Math.Max(1f, s * 0.9f);
            float penW = Math.Max(1.4f, 1.4f * s * 0.9f);
            float cy = Height * 0.5f;
            float mcx = MinusRect.X + MinusRect.Width * 0.5f;
            float pcx = PlusRect.X + PlusRect.Width * 0.5f;
            using (Pen mpen = new Pen(_hoverPart == 1 ? _p.Text : _p.MutedText, penW))
            using (Pen ppen = new Pen(_hoverPart == 2 ? _p.Text : _p.MutedText, penW))
            {
                mpen.StartCap = LineCap.Round; mpen.EndCap = LineCap.Round;
                ppen.StartCap = LineCap.Round; ppen.EndCap = LineCap.Round;
                g.DrawLine(mpen, mcx - arm, cy, mcx + arm, cy);
                g.DrawLine(ppen, pcx - arm, cy, pcx + arm, cy);
                g.DrawLine(ppen, pcx, cy - arm, pcx, cy + arm);
            }

            if (hasFocus)
            {
                using (Pen accentLine = new Pen(_p.Accent, 2f))
                {
                    accentLine.StartCap = LineCap.Round;
                    accentLine.EndCap = LineCap.Round;
                    g.DrawLine(accentLine, 6, Height - 2, Width - 7, Height - 2);
                }
            }
        }
    }

}
