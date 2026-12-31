using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public static class FluentGlyphs
    {
        public const string Globe = "\uE774";
        public const string Settings = "\uE713";
        public const string Refresh = "\uE72C";
        public const string History = "\uE81C";
        public const string Power = "\uE7E8";
        public const string Timer = "\uE916";
        public const string Devices = "\uE77B";
        public const string Switch = "\uE8AB";
        public const string Layers = "\uE81E";
        public const string Language = "\uE775";
        public const string Lightning = "\uE945";
        public const string Pause = "\uE769";
        public const string Play = "\uE768";
        public const string Save = "\uE74E";
        public const string Copy = "\uE8C8";
        public const string Pin = "\uE718";
        public const string Unpin = "\uE77A";
        public const string Check = "\uE73E";
        public const string ChevronRight = "\uE76C";
        public const string ChevronDown = "\uE70D";
        public const string Close = "\uE8BB";
        public const string Sync = "\uE895";
        public const string Wifi = "\uE701";
        public const string Calendar = "\uE787";
        public const string Palette = "\uE790";
        public const string Export = "\uEDE1";
        public const string Import = "\uE8B5";
        public const string Startup = "\uE7E7";
        public const string Info = "\uE946";
        public const string Shield = "\uEA18";
        public const string Router = "\uE839";
        public const string Home = "\uE80F";
        public const string Star = "\uE735";
        public const string StarOutline = "\uE734";
        public const string Chart = "\uE9D2";
        public const string Expand = "\uE740";
        public const string Cpu = "\uE950";
        public const string Speed = "\uEC4A";
    }

    public static class FluentNative
    {
        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        [DllImport("user32.dll")]
        private static extern uint GetDpiForWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        public static void TryEnablePerMonitorDpiV2()
        {
            try
            {
                // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
                if (SetProcessDpiAwarenessContext(new IntPtr(-4))) return;
            }
            catch { }
            try
            {
                // Fallback for older Windows 10 builds
                if (SetProcessDpiAwarenessContext(new IntPtr(-3))) return;
            }
            catch { }
            try
            {
                SetProcessDPIAware();
            }
            catch { }
        }

        public static float GetDpiScale(IntPtr hwnd)
        {
            try
            {
                uint dpi = 0;
                if (hwnd != IntPtr.Zero)
                {
                    try { dpi = GetDpiForWindow(hwnd); } catch { }
                }
                if (dpi == 0)
                {
                    try { dpi = GetDpiForSystem(); } catch { }
                }
                if (dpi >= 96) return (float)dpi / 96.0f;
            }
            catch { }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX >= 96f) return g.DpiX / 96.0f;
                }
            }
            catch { }
            return 1.0f;
        }

        public static Color GetWin11AccentFill(bool isDark)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey rk = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent"))
                {
                    if (rk != null)
                    {
                        byte[] raw = rk.GetValue("AccentPalette") as byte[];
                        if (raw != null && raw.Length >= 20)
                        {
                            // Slot 1 (offset 4) = Fluent AccentLight2 (used on dark Win11 Quick Settings toggles)
                            // Slot 3 (offset 12) = Fluent Accent base (used on light Win11 Quick Settings toggles)
                            int off = isDark ? 4 : 12;
                            Color c = Color.FromArgb(255, raw[off], raw[off + 1], raw[off + 2]);
                            double lum = (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) / 255.0;
                            if (isDark && lum < 0.50) c = ThemeHelper.Blend(c, Color.White, 0.35);
                            return c;
                        }
                    }
                }
            }
            catch { }
            return isDark ? Color.FromArgb(255, 96, 205, 255) : Color.FromArgb(255, 0, 103, 192);
        }

        public static void ScaleFormForDpi(Form form)
        {
            if (form == null || form.IsDisposed) return;
            float s = GetDpiScale(form.IsHandleCreated ? form.Handle : IntPtr.Zero);
            if (s <= 1.02f) return;
            bool borderless = form.FormBorderStyle == FormBorderStyle.None;
            form.SuspendLayout();
            try
            {
                // Inside OnHandleCreated, WinForms has not yet stripped the phantom caption/border
                // from ClientSize on borderless forms, so read/write Size directly when borderless.
                Size baseSize = borderless ? form.Size : form.ClientSize;
                Size newSize = new Size((int)Math.Round(baseSize.Width * s), (int)Math.Round(baseSize.Height * s));
                ScaleChildren(form, s);
                if (borderless)
                    form.Size = newSize;
                else
                    form.ClientSize = newSize;
            }
            finally
            {
                form.ResumeLayout(true);
            }
        }

        private static void ScaleChildren(Control parent, float s)
        {
            foreach (Control c in parent.Controls)
            {
                DockStyle dock = c.Dock;
                if (dock == DockStyle.None)
                {
                    c.SetBounds(
                        (int)Math.Round(c.Left * s),
                        (int)Math.Round(c.Top * s),
                        (int)Math.Round(c.Width * s),
                        (int)Math.Round(c.Height * s));
                }
                else if (dock == DockStyle.Top || dock == DockStyle.Bottom)
                {
                    c.Height = (int)Math.Round(c.Height * s);
                }
                else if (dock == DockStyle.Left || dock == DockStyle.Right)
                {
                    c.Width = (int)Math.Round(c.Width * s);
                }
                Padding p = c.Padding;
                if (p.All != 0 || p.Left != 0 || p.Top != 0 || p.Right != 0 || p.Bottom != 0)
                {
                    c.Padding = new Padding(
                        (int)Math.Round(p.Left * s),
                        (int)Math.Round(p.Top * s),
                        (int)Math.Round(p.Right * s),
                        (int)Math.Round(p.Bottom * s));
                }
                if (c.HasChildren)
                {
                    ScaleChildren(c, s);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MARGINS
        {
            public int Left;
            public int Right;
            public int Top;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFOHEADER
        {
            public int biSize;
            public int biWidth;
            public int biHeight;
            public short biPlanes;
            public short biBitCount;
            public int biCompression;
            public int biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public int biClrUsed;
            public int biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct BITMAPINFO
        {
            public BITMAPINFOHEADER bmiHeader;
            public int bmiColors;
        }

        [DllImport("dwmapi.dll")]
        public static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS margins);

        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hWnd, int attr, ref int attrValue, int attrSize);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateCompatibleDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

        [DllImport("gdi32.dll")]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("gdi32.dll")]
        public static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

        [DllImport("gdi32.dll")]
        public static extern bool BitBlt(IntPtr hdcDest, int xDest, int yDest, int w, int h, IntPtr hdcSrc, int xSrc, int ySrc, int rop);

        public const int WM_NCLBUTTONDOWN = 0xA1;
        public const int HTCAPTION = 0x2;
        public const int SRCCOPY = 0x00CC0020;

        [StructLayout(LayoutKind.Sequential)]
        private struct AccentPolicy
        {
            public int AccentState;
            public int AccentFlags;
            public int GradientColor;
            public int AnimationId;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WindowCompositionAttributeData
        {
            public int Attribute;
            public IntPtr Data;
            public int SizeOfData;
        }

        [DllImport("user32.dll")]
        private static extern int SetWindowCompositionAttribute(IntPtr hwnd, ref WindowCompositionAttributeData data);

        public static bool TryEnableAcrylic(IntPtr hwnd, bool isDark)
        {
            if (hwnd == IntPtr.Zero) return false;
            try
            {
                int darkVal = isDark ? 1 : 0;
                DwmSetWindowAttribute(hwnd, 20, ref darkVal, 4); // DWMWA_USE_IMMERSIVE_DARK_MODE

                int round = 2; // DWMWCP_ROUND
                DwmSetWindowAttribute(hwnd, 33, ref round, 4);

                int borderCol = isDark
                    ? (72 | (72 << 8) | (76 << 16))
                    : (204 | (204 << 8) | (204 << 16));
                DwmSetWindowAttribute(hwnd, 34, ref borderCol, 4); // DWMWA_BORDER_COLOR

                // Use SetWindowCompositionAttribute ACCENT_ENABLE_ACRYLICBLURBEHIND (4)
                // Unlike DWMWA_SYSTEMBACKDROP_TYPE=3, this gives genuine deep smoky frosted blur
                // without the milky #545454 unfocused wash over dark apps!
                int abgr = isDark
                    ? ((132 << 24) | (20 << 16) | (18 << 8) | 18)   // smoky dark #84121214
                    : ((178 << 24) | (244 << 16) | (242 << 8) | 242); // frosted light #B2F2F2F4
                AccentPolicy accent = new AccentPolicy
                {
                    AccentState = 4, // ACCENT_ENABLE_ACRYLICBLURBEHIND
                    AccentFlags = 2,
                    GradientColor = abgr,
                    AnimationId = 0
                };
                int sz = Marshal.SizeOf(typeof(AccentPolicy));
                IntPtr ptr = Marshal.AllocHGlobal(sz);
                try
                {
                    Marshal.StructureToPtr(accent, ptr, false);
                    WindowCompositionAttributeData wcad = new WindowCompositionAttributeData
                    {
                        Attribute = 19, // WCA_ACCENT_POLICY
                        Data = ptr,
                        SizeOfData = sz
                    };
                    int res = SetWindowCompositionAttribute(hwnd, ref wcad);
                    if (res != 0) return true;
                }
                finally
                {
                    Marshal.FreeHGlobal(ptr);
                }

                // Fallback for older/restricted builds
                MARGINS m = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
                int hrExt = DwmExtendFrameIntoClientArea(hwnd, ref m);
                int fallbackAcrylic = 3;
                int hrBack = DwmSetWindowAttribute(hwnd, 38, ref fallbackAcrylic, 4);
                return hrExt == 0 && hrBack == 0;
            }
            catch
            {
                return false;
            }
        }

        public static void DragForm(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try
            {
                ReleaseCapture();
                SendMessage(form.Handle, WM_NCLBUTTONDOWN, HTCAPTION, 0);
            }
            catch { }
        }
    }

    public class FluentTitleBar : Panel
    {
        private readonly Form _owner;
        private readonly ThemePalette _p;
        private readonly string _title;
        private readonly string _iconGlyph;
        private bool _closeHovered;
        private bool _closePressed;

        private Rectangle CloseRect
        {
            get { return new Rectangle(Width - 46, 0, 46, Height); }
        }

        public FluentTitleBar(Form owner, ThemePalette palette, string title, string iconGlyph)
        {
            _owner = owner;
            _p = palette;
            _title = title ?? "";
            _iconGlyph = iconGlyph ?? "";

            Height = 38;
            Dock = DockStyle.Top;
            BackColor = palette.Back;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (CloseRect.Contains(e.Location))
            {
                _closePressed = true;
                Invalidate();
            }
            else
            {
                FluentNative.DragForm(_owner);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            bool ch = CloseRect.Contains(e.Location);
            if (ch != _closeHovered)
            {
                _closeHovered = ch;
                Cursor = ch ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _closeHovered = false;
            _closePressed = false;
            Cursor = Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && _closePressed)
            {
                _closePressed = false;
                if (CloseRect.Contains(e.Location))
                {
                    if (_owner.Modal) _owner.DialogResult = DialogResult.Cancel;
                    _owner.Close();
                }
                else
                {
                    Invalidate();
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(_p.Back);

            int textX = 16;
            if (!string.IsNullOrEmpty(_iconGlyph) && ThemeHelper.HasIconFont)
            {
                using (Font icf = ThemeHelper.MakeIconFont(10.5f))
                {
                    TextRenderer.DrawText(
                        g,
                        _iconGlyph,
                        icf,
                        new Rectangle(14, 0, 22, Height),
                        _p.Accent,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
                textX = 38;
            }
            else
            {
                try
                {
                    Icon ico = IconFactory.LoadAppIcon();
                    if (ico != null)
                    {
                        g.DrawIcon(ico, new Rectangle(14, (Height - 16) / 2, 16, 16));
                        textX = 36;
                    }
                }
                catch { }
            }

            using (Font tf = ThemeHelper.MakeFont(9.0f, FontStyle.Regular))
            {
                Rectangle tr = new Rectangle(textX, 0, Math.Max(20, Width - textX - 52), Height);
                TextRenderer.DrawText(g, _title, tf, tr, _p.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // Windows 11 close button
            Rectangle cr = CloseRect;
            if (_closeHovered || _closePressed)
            {
                Color cbg = _closePressed ? Color.FromArgb(180, 39, 26) : Color.FromArgb(196, 43, 28);
                using (Brush b = new SolidBrush(cbg))
                    g.FillRectangle(b, cr);
            }

            Color glyphCol = (_closeHovered || _closePressed) ? Color.White : _p.Text;
            if (ThemeHelper.HasIconFont)
            {
                using (Font cf = ThemeHelper.MakeIconFont(8.5f))
                {
                    TextRenderer.DrawText(g, FluentGlyphs.Close, cf, cr, glyphCol, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                }
            }
            else
            {
                float cx = cr.X + cr.Width * 0.5f;
                float cy = cr.Y + cr.Height * 0.5f;
                using (Pen cp = new Pen(glyphCol, 1.2f))
                {
                    g.DrawLine(cp, cx - 4.5f, cy - 4.5f, cx + 4.5f, cy + 4.5f);
                    g.DrawLine(cp, cx + 4.5f, cy - 4.5f, cx - 4.5f, cy + 4.5f);
                }
            }
        }
    }

    public class FluentCard : Panel
    {
        private readonly ThemePalette _p;
        private readonly List<int> _dividers = new List<int>();
        public int CornerRadius { get; set; }

        public FluentCard(ThemePalette palette)
        {
            _p = palette;
            CornerRadius = 8;
            BackColor = palette.Surface;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void AddDivider(int y)
        {
            _dividers.Add(y);
            Invalidate();
        }

        public void ClearDividers()
        {
            _dividers.Clear();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(Parent != null ? Parent.BackColor : _p.Back);

            Rectangle rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = ThemeHelper.CreateRoundedRect(rect, CornerRadius))
            using (Brush bg = new SolidBrush(BackColor))
            using (Pen border = new Pen(_p.Border, 1f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            if (_dividers.Count > 0)
            {
                using (Pen dp = new Pen(_p.Separator, 1f))
                {
                    for (int i = 0; i < _dividers.Count; i++)
                    {
                        int dy = _dividers[i];
                        g.DrawLine(dp, 14, dy, Width - 14, dy);
                    }
                }
            }
        }
    }

    public class FluentMenuItemData
    {
        public string Text { get; set; }
        public string Glyph { get; set; }
        public Color GlyphColor { get; set; }
        public bool HasGlyphColor { get; set; }
        public Color DotColor { get; set; }
        public bool HasDot { get; set; }
        public string SubText { get; set; }
        public string BadgeText { get; set; }
        public Color BadgeColor { get; set; }
        public bool Enabled { get; set; }
        public bool Checked { get; set; }
        public bool Bold { get; set; }
        public bool IsSeparator { get; set; }
        public bool IsHeader { get; set; }
        public Action OnClick { get; set; }
        public Func<List<FluentMenuItemData>> SubMenuProvider { get; set; }

        public FluentMenuItemData()
        {
            Text = "";
            Glyph = "";
            SubText = "";
            BadgeText = "";
            Enabled = true;
        }

        public static FluentMenuItemData Separator()
        {
            return new FluentMenuItemData { IsSeparator = true };
        }

        public static FluentMenuItemData Header(string text)
        {
            return new FluentMenuItemData { IsHeader = true, Enabled = false, Text = text ?? "" };
        }

        public static FluentMenuItemData ActionItem(string text, string glyph, Action onClick)
        {
            return new FluentMenuItemData { Text = text ?? "", Glyph = glyph ?? "", OnClick = onClick, Enabled = true };
        }

        public static FluentMenuItemData ToggleItem(string text, string glyph, bool isChecked, Action onClick)
        {
            return new FluentMenuItemData { Text = text ?? "", Glyph = glyph ?? "", Checked = isChecked, OnClick = onClick, Enabled = true };
        }

        public static FluentMenuItemData SubMenu(string text, string glyph, Func<List<FluentMenuItemData>> provider)
        {
            return new FluentMenuItemData { Text = text ?? "", Glyph = glyph ?? "", SubMenuProvider = provider, Enabled = true };
        }
    }

    public class FluentMenuForm : Form
    {
        private readonly ThemePalette _p;
        private readonly List<FluentMenuItemData> _items;
        private readonly List<Rectangle> _itemRects = new List<Rectangle>();
        private readonly FluentMenuForm _parentMenu;
        private readonly Action _closeRoot;
        private readonly System.Windows.Forms.Timer _subTimer;

        private FluentMenuForm _childMenu;
        private int _hoverIndex = -1;
        private int _pendingSubIndex = -1;
        private int _openSubIndex = -1;
        private bool _closingTree;
        private bool _suppressDeactivate;

        private bool _acrylicActive;
        private Color _accentFill;
        private float _s = 1.0f;
        private int S(float v) { return (int)Math.Round(v * _s); }
        private Font MakeUiFontPx(float px96, FontStyle style)
        {
            return new Font(ThemeHelper.UiFontName, Math.Max(8f, px96 * _s), style, GraphicsUnit.Pixel);
        }
        private Font MakeIconFontPx(float px96)
        {
            return new Font(string.IsNullOrEmpty(ThemeHelper.IconFontName) ? ThemeHelper.UiFontName : ThemeHelper.IconFontName, Math.Max(8f, px96 * _s), FontStyle.Regular, GraphicsUnit.Pixel);
        }

        private const int BasePadX = 6;
        private const int BasePadY = 6;
        private const int BaseRowH = 32;
        private const int BaseHeaderH = 24;
        private const int BaseSepH = 9;
        private const int BaseMaxMenuH = 540;

        public FluentMenuForm(ThemePalette palette, List<FluentMenuItemData> items, FluentMenuForm parentMenu, Action closeRoot)
        {
            _p = palette;
            _s = FluentNative.GetDpiScale(IntPtr.Zero);
            _accentFill = FluentNative.GetWin11AccentFill(_p.IsDark);
            _items = items ?? new List<FluentMenuItemData>();
            _parentMenu = parentMenu;
            _closeRoot = closeRoot;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            KeyPreview = true;
            BackColor = palette.Surface;
            ForeColor = palette.Text;
            Font = ThemeHelper.MakeFont(9.25f, FontStyle.Regular);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.Opaque, true);

            _subTimer = new System.Windows.Forms.Timer { Interval = 160 };
            _subTimer.Tick += OnSubTimerTick;

            ComputeLayout();

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape) CloseAll();
                else if (e.KeyCode == Keys.Left && _parentMenu != null) Close();
            };
            Deactivate += OnMenuDeactivate;
        }

        private void OnMenuDeactivate(object sender, EventArgs e)
        {
            if (_closingTree || _suppressDeactivate) return;
            // Delay slightly so clicking a child submenu does not tear down the whole tree
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 60 };
            t.Tick += (s, ev) =>
            {
                t.Stop();
                t.Dispose();
                if (IsDisposed || _closingTree) return;
                Form active = Form.ActiveForm;
                if (IsPartOfTree(active)) return;
                CloseAll();
            };
            t.Start();
        }

        private bool IsPartOfTree(Form f)
        {
            if (f == null) return false;
            FluentMenuForm root = this;
            while (root._parentMenu != null) root = root._parentMenu;
            FluentMenuForm cur = root;
            while (cur != null)
            {
                if (cur == f) return true;
                cur = cur._childMenu;
            }
            return false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            float winScale = FluentNative.GetDpiScale(Handle);
            if (Math.Abs(winScale - _s) > 0.02f)
            {
                _s = winScale;
                ComputeLayout();
            }
            _acrylicActive = FluentNative.TryEnableAcrylic(Handle, _p.IsDark);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW
                return cp;
            }
        }

        private void ComputeLayout()
        {
            int padX = S(BasePadX);
            int padY = S(BasePadY);
            int rowH = S(BaseRowH);
            int headerH = S(BaseHeaderH);
            int sepH = S(BaseSepH);
            int maxMenuH = S(BaseMaxMenuH);

            int maxW = S(_parentMenu == null ? 268 : 220);
            bool anySub = false;
            bool anyIcon = false;
            bool anyCheck = false;
            using (Font fReg = ThemeHelper.MakeFont(9.2f, FontStyle.Regular))
            using (Font fBold = ThemeHelper.MakeFont(9.2f, FontStyle.Bold))
            using (Font fSub = ThemeHelper.MakeFont(8.2f, FontStyle.Regular))
            {
                foreach (FluentMenuItemData it in _items)
                {
                    if (it.IsSeparator) continue;
                    if (it.SubMenuProvider != null) anySub = true;
                    if (!string.IsNullOrEmpty(it.Glyph) || it.HasDot) anyIcon = true;
                    if (it.Checked) anyCheck = true;

                    Font f = it.Bold ? fBold : fReg;
                    int w = TextRenderer.MeasureText(it.Text ?? "", f).Width;
                    if (!string.IsNullOrEmpty(it.SubText))
                        w += S(14) + TextRenderer.MeasureText(it.SubText, fSub).Width;
                    if (!string.IsNullOrEmpty(it.BadgeText))
                        w += S(18) + TextRenderer.MeasureText(it.BadgeText, fSub).Width;
                    if (w > maxW) maxW = w;
                }
            }

            int extraLeft = S((anyIcon || anyCheck) ? 32 : 12);
            int extraRight = S(anySub ? 28 : 16);
            int totalW = Math.Min(S(460), Math.Max(S(210), maxW + extraLeft + extraRight + padX * 2));

            _itemRects.Clear();
            int y = padY;
            foreach (FluentMenuItemData it in _items)
            {
                int h = it.IsSeparator ? sepH : (it.IsHeader ? headerH : rowH);
                _itemRects.Add(new Rectangle(padX, y, totalW - padX * 2, h));
                y += h;
            }
            int totalH = y + padY;
            if (totalH > maxMenuH) totalH = maxMenuH;
            AutoScroll = (y + padY) > maxMenuH;
            ClientSize = new Size(totalW, totalH);
        }

        public void ShowAtCursor()
        {
            Point cursor = Cursor.Position;
            Screen scr = Screen.FromPoint(cursor);
            Rectangle wa = scr.WorkingArea;
            int x = cursor.X - Width + 12;
            int y = cursor.Y - Height - 6;
            if (x < wa.Left + 8) x = Math.Min(wa.Right - Width - 8, cursor.X);
            if (x + Width > wa.Right - 8) x = wa.Right - Width - 8;
            if (y < wa.Top + 8) y = Math.Min(wa.Bottom - Height - 8, cursor.Y + 6);
            if (y + Height > wa.Bottom - 8) y = wa.Bottom - Height - 8;
            Location = new Point(x, y);
            Show();
            try { FluentNative.SetForegroundWindow(Handle); } catch { }
            Activate();
        }

        public void ShowAsSubmenuOf(Rectangle anchorScreenRect)
        {
            Screen scr = Screen.FromRectangle(anchorScreenRect);
            Rectangle wa = scr.WorkingArea;
            int x = anchorScreenRect.Right + 2;
            if (x + Width > wa.Right - 6) x = anchorScreenRect.Left - Width - 2;
            if (x < wa.Left + 6) x = wa.Left + 6;
            int y = anchorScreenRect.Top - S(BasePadY);
            if (y + Height > wa.Bottom - 6) y = wa.Bottom - Height - 6;
            if (y < wa.Top + 6) y = wa.Top + 6;
            Location = new Point(x, y);
            Show();
            try { FluentNative.SetForegroundWindow(Handle); } catch { }
            Activate();
        }

        private int HitTest(Point clientPt)
        {
            int sy = -AutoScrollPosition.Y;
            for (int i = 0; i < _itemRects.Count; i++)
            {
                Rectangle r = _itemRects[i];
                r.Offset(0, -sy);
                if (r.Contains(clientPt))
                {
                    FluentMenuItemData it = _items[i];
                    if (it.IsSeparator || it.IsHeader || !it.Enabled) return -1;
                    return i;
                }
            }
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTest(e.Location);
            if (idx != _hoverIndex)
            {
                _hoverIndex = idx;
                Invalidate();

                if (idx >= 0 && _items[idx].SubMenuProvider != null)
                {
                    if (_openSubIndex != idx)
                    {
                        _pendingSubIndex = idx;
                        _subTimer.Stop();
                        _subTimer.Start();
                    }
                }
                else
                {
                    _pendingSubIndex = -1;
                    _subTimer.Stop();
                    if (idx >= 0 && _childMenu != null)
                    {
                        CloseChild();
                    }
                }
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_childMenu == null)
            {
                _hoverIndex = -1;
                Invalidate();
            }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button != MouseButtons.Left) return;
            int idx = HitTest(e.Location);
            if (idx < 0) return;

            FluentMenuItemData it = _items[idx];
            if (it.SubMenuProvider != null)
            {
                OpenSubmenu(idx);
                return;
            }

            Action act = it.OnClick;
            CloseAll();
            if (act != null)
            {
                try { act(); } catch { }
            }
        }

        private void OnSubTimerTick(object sender, EventArgs e)
        {
            _subTimer.Stop();
            if (_pendingSubIndex >= 0 && _pendingSubIndex == _hoverIndex)
            {
                OpenSubmenu(_pendingSubIndex);
            }
        }

        private void OpenSubmenu(int idx)
        {
            if (idx < 0 || idx >= _items.Count) return;
            if (_openSubIndex == idx && _childMenu != null && !_childMenu.IsDisposed) return;

            CloseChild();
            FluentMenuItemData it = _items[idx];
            if (it.SubMenuProvider == null) return;
            List<FluentMenuItemData> subItems = it.SubMenuProvider();
            if (subItems == null || subItems.Count == 0) return;

            _suppressDeactivate = true;
            _childMenu = new FluentMenuForm(_p, subItems, this, _closeRoot ?? (() => CloseAll()));
            _openSubIndex = idx;
            Rectangle rowRect = _itemRects[idx];
            rowRect.Offset(0, AutoScrollPosition.Y);
            Rectangle screenRect = RectangleToScreen(rowRect);
            _childMenu.FormClosed += (s, ev) =>
            {
                _childMenu = null;
                _openSubIndex = -1;
                if (!IsDisposed) Invalidate();
            };
            _childMenu.ShowAsSubmenuOf(screenRect);
            _suppressDeactivate = false;
            Invalidate();
        }

        private void CloseChild()
        {
            if (_childMenu != null && !_childMenu.IsDisposed)
            {
                _childMenu._closingTree = true;
                _childMenu.CloseChild();
                try { _childMenu.Close(); } catch { }
                try { _childMenu.Dispose(); } catch { }
            }
            _childMenu = null;
            _openSubIndex = -1;
        }

        public void CloseAll()
        {
            FluentMenuForm root = this;
            while (root._parentMenu != null) root = root._parentMenu;
            root._closingTree = true;
            root.CloseChild();
            try { root.Close(); } catch { }
            if (_closeRoot != null && root == this)
            {
                try { _closeRoot(); } catch { }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Rendered completely inside OnPaint via 32-bit premultiplied DIB BitBlt
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;

            IntPtr hdcScreen = e.Graphics.GetHdc();
            IntPtr hdcMem = IntPtr.Zero;
            IntPtr hDib = IntPtr.Zero;
            IntPtr hOld = IntPtr.Zero;
            try
            {
                FluentNative.BITMAPINFO bmi = new FluentNative.BITMAPINFO();
                bmi.bmiHeader.biSize = Marshal.SizeOf(typeof(FluentNative.BITMAPINFOHEADER));
                bmi.bmiHeader.biWidth = w;
                bmi.bmiHeader.biHeight = -h; // top-down
                bmi.bmiHeader.biPlanes = 1;
                bmi.bmiHeader.biBitCount = 32;
                bmi.bmiHeader.biCompression = 0; // BI_RGB

                IntPtr bits;
                hDib = FluentNative.CreateDIBSection(hdcScreen, ref bmi, 0, out bits, IntPtr.Zero, 0);
                if (hDib != IntPtr.Zero && bits != IntPtr.Zero)
                {
                    using (Bitmap bmp = new Bitmap(w, h, w * 4, System.Drawing.Imaging.PixelFormat.Format32bppPArgb, bits))
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        DrawMenuSurface(g, w, h, _acrylicActive);
                    }
                    hdcMem = FluentNative.CreateCompatibleDC(hdcScreen);
                    hOld = FluentNative.SelectObject(hdcMem, hDib);
                    FluentNative.BitBlt(hdcScreen, 0, 0, w, h, hdcMem, 0, 0, FluentNative.SRCCOPY);
                }
            }
            finally
            {
                if (hOld != IntPtr.Zero && hdcMem != IntPtr.Zero) FluentNative.SelectObject(hdcMem, hOld);
                if (hDib != IntPtr.Zero) FluentNative.DeleteObject(hDib);
                if (hdcMem != IntPtr.Zero) FluentNative.DeleteDC(hdcMem);
                e.Graphics.ReleaseHdc(hdcScreen);
            }
        }

        private void DrawMenuSurface(Graphics g, int w, int h, bool acrylic)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

            bool dark = _p.IsDark;
            if (acrylic)
            {
                // Transparent client area lets SetWindowCompositionAttribute smoky Acrylic blur shine cleanly
                g.Clear(Color.Transparent);
            }
            else
            {
                g.Clear(_p.Surface);
            }

            Color textPrimary = dark ? Color.FromArgb(250, 250, 250) : Color.FromArgb(24, 24, 24);
            Color textMuted = dark ? Color.FromArgb(190, 194, 200) : Color.FromArgb(92, 96, 102);
            Color hoverFill = dark ? Color.FromArgb(28, 255, 255, 255) : Color.FromArgb(22, 0, 0, 0);
            Color sepCol = dark ? Color.FromArgb(26, 255, 255, 255) : Color.FromArgb(20, 0, 0, 0);
            Color accentCol = _accentFill;

            StringFormat sfLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            StringFormat sfRight = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };
            StringFormat sfCenter = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap };

            using (Font fReg = MakeUiFontPx(12.3f, FontStyle.Regular))
            using (Font fBold = MakeUiFontPx(12.3f, FontStyle.Bold))
            using (Font fHeader = MakeUiFontPx(11.0f, FontStyle.Bold))
            using (Font fSub = MakeUiFontPx(11.0f, FontStyle.Regular))
            using (Font fIcon = MakeIconFontPx(13.2f))
            using (Font fCh = MakeIconFontPx(10.0f))
            {
                int scrollY = AutoScrollPosition.Y;
                for (int i = 0; i < _items.Count; i++)
                {
                    FluentMenuItemData it = _items[i];
                    Rectangle r = _itemRects[i];
                    r.Offset(0, scrollY);
                    if (r.Bottom < 0 || r.Top > h) continue;

                    if (it.IsSeparator)
                    {
                        int sy = r.Top + r.Height / 2;
                        using (Pen sp = new Pen(sepCol, 1f))
                            g.DrawLine(sp, r.Left + S(8), sy, r.Right - S(8), sy);
                        continue;
                    }

                    if (it.IsHeader)
                    {
                        RectangleF hr = new RectangleF(r.Left + S(10), r.Top + S(2), r.Width - S(20), r.Height - S(2));
                        using (Brush hb = new SolidBrush(textMuted))
                            g.DrawString(it.Text, fHeader, hb, hr, sfLeft);
                        continue;
                    }

                    bool isHovered = (i == _hoverIndex || i == _openSubIndex) && it.Enabled;
                    if (isHovered)
                    {
                        using (GraphicsPath hp = ThemeHelper.CreateRoundedRect(r, S(5)))
                        using (Brush hb = new SolidBrush(hoverFill))
                            g.FillPath(hb, hp);
                    }

                    int textX = r.Left + S(10);
                    if (it.Checked && string.IsNullOrEmpty(it.Glyph) && !it.HasDot)
                    {
                        Rectangle pill = new Rectangle(r.Left + S(2), r.Top + S(8), Math.Max(2, S(3)), r.Height - S(16));
                        using (GraphicsPath pp = ThemeHelper.CreateRoundedRect(pill, 1))
                        using (Brush pb = new SolidBrush(accentCol))
                            g.FillPath(pb, pp);

                        if (ThemeHelper.HasIconFont)
                        {
                            using (Brush cb = new SolidBrush(accentCol))
                                g.DrawString(FluentGlyphs.Check, fIcon, cb, new RectangleF(r.Left + S(8), r.Top, S(22), r.Height), sfCenter);
                        }
                        textX = r.Left + S(34);
                    }
                    else if (it.HasDot)
                    {
                        int ds = S(8);
                        using (Brush db = new SolidBrush(it.DotColor))
                            g.FillEllipse(db, r.Left + S(14), r.Top + (r.Height - ds) / 2, ds, ds);
                        textX = r.Left + S(32);
                    }
                    else if (!string.IsNullOrEmpty(it.Glyph) && ThemeHelper.HasIconFont)
                    {
                        Color gc = !it.Enabled ? textMuted : (it.HasGlyphColor ? it.GlyphColor : (it.Checked ? accentCol : textPrimary));
                        using (Brush gb = new SolidBrush(gc))
                            g.DrawString(it.Glyph, fIcon, gb, new RectangleF(r.Left + S(8), r.Top, S(22), r.Height), sfCenter);
                        if (it.Checked)
                        {
                            Rectangle pill = new Rectangle(r.Left + S(2), r.Top + S(8), Math.Max(2, S(3)), r.Height - S(16));
                            using (GraphicsPath pp = ThemeHelper.CreateRoundedRect(pill, 1))
                            using (Brush pb = new SolidBrush(accentCol))
                                g.FillPath(pb, pp);
                        }
                        textX = r.Left + S(34);
                    }
                    else
                    {
                        textX = r.Left + S(12);
                    }

                    int rightEdge = r.Right - S(10);
                    if (it.SubMenuProvider != null)
                    {
                        RectangleF ar = new RectangleF(r.Right - S(22), r.Top, S(16), r.Height);
                        if (ThemeHelper.HasIconFont)
                        {
                            using (Brush ab = new SolidBrush(textMuted))
                                g.DrawString(FluentGlyphs.ChevronRight, fCh, ab, ar, sfCenter);
                        }
                        rightEdge = r.Right - S(26);
                    }

                    if (!string.IsNullOrEmpty(it.BadgeText))
                    {
                        int bw = (int)Math.Ceiling(g.MeasureString(it.BadgeText, fSub).Width) + S(12);
                        Rectangle br = new Rectangle(rightEdge - bw, r.Top + S(6), bw, r.Height - S(12));
                        Color bc = it.BadgeColor;
                        using (GraphicsPath bp = ThemeHelper.CreateRoundedRect(br, S(8)))
                        using (Brush bbg = new SolidBrush(Color.FromArgb(44, bc.R, bc.G, bc.B)))
                            g.FillPath(bbg, bp);
                        using (Brush bt = new SolidBrush(bc))
                            g.DrawString(it.BadgeText, fSub, bt, br, sfCenter);
                        rightEdge = br.Left - S(8);
                    }

                    if (!string.IsNullOrEmpty(it.SubText))
                    {
                        int sw = (int)Math.Ceiling(g.MeasureString(it.SubText, fSub).Width) + S(4);
                        RectangleF sr = new RectangleF(Math.Max(textX + S(20), rightEdge - sw), r.Top, sw, r.Height);
                        using (Brush sb = new SolidBrush(it.Enabled ? textMuted : sepCol))
                            g.DrawString(it.SubText, fSub, sb, sr, sfRight);
                        rightEdge = (int)sr.Left - S(8);
                    }

                    RectangleF tr = new RectangleF(textX, r.Top, Math.Max(10, rightEdge - textX), r.Height);
                    Font tf = it.Bold ? fBold : fReg;
                    Color tc = it.Enabled ? textPrimary : textMuted;
                    using (Brush tb = new SolidBrush(tc))
                        g.DrawString(it.Text, tf, tb, tr, sfLeft);
                }
            }

            if (!acrylic)
            {
                using (Pen bp = new Pen(_p.Border, 1f))
                    g.DrawRectangle(bp, 0, 0, w - 1, h - 1);
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _subTimer.Stop();
                _subTimer.Dispose();
                CloseChild();
            }
            base.Dispose(disposing);
        }
    }
}
