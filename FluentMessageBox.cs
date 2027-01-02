using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class FluentMessageBox : Form
    {
        private readonly ThemePalette _p;
        private readonly MessageBoxIcon _icon;
        private readonly Color _badgeColor;
        private readonly string _badgeGlyph;

        private FluentMessageBox(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            _p = ThemeHelper.GetPalette(false);
            _icon = icon;

            if (icon == MessageBoxIcon.Error || icon == MessageBoxIcon.Hand || icon == MessageBoxIcon.Stop)
            {
                _badgeColor = Color.FromArgb(239, 68, 68);
                _badgeGlyph = "!";
            }
            else if (icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Exclamation)
            {
                _badgeColor = Color.FromArgb(245, 158, 11);
                _badgeGlyph = "!";
            }
            else if (icon == MessageBoxIcon.Question)
            {
                _badgeColor = _p.Accent;
                _badgeGlyph = "?";
            }
            else
            {
                _badgeColor = _p.Accent;
                _badgeGlyph = "i";
            }

            string title = string.IsNullOrWhiteSpace(caption) ? "Netcraze Profiles" : caption;
            Text = title;
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;

            int minW = 390;
            int maxW = 540;
            int contentPadX = 20;
            int iconColW = 46;
            string safeText = (text ?? "").Replace("\r\n", "\n").Replace("\n", Environment.NewLine);

            // Measure needed width/height at logical 96 DPI (ScaleFormForDpi scales later)
            int textW = 340;
            Size measured = TextRenderer.MeasureText(
                safeText,
                Font,
                new Size(maxW - contentPadX * 2 - iconColW, 2000),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);
            int targetTextW = Math.Max(260, Math.Min(maxW - contentPadX * 2 - iconColW, measured.Width + 14));
            int formW = Math.Max(minW, Math.Min(maxW, contentPadX * 2 + iconColW + targetTextW));
            textW = formW - contentPadX * 2 - iconColW;

            measured = TextRenderer.MeasureText(
                safeText,
                Font,
                new Size(textW, 2000),
                TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPrefix);

            bool needScroll = measured.Height > 270;
            int bodyH = Math.Max(46, Math.Min(270, measured.Height + 10));
            int titleH = 38;
            int bodyTop = titleH + 16;
            int footerH = 54;
            int formH = bodyTop + bodyH + 18 + footerH;

            ClientSize = new Size(formW, formH);

            string titleGlyph = (icon == MessageBoxIcon.Warning || icon == MessageBoxIcon.Error)
                ? FluentGlyphs.Shield
                : FluentGlyphs.Info;
            Controls.Add(new FluentTitleBar(this, _p, title, titleGlyph));

            // Circular icon badge
            Panel badgePanel = new Panel
            {
                Left = contentPadX,
                Top = bodyTop + 2,
                Width = 34,
                Height = 34,
                BackColor = Color.Transparent
            };
            badgePanel.Paint += (s, e) =>
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int sz = Math.Min(badgePanel.Width, badgePanel.Height) - 2;
                int ox = (badgePanel.Width - sz) / 2;
                int oy = (badgePanel.Height - sz) / 2;
                using (Brush bg = new SolidBrush(Color.FromArgb(_p.IsDark ? 46 : 30, _badgeColor.R, _badgeColor.G, _badgeColor.B)))
                using (Pen bp = new Pen(Color.FromArgb(_p.IsDark ? 120 : 95, _badgeColor.R, _badgeColor.G, _badgeColor.B), 1f))
                {
                    g.FillEllipse(bg, ox, oy, sz, sz);
                    g.DrawEllipse(bp, ox, oy, sz, sz);
                }
                Color fg = _p.IsDark ? ThemeHelper.Blend(_badgeColor, Color.White, 0.25) : ThemeHelper.Blend(_badgeColor, Color.Black, 0.15);
                using (Brush tb = new SolidBrush(fg))
                {
                    IconFactory.DrawCenteredGlyph(
                        g,
                        _badgeGlyph,
                        ThemeHelper.DisplayFontName,
                        FontStyle.Bold,
                        Math.Max(11f, sz * 0.50f),
                        tb,
                        badgePanel.Width * 0.5f,
                        badgePanel.Height * 0.5f);
                }
            };
            Controls.Add(badgePanel);

            if (needScroll)
            {
                TextBox txtBox = new TextBox
                {
                    Left = contentPadX + iconColW,
                    Top = bodyTop,
                    Width = textW,
                    Height = bodyH,
                    Multiline = true,
                    ReadOnly = true,
                    BorderStyle = BorderStyle.None,
                    ScrollBars = ScrollBars.Vertical,
                    BackColor = _p.Back,
                    ForeColor = _p.Text,
                    Font = Font,
                    Text = safeText,
                    TabStop = false
                };
                Controls.Add(txtBox);
            }
            else
            {
                Label lbl = new Label
                {
                    Left = contentPadX + iconColW,
                    Top = bodyTop,
                    Width = textW,
                    Height = bodyH,
                    BackColor = Color.Transparent,
                    ForeColor = _p.Text,
                    Font = Font,
                    Text = safeText,
                    UseMnemonic = false
                };
                Controls.Add(lbl);
            }

            // Footer with Fluent buttons
            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = footerH,
                BackColor = _p.Surface
            };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            int bx = formW - 16;
            int by = 12;
            int bh = 30;
            int gap = 8;

            if (buttons == MessageBoxButtons.YesNoCancel)
            {
                ModernButton btnCancel = AddFooterButton(footer, L.Cancel, bx - 92, by, 92, bh, false, DialogResult.Cancel);
                bx = btnCancel.Left - gap;
                ModernButton btnNo = AddFooterButton(footer, L.T("No", "Нет"), bx - 84, by, 84, bh, false, DialogResult.No);
                bx = btnNo.Left - gap;
                ModernButton btnYes = AddFooterButton(footer, L.T("Yes", "Да"), bx - 88, by, 88, bh, true, DialogResult.Yes);
                AcceptButton = btnYes;
                CancelButton = btnCancel;
            }
            else if (buttons == MessageBoxButtons.YesNo)
            {
                ModernButton btnNo = AddFooterButton(footer, L.T("No", "Нет"), bx - 88, by, 88, bh, false, DialogResult.No);
                bx = btnNo.Left - gap;
                ModernButton btnYes = AddFooterButton(footer, L.T("Yes", "Да"), bx - 92, by, 92, bh, true, DialogResult.Yes);
                AcceptButton = btnYes;
                CancelButton = btnNo;
            }
            else if (buttons == MessageBoxButtons.OKCancel)
            {
                ModernButton btnCancel = AddFooterButton(footer, L.Cancel, bx - 94, by, 94, bh, false, DialogResult.Cancel);
                bx = btnCancel.Left - gap;
                ModernButton btnOk = AddFooterButton(footer, "OK", bx - 88, by, 88, bh, true, DialogResult.OK);
                AcceptButton = btnOk;
                CancelButton = btnCancel;
            }
            else
            {
                ModernButton btnOk = AddFooterButton(footer, "OK", bx - 94, by, 94, bh, true, DialogResult.OK);
                AcceptButton = btnOk;
                CancelButton = btnOk;
            }

            Controls.Add(footer);

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    if (buttons == MessageBoxButtons.YesNo) DialogResult = DialogResult.No;
                    else if (buttons == MessageBoxButtons.YesNoCancel || buttons == MessageBoxButtons.OKCancel) DialogResult = DialogResult.Cancel;
                    else DialogResult = DialogResult.OK;
                    Close();
                }
            };
        }

        private ModernButton AddFooterButton(Panel footer, string text, int left, int top, int width, int height, bool primary, DialogResult result)
        {
            ModernButton btn = new ModernButton(_p, primary)
            {
                Text = text,
                Left = left,
                Top = top,
                Width = width,
                Height = height,
                DialogResult = result
            };
            btn.Click += (s, e) =>
            {
                DialogResult = result;
                Close();
            };
            footer.Controls.Add(btn);
            return btn;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            FluentNative.ScaleFormForDpi(this);
            ThemeHelper.ApplyWindowChrome(Handle, _p.IsDark, false);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen pen = new Pen(_p.Border, 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        public static DialogResult Show(string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            return Show(null, text, caption, buttons, icon);
        }

        public static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon)
        {
            using (FluentMessageBox dlg = new FluentMessageBox(text, caption, buttons, icon))
            {
                if (owner != null)
                {
                    dlg.StartPosition = FormStartPosition.CenterParent;
                    return dlg.ShowDialog(owner);
                }
                dlg.StartPosition = FormStartPosition.CenterScreen;
                return dlg.ShowDialog();
            }
        }
    }
}
