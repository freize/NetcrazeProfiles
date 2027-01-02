using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace NetcrazeProfiles
{
    public class ScenesForm : Form
    {
        private readonly ThemePalette _p;
        private readonly List<HostInfo> _hosts;
        private readonly List<PolicyInfo> _policies;
        private readonly List<SceneRule> _scenes = new List<SceneRule>();

        private readonly ListBox _lstScenes;
        private readonly TextBox _txtSceneName;
        private readonly Panel _targetsPanel;
        private readonly List<TargetRow> _rows = new List<TargetRow>();
        private int _selectedIndex = -1;
        private bool _loadingUi;

        private class TargetRow
        {
            public ModernSelect CmbDevice;
            public ModernSelect CmbPolicy;
            public ModernButton BtnRemove;
            public Control[] All;
        }

        public List<SceneRule> ResultScenes { get; private set; }

        public ScenesForm(List<SceneRule> currentScenes, List<HostInfo> hosts, List<PolicyInfo> policies)
        {
            _p = ThemeHelper.GetPalette(false);
            _hosts = hosts ?? new List<HostInfo>();
            _policies = policies ?? new List<PolicyInfo>();
            if (currentScenes != null)
            {
                for (int i = 0; i < currentScenes.Count; i++)
                {
                    SceneRule sr = currentScenes[i];
                    if (sr == null) continue;
                    SceneRule copy = new SceneRule { Name = sr.Name ?? "" };
                    if (sr.Targets != null)
                    {
                        for (int j = 0; j < sr.Targets.Count; j++)
                        {
                            SceneDeviceTarget t = sr.Targets[j];
                            if (t == null) continue;
                            copy.Targets.Add(new SceneDeviceTarget { Mac = t.Mac ?? "", Name = t.Name ?? "", Policy = t.Policy ?? "" });
                        }
                    }
                    _scenes.Add(copy);
                }
            }

            Text = L.T("Netcraze Profiles — Multi-device Scenes", "Netcraze Profiles — Сценарии (несколько устройств)");
            Icon = IconFactory.LoadAppIcon();
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(720, 470);
            Font = ThemeHelper.MakeFont(9.0f, FontStyle.Regular);
            BackColor = _p.Back;
            ForeColor = _p.Text;
            KeyPreview = true;
            KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); } };

            Controls.Add(new FluentTitleBar(this, _p, Text, FluentGlyphs.Layers));

            Label hint = new Label
            {
                Text = L.T(
                    "Apply policies to multiple devices in one click from the tray menu (e.g. \"Movie Night\", \"Gaming\", \"All Direct\").",
                    "Переключайте политики сразу на нескольких устройствах одним кликом из меню в трее (например, «Кино», «Игры», «Все напрямую»)."),
                Left = 18,
                Top = 44,
                Width = 684,
                Height = 20,
                ForeColor = _p.MutedText,
                Font = ThemeHelper.MakeFont(8.4f, FontStyle.Regular)
            };
            Controls.Add(hint);

            // Left card: scene list
            FluentCard leftCard = new FluentCard(_p)
            {
                Left = 18,
                Top = 70,
                Width = 212,
                Height = 326,
                CornerRadius = 9
            };
            _lstScenes = new ListBox
            {
                Left = 8,
                Top = 8,
                Width = leftCard.Width - 16,
                Height = leftCard.Height - 54,
                BorderStyle = BorderStyle.None,
                BackColor = _p.Surface,
                ForeColor = _p.Text,
                IntegralHeight = false
            };
            _lstScenes.SelectedIndexChanged += (s, e) =>
            {
                if (_loadingUi) return;
                CommitCurrentSceneUi();
                _selectedIndex = _lstScenes.SelectedIndex;
                LoadSelectedSceneUi();
            };
            leftCard.Controls.Add(_lstScenes);

            ModernButton btnAddScene = new ModernButton(_p, false)
            {
                Text = L.T("+ Add", "+ Добавить"),
                Left = 8,
                Top = leftCard.Height - 38,
                Width = 102,
                Height = 30
            };
            btnAddScene.Click += (s, e) => AddScene();
            leftCard.Controls.Add(btnAddScene);

            ModernButton btnDelScene = new ModernButton(_p, false)
            {
                Text = L.T("Delete", "Удалить"),
                Left = 116,
                Top = leftCard.Height - 38,
                Width = 88,
                Height = 30
            };
            btnDelScene.Click += (s, e) => DeleteSelectedScene();
            leftCard.Controls.Add(btnDelScene);
            Controls.Add(leftCard);

            // Right card: selected scene editor
            FluentCard rightCard = new FluentCard(_p)
            {
                Left = 242,
                Top = 70,
                Width = 460,
                Height = 326,
                CornerRadius = 9
            };
            Label lblName = new Label
            {
                Text = L.T("Scene name:", "Название сценария:"),
                Left = 14,
                Top = 14,
                Width = 135,
                Height = 20,
                ForeColor = _p.Text
            };
            rightCard.Controls.Add(lblName);

            _txtSceneName = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = _p.InputBack,
                ForeColor = _p.Text,
                Font = Font
            };
            _txtSceneName.TextChanged += (s, e) =>
            {
                if (_loadingUi || _selectedIndex < 0 || _selectedIndex >= _scenes.Count) return;
                _scenes[_selectedIndex].Name = _txtSceneName.Text;
                _loadingUi = true;
                try { _lstScenes.Items[_selectedIndex] = GetSceneDisplay(_scenes[_selectedIndex]); }
                finally { _loadingUi = false; }
            };
            ModernFieldHost nameHost = new ModernFieldHost(_p, _txtSceneName, 152, 10, 294, 28, new Padding(8, 5, 8, 5));
            rightCard.Controls.Add(nameHost);
            rightCard.AddDivider(46);

            _targetsPanel = new Panel
            {
                Left = 10,
                Top = 52,
                Width = rightCard.Width - 20,
                Height = rightCard.Height - 98,
                AutoScroll = true,
                BackColor = Color.Transparent
            };
            rightCard.Controls.Add(_targetsPanel);

            ModernButton btnAddTarget = new ModernButton(_p, false)
            {
                Text = L.T("+ Add device", "+ Добавить устройство"),
                Left = 12,
                Top = rightCard.Height - 38,
                Width = 180,
                Height = 30
            };
            btnAddTarget.Click += (s, e) => AddTargetRow(new SceneDeviceTarget());
            rightCard.Controls.Add(btnAddTarget);
            Controls.Add(rightCard);

            Panel footer = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                BackColor = _p.Surface
            };
            footer.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 1, BackColor = _p.Separator });

            ModernButton btnCancel = new ModernButton(_p, false)
            {
                Text = L.Cancel,
                Left = ClientSize.Width - 114,
                Top = 13,
                Width = 96,
                Height = 30,
                DialogResult = DialogResult.Cancel
            };
            ModernButton btnSave = new ModernButton(_p, true)
            {
                Text = L.Save,
                Left = btnCancel.Left - 112,
                Top = 13,
                Width = 102,
                Height = 30
            };
            btnSave.Click += (s, e) => SaveAndClose();
            footer.Controls.Add(btnSave);
            footer.Controls.Add(btnCancel);
            Controls.Add(footer);
            AcceptButton = btnSave;
            CancelButton = btnCancel;

            ReloadSceneList(_scenes.Count > 0 ? 0 : -1);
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

        private static string GetSceneDisplay(SceneRule sr)
        {
            string name = (sr != null && !string.IsNullOrWhiteSpace(sr.Name)) ? sr.Name.Trim() : L.T("(Untitled scene)", "(Без названия)");
            int cnt = (sr != null && sr.Targets != null) ? sr.Targets.Count : 0;
            return name + " (" + cnt + ")";
        }

        private void ReloadSceneList(int selectIdx)
        {
            _loadingUi = true;
            try
            {
                _lstScenes.Items.Clear();
                for (int i = 0; i < _scenes.Count; i++)
                    _lstScenes.Items.Add(GetSceneDisplay(_scenes[i]));
                _selectedIndex = (selectIdx >= 0 && selectIdx < _scenes.Count) ? selectIdx : -1;
                _lstScenes.SelectedIndex = _selectedIndex;
            }
            finally
            {
                _loadingUi = false;
            }
            LoadSelectedSceneUi();
        }

        private void AddScene()
        {
            CommitCurrentSceneUi();
            SceneRule sr = new SceneRule { Name = L.T("Scene " + (_scenes.Count + 1), "Сценарий " + (_scenes.Count + 1)) };
            _scenes.Add(sr);
            ReloadSceneList(_scenes.Count - 1);
            if (_txtSceneName != null) { _txtSceneName.Focus(); _txtSceneName.SelectAll(); }
        }

        private void DeleteSelectedScene()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _scenes.Count) return;
            _scenes.RemoveAt(_selectedIndex);
            ReloadSceneList(Math.Min(_selectedIndex, _scenes.Count - 1));
        }

        private void ClearRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                foreach (Control c in _rows[i].All)
                {
                    _targetsPanel.Controls.Remove(c);
                    try { c.Dispose(); } catch { }
                }
            }
            _rows.Clear();
        }

        private void LoadSelectedSceneUi()
        {
            _loadingUi = true;
            try
            {
                ClearRows();
                bool hasSel = _selectedIndex >= 0 && _selectedIndex < _scenes.Count;
                _txtSceneName.Enabled = hasSel;
                _targetsPanel.Enabled = hasSel;
                if (!hasSel)
                {
                    _txtSceneName.Text = "";
                    return;
                }
                SceneRule sr = _scenes[_selectedIndex];
                _txtSceneName.Text = sr.Name ?? "";
                if (sr.Targets != null)
                {
                    for (int i = 0; i < sr.Targets.Count; i++)
                        AddTargetRow(sr.Targets[i]);
                }
            }
            finally
            {
                _loadingUi = false;
            }
        }

        private void AddTargetRow(SceneDeviceTarget target)
        {
            if (_selectedIndex < 0 || _selectedIndex >= _scenes.Count) return;
            int y = _rows.Count * 36 + 4;

            ModernSelect cmbDev = new ModernSelect(_p, false)
            {
                Left = 2,
                Top = y,
                Width = 212,
                Height = 28,
                MinDropDownWidth = 240
            };
            int selDev = -1;
            for (int i = 0; i < _hosts.Count; i++)
            {
                HostInfo h = _hosts[i];
                if (h == null || string.IsNullOrEmpty(h.Mac)) continue;
                int idx = cmbDev.Items.Count;
                cmbDev.Items.Add(h);
                if (!string.IsNullOrEmpty(target.Mac) && string.Equals(h.Mac, target.Mac, StringComparison.OrdinalIgnoreCase))
                    selDev = idx;
            }
            if (selDev < 0 && !string.IsNullOrEmpty(target.Mac))
            {
                selDev = cmbDev.Items.Count;
                cmbDev.Items.Add(new HostInfo { Mac = target.Mac, Name = string.IsNullOrEmpty(target.Name) ? target.Mac : target.Name });
            }
            if (selDev >= 0) cmbDev.SelectedIndex = selDev;
            else if (cmbDev.Items.Count > 0) cmbDev.SelectedIndex = 0;

            ModernSelect cmbPol = new ModernSelect(_p, false)
            {
                Left = 220,
                Top = y,
                Width = 172,
                Height = 28,
                MinDropDownWidth = 200
            };
            cmbPol.Items.Add(new PolicyInfo { Id = "", Description = L.DefaultPolicy });
            int selPol = 0;
            for (int i = 0; i < _policies.Count; i++)
            {
                PolicyInfo p = _policies[i];
                if (p == null || string.IsNullOrEmpty(p.Id)) continue;
                int idx = cmbPol.Items.Count;
                cmbPol.Items.Add(p);
                if (!string.IsNullOrEmpty(target.Policy) && string.Equals(p.Id, target.Policy, StringComparison.OrdinalIgnoreCase))
                    selPol = idx;
            }
            cmbPol.SelectedIndex = selPol;

            ModernButton btnRem = new ModernButton(_p, false)
            {
                Text = "×",
                Left = 398,
                Top = y,
                Width = 30,
                Height = 28
            };
            TargetRow row = new TargetRow
            {
                CmbDevice = cmbDev,
                CmbPolicy = cmbPol,
                BtnRemove = btnRem,
                All = new Control[] { cmbDev, cmbPol, btnRem }
            };
            btnRem.Click += (s, e) =>
            {
                _rows.Remove(row);
                foreach (Control c in row.All)
                {
                    _targetsPanel.Controls.Remove(c);
                    try { c.Dispose(); } catch { }
                }
                ReflowRows();
            };

            _rows.Add(row);
            _targetsPanel.Controls.Add(cmbDev);
            _targetsPanel.Controls.Add(cmbPol);
            _targetsPanel.Controls.Add(btnRem);
        }

        private void ReflowRows()
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                int y = i * 36 + 4;
                _rows[i].CmbDevice.Top = y;
                _rows[i].CmbPolicy.Top = y;
                _rows[i].BtnRemove.Top = y;
            }
        }

        private void CommitCurrentSceneUi()
        {
            if (_selectedIndex < 0 || _selectedIndex >= _scenes.Count) return;
            SceneRule sr = _scenes[_selectedIndex];
            sr.Name = (_txtSceneName.Text ?? "").Trim();
            sr.Targets = new List<SceneDeviceTarget>();
            for (int i = 0; i < _rows.Count; i++)
            {
                HostInfo h = _rows[i].CmbDevice.SelectedItem as HostInfo;
                if (h == null || string.IsNullOrEmpty(h.Mac)) continue;
                PolicyInfo p = _rows[i].CmbPolicy.SelectedItem as PolicyInfo;
                sr.Targets.Add(new SceneDeviceTarget
                {
                    Mac = h.Mac,
                    Name = h.DisplayName,
                    Policy = p != null ? (p.Id ?? "") : ""
                });
            }
        }

        private void SaveAndClose()
        {
            CommitCurrentSceneUi();
            List<SceneRule> clean = new List<SceneRule>();
            for (int i = 0; i < _scenes.Count; i++)
            {
                SceneRule sr = _scenes[i];
                if (sr == null || string.IsNullOrWhiteSpace(sr.Name)) continue;
                clean.Add(sr);
            }
            ResultScenes = clean;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
