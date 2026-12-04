using System;
using System.Drawing;
using System.Windows.Forms;

namespace ThirdsOverlay
{
    internal sealed class Toolbar : Form
    {
        private const int ToggleVisibilityKey = 1;
        private const int ToggleLockKey = 2;
        private const uint CtrlShiftNoRepeat = 0x4006;
        private static readonly Color Ink = Color.FromArgb(26, 40, 60);
        private static readonly Color Blue = Color.FromArgb(27, 91, 203);
        private static readonly Color LightBlue = Color.FromArgb(229, 239, 255);
        private readonly Preferences preferences;
        private readonly GridForm grid;
        private readonly Timer saveTimer = new Timer { Interval = 350 };
        private readonly ToolTip tips = new ToolTip { ShowAlways = true };
        private readonly ContextMenuStrip menu = new ContextMenuStrip();
        private readonly Font toolbarFont = new Font("Malgun Gothic", 9, FontStyle.Regular);
        private readonly Icon appIcon;
        private readonly Button select, toggleLock, toggleGrid, settings;
        private readonly Label status;
        private bool visibilityKeyAvailable, lockKeyAvailable, selecting, started;
        private bool savePending;

        internal Toolbar(Preferences preferences)
        {
            this.preferences = preferences;
            grid = new GridForm(preferences);
            grid.AreaChanged += area =>
            {
                preferences.Area = area;
                UpdateControls();
                QueueSave();
            };
            grid.Activated += delegate { RaiseToolbar(); };
            saveTimer.Tick += delegate { SavePreferences(); };

            SuspendLayout();
            Text = "삼분할 격자";
            appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (appIcon != null)
                Icon = appIcon;
            Font = toolbarFont;
            BackColor = Color.FromArgb(246, 248, 252);
            ForeColor = Ink;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(380, 81);

            select = MakeButton("영역 지정", 10, 120, true);
            toggleLock = MakeButton("고정", 136, 104, false);
            toggleGrid = MakeButton("숨기기", 246, 86, false);
            settings = MakeButton("⋯", 338, 32, false);
            settings.AccessibleName = "격자 설정";
            select.Click += delegate { SelectArea(); };
            toggleLock.Click += delegate { ToggleLock(); };
            toggleGrid.Click += delegate { ToggleVisibility(); };
            settings.Click += delegate { menu.Show(settings, new Point(settings.Width, settings.Height + 2),
                ToolStripDropDownDirection.BelowLeft); };

            status = new Label
            {
                Location = new Point(11, 51),
                Size = new Size(358, 21),
                AutoEllipsis = true,
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(65, 82, 109),
                AccessibleName = "격자 상태"
            };
            Controls.Add(status);

            tips.SetToolTip(select, "검은 여백을 제외하고 영상이 보이는 영역을 드래그하세요.");
            tips.SetToolTip(settings, "격자 선의 색, 굵기, 불투명도와 단축키");
            menu.Font = toolbarFont;
            menu.Opening += (sender, e) =>
            {
                BuildMenu();
                e.Cancel = false;
            };
            UpdateControls();
            ResumeLayout(false);
        }

        private Button MakeButton(string caption, int left, int width, bool primary)
        {
            var button = new Button
            {
                Text = caption,
                Bounds = new Rectangle(left, 10, width, 34),
                FlatStyle = FlatStyle.Flat,
                BackColor = primary ? Blue : Color.White,
                ForeColor = primary ? Color.White : Ink,
                UseVisualStyleBackColor = false
            };
            button.FlatAppearance.BorderColor = primary ? Blue : Color.FromArgb(212, 221, 234);
            button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(21, 75, 175) : LightBlue;
            button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(18, 62, 147) :
                Color.FromArgb(213, 227, 247);
            Controls.Add(button);
            return button;
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Location = ScreenPlacement.PlaceToolbar(preferences.ToolbarLocation, Size);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            started = true;
            RefreshGrid();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (started && WindowState == FormWindowState.Normal && Visible)
            {
                preferences.ToolbarLocation = Location;
                QueueSave();
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            visibilityKeyAvailable = Native.RegisterHotKey(Handle, ToggleVisibilityKey,
                CtrlShiftNoRepeat, (uint)Keys.F9);
            lockKeyAvailable = Native.RegisterHotKey(Handle, ToggleLockKey, CtrlShiftNoRepeat, (uint)Keys.F10);
            if (toggleGrid != null)
                UpdateControls();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (visibilityKeyAvailable)
                Native.UnregisterHotKey(Handle, ToggleVisibilityKey);
            if (lockKeyAvailable)
                Native.UnregisterHotKey(Handle, ToggleLockKey);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0312 && started && !selecting)
            {
                if (message.WParam.ToInt32() == ToggleVisibilityKey)
                    ToggleVisibility();
                if (message.WParam.ToInt32() == ToggleLockKey)
                    ToggleLock();
            }
            if (message.Msg == 0x007E && started && IsHandleCreated)
                BeginInvoke(new Action(DisplayChanged));
            base.WndProc(ref message);
        }

        private void DisplayChanged()
        {
            if (IsDisposed)
                return;
            if (WindowState == FormWindowState.Normal)
                Location = ScreenPlacement.PlaceToolbar(Location, Size);
            if (!preferences.Area.IsEmpty && !ScreenPlacement.CanUse(preferences.Area))
            {
                preferences.Area = Rectangle.Empty;
                QueueSave();
            }
            if (!selecting)
                RefreshGrid();
        }

        private void SelectArea()
        {
            Point location = Location;
            selecting = true;
            grid.Hide();
            Hide();
            try
            {
                using (var selection = new SelectionForm(location))
                {
                    if (selection.ShowDialog() == DialogResult.OK)
                    {
                        preferences.Area = selection.SelectedArea;
                        preferences.GridVisible = true;
                        QueueSave();
                    }
                }
            }
            finally
            {
                selecting = false;
                Show();
                RefreshGrid();
            }
        }

        private void ToggleVisibility()
        {
            if (preferences.Area.IsEmpty)
                return;
            preferences.GridVisible = !preferences.GridVisible;
            RefreshGrid();
            QueueSave();
        }

        private void ToggleLock()
        {
            if (preferences.Area.IsEmpty || !preferences.GridVisible)
                return;
            preferences.Locked = !preferences.Locked;
            RefreshGrid();
            QueueSave();
        }

        private void RefreshGrid()
        {
            if (preferences.Area.IsEmpty || !preferences.GridVisible)
                grid.Hide();
            else
            {
                grid.RefreshGrid(preferences.Area);
                RaiseToolbar();
            }
            UpdateControls();
        }

        private void RaiseToolbar()
        {
            if (IsHandleCreated && Visible && WindowState != FormWindowState.Minimized)
                Native.SetWindowPos(Handle, Native.Topmost, 0, 0, 0, 0,
                    Native.NoMove | Native.NoSize | Native.NoActivate);
        }

        internal void RestoreToolbar()
        {
            if (selecting || IsDisposed)
                return;
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Show();
            RaiseToolbar();
            Activate();
        }

        private void UpdateControls()
        {
            bool hasArea = !preferences.Area.IsEmpty;
            toggleGrid.Enabled = hasArea;
            toggleLock.Enabled = hasArea && preferences.GridVisible;
            toggleGrid.Text = preferences.GridVisible ? "숨기기" : "보이기";
            toggleLock.Text = preferences.Locked ? "고정 해제" : "고정";
            toggleLock.BackColor = preferences.Locked && toggleLock.Enabled ? LightBlue : Color.White;
            tips.SetToolTip(toggleGrid, visibilityKeyAvailable ? "격자 표시 전환   Ctrl+Shift+F9" : "격자 표시 전환");
            tips.SetToolTip(toggleLock, lockKeyAvailable ? "격자 고정 전환   Ctrl+Shift+F10" : "격자 고정 전환");

            if (!hasArea)
                status.Text = "영역 지정을 눌러 영상이 보이는 부분을 선택하세요.";
            else if (!preferences.GridVisible)
                status.Text = "격자가 숨겨져 있습니다.";
            else
            {
                string size = preferences.Area.Width + " × " + preferences.Area.Height + " px";
                status.Text = preferences.Locked ? size + "   ·   고정됨 · 영상 조작 가능" :
                    size + "   ·   선으로 이동, 파란 손잡이로 조절";
            }
        }

        private void BuildMenu()
        {
            while (menu.Items.Count > 0)
                menu.Items[0].Dispose();

            menu.Items.Add(Choices("선 색상", new[] { "흰색", "노란색", "검은색" },
                new[] { 0, 1, 2 }, preferences.ColorIndex, value => preferences.ColorIndex = value));
            menu.Items.Add(Choices("선 굵기", new[] { "1 px", "2 px", "3 px" },
                new[] { 1, 2, 3 }, preferences.Thickness, value => preferences.Thickness = value));
            menu.Items.Add(Choices("불투명도", new[] { "40%", "75%", "100%" },
                new[] { 40, 75, 100 }, preferences.Strength, value => preferences.Strength = value));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("표시 전환    Ctrl+Shift+F9" +
                (visibilityKeyAvailable ? "" : " (사용 중)")) { Enabled = false });
            menu.Items.Add(new ToolStripMenuItem("고정 전환    Ctrl+Shift+F10" +
                (lockKeyAvailable ? "" : " (사용 중)")) { Enabled = false });
        }

        private ToolStripMenuItem Choices(string caption, string[] labels, int[] values, int current, Action<int> set)
        {
            var parent = new ToolStripMenuItem(caption);
            for (int i = 0; i < labels.Length; i++)
            {
                int value = values[i];
                var item = new ToolStripMenuItem(labels[i]) { Checked = value == current };
                item.Click += delegate
                {
                    set(value);
                    RefreshGrid();
                    QueueSave();
                };
                parent.DropDownItems.Add(item);
            }
            return parent;
        }

        private void QueueSave()
        {
            savePending = true;
            saveTimer.Stop();
            saveTimer.Start();
        }

        private void SavePreferences()
        {
            saveTimer.Stop();
            if (savePending)
                savePending = !preferences.Save();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            SavePreferences();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                grid.Dispose();
                saveTimer.Dispose();
                tips.Dispose();
                menu.Dispose();
            }
            base.Dispose(disposing);
            if (disposing)
            {
                toolbarFont.Dispose();
                if (appIcon != null)
                    appIcon.Dispose();
            }
        }
    }
}
