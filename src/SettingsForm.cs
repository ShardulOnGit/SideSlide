using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// Tray settings window: all options in one place, including the touch response
    /// curves, adaptive fine control, mute-at-zero and OSD position/duration with live preview.
    /// Layout is scaled explicitly from the system DPI (like OsdForm) so it stays crisp
    /// and correctly spaced at 100-200% display scaling.
    /// Read the values through ApplyTo/StartWithWindows after DialogResult.OK.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private const float DefaultSensitivity = 1.0f;
        private const float DefaultEdgeWidth = 0.12f;
        private const float DefaultActivationDistance = 0.03f;
        private const int DefaultOsdDurationMs = 1300;

        private readonly float _scale;
        private readonly OsdForm _osd;
        private readonly double _previewBrightness;
        private readonly Font _titleFont;
        private readonly Font _subtitleFont;

        private readonly CheckBox _chkEnabled;
        private readonly CheckBox _chkSwap;
        private readonly CheckBox _chkInvert;
        private readonly CheckBox _chkPin;
        private readonly CheckBox _chkAdaptive;
        private readonly CheckBox _chkMuteZero;
        private readonly CheckBox _chkAutoStart;
        private readonly CheckBox _chkTopActions;
        private readonly ComboBox[] _cmbTopActions = new ComboBox[5];

        private readonly TrackBar _tbSensitivity;
        private readonly TrackBar _tbEdgeWidth;
        private readonly TrackBar _tbActivation;
        private readonly TrackBar _tbDuration;
        private readonly ComboBox _cmbPosition;

        private readonly Label _lblSensitivity;
        private readonly Label _lblEdgeWidth;
        private readonly Label _lblActivation;
        private readonly Label _lblDuration;

        public SettingsForm(AppConfig config, OsdForm osd, double previewBrightness)
        {
            if (config == null) throw new ArgumentNullException("config");
            if (osd == null) throw new ArgumentNullException("osd");
            _osd = osd;
            _previewBrightness = previewBrightness;
            _scale = NativeMethods.GetSystemDpiScale();

            Text = "SideSlide Settings";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 9f);
            BackColor = Color.White;
            // Layout is 480 x 662 logical pixels. On small or heavily scaled screens the window
            // is clamped to the working area and scrolls instead of running off screen.
            const int desiredWidth = 480;
            const int desiredHeight = 662;
            int maxHeight = Screen.PrimaryScreen.WorkingArea.Height - S(48);
            if (maxHeight < S(320)) maxHeight = S(320);
            if (S(desiredHeight) > maxHeight)
            {
                AutoScroll = true;
                AutoScrollMinSize = new Size(S(desiredWidth), S(desiredHeight));
                ClientSize = new Size(S(desiredWidth) + SystemInformation.VerticalScrollBarWidth, maxHeight);
            }
            else
            {
                ClientSize = new Size(S(desiredWidth), S(desiredHeight));
            }

            _titleFont = new Font("Segoe UI", 13f, FontStyle.Bold);
            _subtitleFont = new Font("Segoe UI", 8.5f);

            Label title = new Label();
            title.Text = "SideSlide settings";
            title.Font = _titleFont;
            title.ForeColor = Color.FromArgb(32, 32, 36);
            title.AutoSize = true;
            title.Location = new Point(S(16), S(10));
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "Changes take effect when you click Save.";
            subtitle.Font = _subtitleFont;
            subtitle.ForeColor = Color.FromArgb(100, 100, 108);
            subtitle.AutoSize = true;
            subtitle.Location = new Point(S(17), S(34));
            Controls.Add(subtitle);

            // ---- Controls ----
            GroupBox grpControls = MakeGroup("Controls", 54, 184);

            _chkEnabled = MakeCheck("Enable edge sliders", 18);
            _chkSwap = MakeCheck("Swap sides (left = volume, right = brightness)", 40);
            _chkInvert = MakeCheck("Invert slide direction", 62);
            _chkPin = MakeCheck("Pin cursor while sliding", 84);
            _chkAdaptive = MakeCheck("Adaptive fine control (slow slides give finer steps)", 106);
            _chkMuteZero = MakeCheck("Mute audio when volume reaches 0%", 128);
            _chkAutoStart = MakeCheck("Start with Windows (sign-in)", 150);

            _chkEnabled.Checked = config.Enabled;
            _chkSwap.Checked = config.SwapSides;
            _chkInvert.Checked = config.InvertDirection;
            _chkPin.Checked = config.PinCursor;
            _chkAdaptive.Checked = config.AdaptiveFine;
            _chkMuteZero.Checked = config.MuteAtZero;
            try { _chkAutoStart.Checked = AutoStart.IsEnabled(); }
            catch (Exception) { _chkAutoStart.Checked = false; }

            grpControls.Controls.Add(_chkEnabled);
            grpControls.Controls.Add(_chkSwap);
            grpControls.Controls.Add(_chkInvert);
            grpControls.Controls.Add(_chkPin);
            grpControls.Controls.Add(_chkAdaptive);
            grpControls.Controls.Add(_chkMuteZero);
            grpControls.Controls.Add(_chkAutoStart);

            // ---- Top-strip actions ----
            GroupBox grpTop = MakeGroup("Top-strip actions", 246, 136);

            _chkTopActions = MakeCheck("Enable top-strip action picker (swipe left/right along the top)", 22);
            _chkTopActions.Checked = config.TopActionsEnabled;
            _chkTopActions.CheckedChanged += delegate { UpdateTopActionControls(); };
            grpTop.Controls.Add(_chkTopActions);

            for (int i = 0; i < _cmbTopActions.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;

                Label lblSlot = new Label();
                lblSlot.Text = "Slot " + (i + 1).ToString(CultureInfo.InvariantCulture);
                lblSlot.AutoSize = true;
                lblSlot.BackColor = Color.White;
                lblSlot.Location = new Point(S(col == 0 ? 12 : 224), S(52 + row * 28));
                grpTop.Controls.Add(lblSlot);

                ComboBox cmb = new ComboBox();
                cmb.DropDownStyle = ComboBoxStyle.DropDownList;
                cmb.Location = new Point(S(col == 0 ? 62 : 274), S(48 + row * 28));
                cmb.Width = S(150);
                string currentKey = config.TopActionAt(i);
                QuickAction[] all = QuickActions.All;
                int selected = 0;
                for (int a = 0; a < all.Length; a++)
                {
                    cmb.Items.Add(all[a]);
                    if (string.Equals(all[a].Key, currentKey, StringComparison.OrdinalIgnoreCase)) selected = a;
                }
                if (cmb.Items.Count > 0) cmb.SelectedIndex = selected;
                _cmbTopActions[i] = cmb;
                grpTop.Controls.Add(cmb);
            }
            UpdateTopActionControls();

            // ---- Response ----
            GroupBox grpResponse = MakeGroup("Touch response", 390, 114);

            int sensitivityValue = (int)Math.Round(config.Sensitivity * 100.0);
            _tbSensitivity = MakeTrackBar(20, 300, 5, 25, sensitivityValue, 26);
            _lblSensitivity = MakeValueLabel(26);
            _lblSensitivity.Text = (sensitivityValue / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "x";
            _tbSensitivity.ValueChanged += delegate
            {
                _lblSensitivity.Text = (_tbSensitivity.Value / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "x";
            };
            AddRow(grpResponse, "Sensitivity", 26, _tbSensitivity, _lblSensitivity);

            int edgeValue = (int)Math.Round(config.EdgeWidth * 100.0);
            _tbEdgeWidth = MakeTrackBar(5, 25, 1, 5, edgeValue, 54);
            _lblEdgeWidth = MakeValueLabel(54);
            _lblEdgeWidth.Text = edgeValue + "%";
            _tbEdgeWidth.ValueChanged += delegate
            {
                _lblEdgeWidth.Text = _tbEdgeWidth.Value + "%";
            };
            AddRow(grpResponse, "Edge width", 54, _tbEdgeWidth, _lblEdgeWidth);

            int activationValue = (int)Math.Round(config.ActivationDistance * 100.0);
            _tbActivation = MakeTrackBar(1, 8, 1, 2, activationValue, 82);
            _lblActivation = MakeValueLabel(82);
            _lblActivation.Text = activationValue + "%";
            _tbActivation.ValueChanged += delegate
            {
                _lblActivation.Text = _tbActivation.Value + "%";
            };
            AddRow(grpResponse, "Start distance", 82, _tbActivation, _lblActivation);

            // ---- On-screen display ----
            GroupBox grpOsd = MakeGroup("On-screen display", 512, 96);

            Label lblPosition = new Label();
            lblPosition.Text = "Position";
            lblPosition.AutoSize = true;
            lblPosition.BackColor = Color.White;
            lblPosition.Location = new Point(S(12), S(29));
            grpOsd.Controls.Add(lblPosition);

            _cmbPosition = new ComboBox();
            _cmbPosition.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbPosition.Items.Add("Bottom");
            _cmbPosition.Items.Add("Top");
            _cmbPosition.Location = new Point(S(110), S(24));
            _cmbPosition.Width = S(140);
            _cmbPosition.SelectedIndex = config.OsdAtTop ? 1 : 0;
            grpOsd.Controls.Add(_cmbPosition);

            Button btnPreview = new Button();
            btnPreview.Text = "Preview OSD";
            btnPreview.Location = new Point(S(340), S(22));
            btnPreview.Size = new Size(S(96), S(27));
            btnPreview.Click += delegate
            {
                try
                {
                    bool atTop = _cmbPosition.SelectedIndex == 1;
                    double value = _previewBrightness;
                    if (value < 0.0) value = 0.0;
                    if (value > 1.0) value = 1.0;
                    _osd.ShowPreview("Brightness", value, Color.FromArgb(255, 190, 60), atTop, SelectedOsdDurationMs);
                }
                catch (Exception ex)
                {
                    Log.Warn("SettingsForm preview failed: " + ex.Message);
                }
            };
            grpOsd.Controls.Add(btnPreview);

            int durationValue = SnapDuration(config.OsdDurationMs);
            _tbDuration = MakeTrackBar(400, 5000, 100, 500, durationValue, 62);
            _lblDuration = MakeValueLabel(62);
            _lblDuration.Text = FormatSeconds(durationValue);
            _tbDuration.ValueChanged += delegate
            {
                int snapped = SnapDuration(_tbDuration.Value);
                if (snapped != _tbDuration.Value)
                {
                    _tbDuration.Value = snapped;
                    return;
                }
                _lblDuration.Text = FormatSeconds(snapped);
            };
            AddRow(grpOsd, "Visible for", 62, _tbDuration, _lblDuration);

            // ---- Bottom buttons ----
            Button btnReset = new Button();
            btnReset.Text = "Reset defaults";
            btnReset.Location = new Point(S(16), S(624));
            btnReset.Size = new Size(S(132), S(28));
            btnReset.Click += delegate { ResetDefaults(); };
            Controls.Add(btnReset);

            Button btnOk = new Button();
            btnOk.Text = "Save";
            btnOk.Location = new Point(S(326), S(624));
            btnOk.Size = new Size(S(66), S(28));
            btnOk.DialogResult = DialogResult.OK;
            Controls.Add(btnOk);

            Button btnCancel = new Button();
            btnCancel.Text = "Cancel";
            btnCancel.Location = new Point(S(400), S(624));
            btnCancel.Size = new Size(S(64), S(28));
            btnCancel.DialogResult = DialogResult.Cancel;
            Controls.Add(btnCancel);

            AcceptButton = btnOk;
            CancelButton = btnCancel;
        }

        /// <summary>Value of the "Start with Windows" checkbox when the user saves.</summary>
        public bool StartWithWindows
        {
            get { return _chkAutoStart.Checked; }
        }

        private int SelectedOsdDurationMs
        {
            get { return SnapDuration(_tbDuration.Value); }
        }

        /// <summary>Copies the dialog values into the live config (does not save autostart).</summary>
        public void ApplyTo(AppConfig config)
        {
            if (config == null) return;
            config.Enabled = _chkEnabled.Checked;
            config.SwapSides = _chkSwap.Checked;
            config.InvertDirection = _chkInvert.Checked;
            config.PinCursor = _chkPin.Checked;
            config.AdaptiveFine = _chkAdaptive.Checked;
            config.MuteAtZero = _chkMuteZero.Checked;
            config.Sensitivity = _tbSensitivity.Value / 100.0;
            config.EdgeWidth = _tbEdgeWidth.Value / 100.0;
            config.ActivationDistance = _tbActivation.Value / 100.0;
            config.OsdAtTop = _cmbPosition.SelectedIndex == 1;
            config.OsdDurationMs = SelectedOsdDurationMs;
            config.TopActionsEnabled = _chkTopActions.Checked;
            for (int i = 0; i < _cmbTopActions.Length; i++)
            {
                QuickAction action = _cmbTopActions[i].SelectedItem as QuickAction;
                config.SetTopAction(i, action != null ? action.Key : QuickActions.None);
            }
        }

        private void UpdateTopActionControls()
        {
            bool on = _chkTopActions != null && _chkTopActions.Checked;
            for (int i = 0; i < _cmbTopActions.Length; i++)
            {
                if (_cmbTopActions[i] != null) _cmbTopActions[i].Enabled = on;
            }
        }

        private void SelectTopAction(int index, string key)
        {
            ComboBox cmb = _cmbTopActions[index];
            if (cmb == null) return;
            for (int a = 0; a < cmb.Items.Count; a++)
            {
                QuickAction action = cmb.Items[a] as QuickAction;
                if (action != null && string.Equals(action.Key, key, StringComparison.OrdinalIgnoreCase))
                {
                    cmb.SelectedIndex = a;
                    return;
                }
            }
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        private void ResetDefaults()
        {
            _chkEnabled.Checked = true;
            _chkSwap.Checked = false;
            _chkInvert.Checked = false;
            _chkPin.Checked = true;
            _chkAdaptive.Checked = true;
            _chkMuteZero.Checked = true;
            _tbSensitivity.Value = (int)Math.Round(DefaultSensitivity * 100.0);
            _tbEdgeWidth.Value = (int)Math.Round(DefaultEdgeWidth * 100.0);
            _tbActivation.Value = (int)Math.Round(DefaultActivationDistance * 100.0);
            _tbDuration.Value = DefaultOsdDurationMs;
            _cmbPosition.SelectedIndex = 0;
            _chkTopActions.Checked = true;
            SelectTopAction(0, QuickActions.MicMute);
            SelectTopAction(1, QuickActions.Screenshot);
            SelectTopAction(2, QuickActions.Copy);
            SelectTopAction(3, QuickActions.Paste);
            SelectTopAction(4, QuickActions.SelectAll);
            // "Start with Windows" is intentionally left as the user had it.
        }

        private int S(int logicalPixels)
        {
            return (int)Math.Round(logicalPixels * _scale);
        }

        private GroupBox MakeGroup(string text, int top, int height)
        {
            GroupBox group = new GroupBox();
            group.Text = text;
            group.Location = new Point(S(16), S(top));
            group.Size = new Size(S(448), S(height));
            group.BackColor = Color.White;
            Controls.Add(group);
            return group;
        }

        private CheckBox MakeCheck(string text, int topRelative)
        {
            CheckBox box = new CheckBox();
            box.Text = text;
            box.AutoSize = true;
            box.BackColor = Color.White;
            box.Location = new Point(S(12), S(topRelative));
            return box;
        }

        private TrackBar MakeTrackBar(int min, int max, int smallChange, int largeChange, int value, int rowRelative)
        {
            TrackBar bar = new TrackBar();
            bar.AutoSize = false;
            bar.TickStyle = TickStyle.None;
            bar.Minimum = min;
            bar.Maximum = max;
            bar.SmallChange = smallChange;
            bar.LargeChange = largeChange;
            bar.Location = new Point(S(110), S(rowRelative - 6));
            bar.Size = new Size(S(224), S(28));
            if (value < min) value = min;
            if (value > max) value = max;
            bar.Value = value;
            return bar;
        }

        private Label MakeValueLabel(int rowRelative)
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = Color.White;
            label.Location = new Point(S(340), S(rowRelative - 2));
            label.Size = new Size(S(96), S(20));
            label.TextAlign = ContentAlignment.MiddleRight;
            return label;
        }

        private void AddRow(GroupBox group, string caption, int rowRelative, TrackBar bar, Label valueLabel)
        {
            Label label = new Label();
            label.Text = caption;
            label.AutoSize = true;
            label.BackColor = Color.White;
            label.Location = new Point(S(12), S(rowRelative));
            group.Controls.Add(label);
            group.Controls.Add(bar);
            group.Controls.Add(valueLabel);
        }

        private static int SnapDuration(int ms)
        {
            return ((ms + 50) / 100) * 100;
        }

        private static string FormatSeconds(int ms)
        {
            return (ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s";
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _titleFont.Dispose(); } catch { }
                try { _subtitleFont.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
