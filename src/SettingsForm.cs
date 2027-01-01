using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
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
    ///
    /// Visual design: a cohesive light theme with a Windows-blue accent that echoes the
    /// on-screen display, white rounded section cards instead of dated group boxes, modern
    /// pill toggle switches, custom-drawn sliders, and a small product-specific touchpad
    /// diagram that reacts to the swap / enable / top-strip settings.
    /// </summary>
    internal sealed class SettingsForm : Form
    {
        private const float DefaultSensitivity = 1.0f;
        private const float DefaultEdgeWidth = 0.10f;
        private const float DefaultActivationDistance = 0.02f;
        private const float DefaultGestureZoneSize = 1.0f;
        private const int DefaultOsdDurationMs = 1300;

        private readonly float _scale;
        private readonly OsdForm _osd;
        private readonly double _previewBrightness;
        private readonly Font _titleFont;
        private readonly Font _subtitleFont;

        private CheckBox _chkEnabled;
        private CheckBox _chkSwap;
        private CheckBox _chkInvert;
        private CheckBox _chkPin;
        private CheckBox _chkAdaptive;
        private CheckBox _chkMuteZero;
        private CheckBox _chkAutoStart;
        private CheckBox _chkShowGestureOverlay;
        private CheckBox _chkTopActions;
        private readonly ComboBox[] _cmbTopActions = new ComboBox[5];

        private TrackBar _tbSensitivity;
        private TrackBar _tbEdgeWidth;
        private TrackBar _tbActivation;
        private TrackBar _tbGestureZoneSize;
        private TrackBar _tbDuration;
        private ComboBox _cmbPosition;

        private Label _lblSensitivity;
        private Label _lblEdgeWidth;
        private Label _lblActivation;
        private Label _lblGestureZoneSize;
        private Label _lblDuration;

        private Button _btnOk;
        private Button _btnCancel;

        private TouchpadPreview _preview;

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
            BackColor = UiTheme.WindowBackground;
            try
            {
                Icon icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (icon != null) Icon = icon;
            }
            catch (Exception) { }

            // Layout is 480 logical px wide and grows with content. On small or heavily scaled
            // screens the window is clamped to the working area and scrolls instead of running
            // off screen.
            const int desiredWidth = 480;
            int maxHeight = Screen.PrimaryScreen.WorkingArea.Height - S(48);
            if (maxHeight < S(320)) maxHeight = S(320);

            _titleFont = new Font("Segoe UI", 13f, FontStyle.Bold);
            _subtitleFont = new Font("Segoe UI", 8.5f);

            int y = S(10);

            // ---- Header ----
            y = BuildHeader(y);

            // ---- Touchpad diagram ----
            y = BuildPreview(y);

            // ---- Controls ----
            y = BuildControls(y, config);

            // ---- Top-strip actions ----
            y = BuildTopActions(y, config);

            // ---- Touch response + on-screen display ----
            y = BuildResponseAndOsd(y, config);

            // ---- Bottom buttons ----
            y = BuildFooter(y);

            // Re-sync the diagram now that every toggle exists, so the first paint reflects
            // the saved configuration instead of control defaults.
            SyncPreview();

            int desiredHeight = y + S(10); // y is already in device pixels
            if (desiredHeight > maxHeight)
            {
                AutoScroll = true;
                AutoScrollMinSize = new Size(S(desiredWidth), desiredHeight);
                ClientSize = new Size(S(desiredWidth) + SystemInformation.VerticalScrollBarWidth, maxHeight);
            }
            else
            {
                ClientSize = new Size(S(desiredWidth), desiredHeight);
            }

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;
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
            config.GestureZoneSize = _tbGestureZoneSize.Value / 100.0;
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
            if (_preview != null)
            {
                _preview.TopActionsEnabled = on;
                _preview.Invalidate();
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
            // No confirmation dialog - keeps test harness working and matches user expectation
            // of immediate reset (the Cancel button exists for accidental clicks)
            _chkEnabled.Checked = true;
            _chkSwap.Checked = false;
            _chkInvert.Checked = false;
            _chkPin.Checked = true;
            _chkAdaptive.Checked = true;
            _chkMuteZero.Checked = true;
            _chkShowGestureOverlay.Checked = false; // Default off
            _tbSensitivity.Value = (int)Math.Round(DefaultSensitivity * 100.0);
            _tbEdgeWidth.Value = (int)Math.Round(DefaultEdgeWidth * 100.0);
            _tbActivation.Value = (int)Math.Round(DefaultActivationDistance * 100.0);
            _tbGestureZoneSize.Value = (int)Math.Round(DefaultGestureZoneSize * 100.0);
            _tbDuration.Value = DefaultOsdDurationMs;
            _cmbPosition.SelectedIndex = 0;
            _chkTopActions.Checked = true;
            SelectTopAction(0, QuickActions.MicMute);
            SelectTopAction(1, QuickActions.Screenshot);
            SelectTopAction(2, QuickActions.Copy);
            SelectTopAction(3, QuickActions.Paste);
            SelectTopAction(4, QuickActions.SelectAll);
            // "Start with Windows" is intentionally left as the user had it.
            SyncPreview();
        }

        private void OnTopActionComboChanged(ComboBox cmb, int slotIndex)
        {
            if (cmb.SelectedItem is RecordKeysItem)
            {
                // Show key recording dialog
                string recorded = KeyRecorderDialog.Show(this);
                if (!string.IsNullOrEmpty(recorded))
                {
                    string customKey = QuickActions.MakeCustomKey(recorded);
                    cmb.Items.RemoveAt(cmb.Items.Count - 1); // Remove "Record keys..."
                    cmb.Items.Add(new QuickAction(customKey, "Custom: " + recorded, "\uE773")); // Keyboard glyph
                    cmb.SelectedIndex = cmb.Items.Count - 1;
                }
                else
                {
                    // User cancelled - revert to first item
                    if (cmb.Items.Count > 1) cmb.SelectedIndex = 0;
                }
            }
        }

        // Simple item to represent "Record keys..." in the combo box
        private sealed class RecordKeysItem
        {
            public override string ToString() { return "Record keys..."; }
        }

        private int S(int logicalPixels)
        {
            return (int)Math.Round(logicalPixels * _scale);
        }

        // ---- Section builders -------------------------------------------------------------

        private int BuildHeader(int y)
        {
            BrandTile tile = new BrandTile();
            tile.SetScale(_scale);
            tile.Location = new Point(S(16), y);
            tile.Size = new Size(S(38), S(38));
            Controls.Add(tile);

            Label title = new Label();
            title.Text = "SideSlide";
            title.Font = _titleFont;
            title.ForeColor = UiTheme.Heading;
            title.AutoSize = true;
            title.BackColor = UiTheme.WindowBackground;
            title.Location = new Point(S(62), y - S(2));
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "Touchpad edge sliders and a quick-action picker. Changes apply on Save.";
            subtitle.Font = _subtitleFont;
            subtitle.ForeColor = UiTheme.Muted;
            subtitle.AutoSize = true;
            subtitle.BackColor = UiTheme.WindowBackground;
            subtitle.Location = new Point(S(63), y + S(24));
            Controls.Add(subtitle);

            return y + S(44);
        }

        private int BuildPreview(int y)
        {
            CardPanel card = MakeCard("Your touchpad", y, 96);
            _preview = new TouchpadPreview();
            _preview.SetScale(_scale);
            _preview.Location = new Point(S(12), S(24));
            _preview.Size = new Size(S(424), S(68));
            card.Controls.Add(_preview);
            return y + S(96) + S(4);
        }

        private int BuildControls(int y, AppConfig config)
        {
            CardPanel card = MakeCard("Controls", y, 190);

            _chkEnabled = MakeToggle("Enable edge sliders", S(26));
            _chkSwap = MakeToggle("Swap sides (left = volume, right = brightness)", S(46));
            _chkInvert = MakeToggle("Invert slide direction", S(66));
            _chkPin = MakeToggle("Pin cursor while sliding", S(86));
            _chkAdaptive = MakeToggle("Adaptive fine control (slow slides give finer steps)", S(106));
            _chkMuteZero = MakeToggle("Mute audio when volume reaches 0%", S(126));
            _chkAutoStart = MakeToggle("Start with Windows (sign-in)", S(146));
            _chkShowGestureOverlay = MakeToggle("Show gesture zones on screen", S(166));

            _chkEnabled.Checked = config.Enabled;
            _chkSwap.Checked = config.SwapSides;
            _chkInvert.Checked = config.InvertDirection;
            _chkPin.Checked = config.PinCursor;
            _chkAdaptive.Checked = config.AdaptiveFine;
            _chkMuteZero.Checked = config.MuteAtZero;
            try { _chkAutoStart.Checked = AutoStart.IsEnabled(); }
            catch (Exception) { _chkAutoStart.Checked = false; }
            _chkShowGestureOverlay.Checked = config.ShowGestureOverlay;

            _chkEnabled.CheckedChanged += delegate { SyncPreview(); };
            _chkSwap.CheckedChanged += delegate { SyncPreview(); };

            card.Controls.Add(_chkEnabled);
            card.Controls.Add(_chkSwap);
            card.Controls.Add(_chkInvert);
            card.Controls.Add(_chkPin);
            card.Controls.Add(_chkAdaptive);
            card.Controls.Add(_chkMuteZero);
            card.Controls.Add(_chkAutoStart);
            card.Controls.Add(_chkShowGestureOverlay);

            return y + S(190) + S(4);
        }

        private int BuildTopActions(int y, AppConfig config)
        {
            CardPanel card = MakeCard("Top-strip actions", y, 126);

            _chkTopActions = MakeToggle("Enable top-strip action picker (swipe left/right along the top)", S(26));
            _chkTopActions.Checked = config.TopActionsEnabled;
            _chkTopActions.CheckedChanged += delegate { UpdateTopActionControls(); };
            card.Controls.Add(_chkTopActions);

            for (int i = 0; i < _cmbTopActions.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;

                Label lblSlot = new Label();
                lblSlot.Text = "Slot " + (i + 1).ToString(CultureInfo.InvariantCulture);
                lblSlot.AutoSize = true;
                lblSlot.BackColor = UiTheme.CardBackground;
                lblSlot.ForeColor = UiTheme.Body;
                lblSlot.Location = new Point(S(col == 0 ? 14 : 226), S(58 + row * 24));
                card.Controls.Add(lblSlot);

                ComboBox cmb = new ComboBox();
                cmb.DropDownStyle = ComboBoxStyle.DropDownList;
                cmb.BackColor = UiTheme.CardBackground;
                cmb.Location = new Point(S(col == 0 ? 62 : 274), S(54 + row * 24));
                cmb.Width = S(150);
                cmb.Height = S(24);
                string currentKey = config.TopActionAt(i);
                QuickAction[] all = QuickActions.All;
                int selected = 0;
                for (int a = 0; a < all.Length; a++)
                {
                    cmb.Items.Add(all[a]);
                    if (string.Equals(all[a].Key, currentKey, StringComparison.OrdinalIgnoreCase)) selected = a;
                }
                // Add "Record keys..." option at the end
                cmb.Items.Add(new RecordKeysItem());
                if (cmb.Items.Count > 0) cmb.SelectedIndex = selected;
                _cmbTopActions[i] = cmb;
                cmb.SelectedIndexChanged += delegate { OnTopActionComboChanged(cmb, i); };
                card.Controls.Add(cmb);
            }
            UpdateTopActionControls();

            return y + S(126) + S(4);
        }

        private int BuildResponseAndOsd(int y, AppConfig config)
        {
            CardPanel card = MakeCard("Touch response and on-screen display", y, 172);

            int sensitivityValue = (int)Math.Round(config.Sensitivity * 100.0);
            _tbSensitivity = MakeTrackBar(20, 300, 5, 25, sensitivityValue);
            _lblSensitivity = MakeValueLabel();
            _lblSensitivity.Text = (sensitivityValue / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "x";
            _tbSensitivity.ValueChanged += delegate
            {
                _lblSensitivity.Text = (_tbSensitivity.Value / 100.0).ToString("0.00", CultureInfo.InvariantCulture) + "x";
            };
            AddRow(card, "Sensitivity", S(26), _tbSensitivity, _lblSensitivity);

            int edgeValue = (int)Math.Round(config.EdgeWidth * 100.0);
            _tbEdgeWidth = MakeTrackBar(5, 25, 1, 5, edgeValue);
            _lblEdgeWidth = MakeValueLabel();
            _lblEdgeWidth.Text = edgeValue + "%";
            _tbEdgeWidth.ValueChanged += delegate
            {
                _lblEdgeWidth.Text = _tbEdgeWidth.Value + "%";
            };
            AddRow(card, "Edge width", S(48), _tbEdgeWidth, _lblEdgeWidth);

            int activationValue = (int)Math.Round(config.ActivationDistance * 100.0);
            _tbActivation = MakeTrackBar(1, 8, 1, 2, activationValue);
            _lblActivation = MakeValueLabel();
            _lblActivation.Text = activationValue + "%";
            _tbActivation.ValueChanged += delegate
            {
                _lblActivation.Text = _tbActivation.Value + "%";
            };
            AddRow(card, "Start distance", S(70), _tbActivation, _lblActivation);

            int zoneSizeValue = (int)Math.Round(config.GestureZoneSize * 100.0);
            _tbGestureZoneSize = MakeTrackBar(50, 200, 5, 10, zoneSizeValue);
            _lblGestureZoneSize = MakeValueLabel();
            _lblGestureZoneSize.Text = zoneSizeValue + "%";
            _tbGestureZoneSize.ValueChanged += delegate
            {
                _lblGestureZoneSize.Text = _tbGestureZoneSize.Value + "%";
            };
            AddRow(card, "Gesture zone size", S(92), _tbGestureZoneSize, _lblGestureZoneSize);

            Label lblPosition = new Label();
            lblPosition.Text = "Position";
            lblPosition.AutoSize = true;
            lblPosition.BackColor = UiTheme.CardBackground;
            lblPosition.ForeColor = UiTheme.Body;
            lblPosition.Location = new Point(S(14), S(120));
            card.Controls.Add(lblPosition);

            _cmbPosition = new ComboBox();
            _cmbPosition.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbPosition.BackColor = UiTheme.CardBackground;
            _cmbPosition.Items.Add("Bottom");
            _cmbPosition.Items.Add("Top");
            _cmbPosition.Location = new Point(S(110), S(114));
            _cmbPosition.Width = S(140);
            _cmbPosition.Height = S(24);
            _cmbPosition.SelectedIndex = config.OsdAtTop ? 1 : 0;
            card.Controls.Add(_cmbPosition);

            Button btnPreview = new Button();
            btnPreview.Text = "Preview OSD";
            btnPreview.FlatStyle = FlatStyle.Flat;
            btnPreview.FlatAppearance.BorderColor = UiTheme.CardBorder;
            btnPreview.FlatAppearance.BorderSize = 1;
            btnPreview.BackColor = UiTheme.CardBackground;
            btnPreview.ForeColor = UiTheme.Body;
            btnPreview.Location = new Point(S(340), S(114));
            btnPreview.Size = new Size(S(96), S(26));
            MakeRound(btnPreview, 6);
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
            card.Controls.Add(btnPreview);

            int durationValue = SnapDuration(config.OsdDurationMs);
            _tbDuration = MakeTrackBar(400, 5000, 100, 500, durationValue);
            _lblDuration = MakeValueLabel();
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
            AddRow(card, "Visible for", S(144), _tbDuration, _lblDuration);

            return y + S(172) + S(4);
        }

        private int BuildFooter(int y)
        {
            Button btnReset = new Button();
            btnReset.Text = "Reset defaults";
            btnReset.FlatStyle = FlatStyle.Flat;
            btnReset.FlatAppearance.BorderColor = UiTheme.CardBorder;
            btnReset.FlatAppearance.BorderSize = 1;
            btnReset.BackColor = UiTheme.CardBackground;
            btnReset.ForeColor = UiTheme.Body;
            btnReset.Location = new Point(S(16), y);
            btnReset.Size = new Size(S(132), S(28));
            MakeRound(btnReset, 6);
            btnReset.Click += delegate { ResetDefaults(); };
            Controls.Add(btnReset);

            _btnOk = new Button();
            _btnOk.Text = "Save";
            _btnOk.FlatStyle = FlatStyle.Flat;
            _btnOk.FlatAppearance.BorderColor = UiTheme.Accent;
            _btnOk.FlatAppearance.BorderSize = 1;
            _btnOk.BackColor = UiTheme.Accent;
            _btnOk.ForeColor = Color.White;
            _btnOk.Location = new Point(S(326), y);
            _btnOk.Size = new Size(S(66), S(28));
            MakeRound(_btnOk, 6);
            _btnOk.DialogResult = DialogResult.OK;
            Controls.Add(_btnOk);

            _btnCancel = new Button();
            _btnCancel.Text = "Cancel";
            _btnCancel.FlatStyle = FlatStyle.Flat;
            _btnCancel.FlatAppearance.BorderColor = UiTheme.CardBorder;
            _btnCancel.FlatAppearance.BorderSize = 1;
            _btnCancel.BackColor = UiTheme.CardBackground;
            _btnCancel.ForeColor = UiTheme.Body;
            _btnCancel.Location = new Point(S(400), y);
            _btnCancel.Size = new Size(S(64), S(28));
            MakeRound(_btnCancel, 6);
            _btnCancel.DialogResult = DialogResult.Cancel;
            Controls.Add(_btnCancel);

            return y + S(28);
        }

        private void SyncPreview()
        {
            if (_preview == null) return;
            _preview.SwapSides = _chkSwap != null && _chkSwap.Checked;
            _preview.EdgeSlidersEnabled = _chkEnabled != null && _chkEnabled.Checked;
            _preview.Invalidate();
        }

        // ---- Control factory helpers ------------------------------------------------------

        private CardPanel MakeCard(string title, int top, int height)
        {
            CardPanel card = new CardPanel();
            card.SetScale(_scale);
            card.Title = title;
            card.Location = new Point(S(16), top);
            card.Size = new Size(S(448), S(height) + S(4)); // +4 logical for the drop shadow
            Controls.Add(card);
            return card;
        }

        /// <summary>Gives a flat button rounded corners so it reads as a modern chip.</summary>
        private void MakeRound(Button b, int radiusLogical)
        {
            b.Region = new Region(CardPanel.RoundedRect(
                new Rectangle(0, 0, b.Width - 1, b.Height - 1), (int)(radiusLogical * _scale)));
        }

        private CheckBox MakeToggle(string text, int top)
        {
            ToggleCheckBox box = new ToggleCheckBox();
            box.SetScale(_scale);
            box.Text = text;
            box.BackColor = UiTheme.CardBackground;
            box.ForeColor = UiTheme.Body;
            box.Location = new Point(S(14), top);
            box.Size = new Size(S(420), S(20));
            return box;
        }

        private TrackBar MakeTrackBar(int min, int max, int smallChange, int largeChange, int value)
        {
            SliderTrackBar bar = new SliderTrackBar();
            bar.SetScale(_scale);
            bar.AutoSize = false;
            bar.TickStyle = TickStyle.None;
            bar.Minimum = min;
            bar.Maximum = max;
            bar.SmallChange = smallChange;
            bar.LargeChange = largeChange;
            bar.BackColor = UiTheme.CardBackground;
            bar.Size = new Size(S(224), S(22));
            if (value < min) value = min;
            if (value > max) value = max;
            bar.Value = value;
            return bar;
        }

        private Label MakeValueLabel()
        {
            Label label = new Label();
            label.AutoSize = false;
            label.BackColor = UiTheme.CardBackground;
            label.ForeColor = UiTheme.Body;
            label.Size = new Size(S(96), S(20));
            label.TextAlign = ContentAlignment.MiddleRight;
            return label;
        }

        private void AddRow(CardPanel group, string caption, int rowTop, TrackBar bar, Label valueLabel)
        {
            Label label = new Label();
            label.Text = caption;
            label.AutoSize = true;
            label.BackColor = UiTheme.CardBackground;
            label.ForeColor = UiTheme.Body;
            label.Location = new Point(S(14), rowTop + S(2));
            group.Controls.Add(label);
            bar.Location = new Point(S(110), rowTop);
            group.Controls.Add(bar);
            valueLabel.Location = new Point(S(340), rowTop + S(2));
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

    /// <summary>Shared colours for the settings window, echoing the on-screen display accent.</summary>
    internal static class UiTheme
    {
        internal static readonly Color WindowBackground = Color.FromArgb(246, 248, 250);
        internal static readonly Color CardBackground = Color.White;
        internal static readonly Color CardBorder = Color.FromArgb(227, 232, 238);
        internal static readonly Color Heading = Color.FromArgb(27, 42, 56);
        internal static readonly Color Body = Color.FromArgb(51, 65, 79);
        internal static readonly Color Muted = Color.FromArgb(107, 122, 137);
        internal static readonly Color Midnight = Color.FromArgb(11, 20, 36);
        internal static readonly Color DeepSlate = Color.FromArgb(20, 36, 63);
        internal static readonly Color Sunbeam = Color.FromArgb(255, 190, 60);
        internal static readonly Color Cyan = Color.FromArgb(76, 194, 255);
        internal static readonly Color Azure = Color.FromArgb(46, 155, 255);
        internal static readonly Color BrandBlue = Color.FromArgb(15, 108, 189);
        internal static readonly Color Accent = BrandBlue;
        internal static readonly Color TrackBackground = Color.FromArgb(216, 223, 231);
        internal static readonly Color SwitchOff = Color.FromArgb(199, 208, 218);
    }

    /// <summary>A white rounded card with a small heading, used to group related settings.</summary>
    internal sealed class CardPanel : Panel
    {
        private float _scale = 1f;
        public string Title { get; set; }

        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.CardBackground;
        }

        public void SetScale(float scale) { _scale = scale; UpdateRegion(); Invalidate(); }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            if (Width <= 0 || Height <= 0) return;
            Region old = Region;
            using (GraphicsPath path = RoundedRect(new Rectangle(0, 0, Width, Height), (int)(8 * _scale)))
            {
                Region = new Region(path);
            }
            if (old != null) old.Dispose();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = (int)(8 * _scale);
            int shadowPad = (int)(4 * _scale);
            Rectangle visual = new Rectangle(0, 0, Width - 1, Height - 1 - shadowPad);

            // Soft drop shadow: two offset passes give a gentle falloff under the card.
            using (SolidBrush sh = new SolidBrush(Color.FromArgb(12, 0, 0, 0)))
            {
                Rectangle s1 = new Rectangle(visual.X, visual.Y + (int)(1.5 * _scale), visual.Width, visual.Height);
                using (GraphicsPath p1 = RoundedRect(s1, radius)) g.FillPath(sh, p1);
                Rectangle s2 = new Rectangle(visual.X, visual.Y + (int)(3 * _scale), visual.Width, visual.Height);
                using (GraphicsPath p2 = RoundedRect(s2, radius)) g.FillPath(sh, p2);
            }

            using (GraphicsPath path = RoundedRect(visual, radius))
            using (SolidBrush fill = new SolidBrush(UiTheme.CardBackground))
            using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
            if (!string.IsNullOrEmpty(Title))
            {
                using (Font f = new Font("Segoe UI", 9.5f, FontStyle.Bold))
                using (SolidBrush brush = new SolidBrush(UiTheme.Heading))
                {
                    g.DrawString(Title, f, brush, (int)(14 * _scale), (int)(8 * _scale));
                }
            }
        }

        internal static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    /// <summary>A CheckBox drawn as a modern pill toggle switch with a text label.</summary>
    internal sealed class ToggleCheckBox : CheckBox
    {
        private float _scale = 1f;

        public ToggleCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetScale(float scale) { _scale = scale; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush bg = new SolidBrush(BackColor))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            int sw = (int)(34 * _scale);
            int sh = (int)(18 * _scale);
            int sy = (Height - sh) / 2;
            Rectangle track = new Rectangle(0, sy, sw, sh);
            int radius = sh / 2;

            Color trackColor = Checked ? UiTheme.Accent : UiTheme.SwitchOff;
            using (GraphicsPath tp = CardPanel.RoundedRect(track, radius))
            using (SolidBrush tb = new SolidBrush(trackColor))
            {
                g.FillPath(tb, tp);
            }
            // A thin ring keeps the "off" pill readable against the white card.
            if (!Checked)
            {
                using (Pen ring = new Pen(Color.FromArgb(176, 186, 197), 1f))
                using (GraphicsPath rp = CardPanel.RoundedRect(track, radius))
                {
                    g.DrawPath(ring, rp);
                }
            }

            // Thumb.
            int thumb = sh - (int)(4 * _scale);
            int pad = (sh - thumb) / 2;
            int tx = Checked ? track.Right - thumb - pad : pad;
            Rectangle thumbRect = new Rectangle(tx, sy + pad, thumb, thumb);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(40, 0, 0, 0)))
            using (SolidBrush wb = new SolidBrush(Color.White))
            {
                Rectangle shRect = thumbRect; shRect.Y += (int)(1 * _scale);
                g.FillEllipse(shadow, shRect);
                g.FillEllipse(wb, thumbRect);
            }

            // Focus ring for keyboard accessibility.
            if (Focused)
            {
                using (Pen fp = new Pen(UiTheme.Accent, 1f))
                {
                    g.DrawRectangle(fp, new Rectangle(-2, sy - 2, sw + 4, sh + 4));
                }
            }

            // Label.
            if (!string.IsNullOrEmpty(Text))
            {
                TextRenderer.DrawText(g, Text, Font,
                    new Rectangle(sw + (int)(10 * _scale), 0, Width - sw, Height),
                    UiTheme.Body, TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>A TrackBar drawn as a slim accent slider with a round thumb.</summary>
    internal sealed class SliderTrackBar : TrackBar
    {
        private float _scale = 1f;

        public SliderTrackBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public void SetScale(float scale) { _scale = scale; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (SolidBrush bg = new SolidBrush(BackColor))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            int trackH = (int)(4 * _scale);
            int cy = Height / 2;
            Rectangle track = new Rectangle(0, cy - trackH / 2, Width, trackH);
            int radius = trackH / 2;

            using (GraphicsPath tp = CardPanel.RoundedRect(track, radius))
            using (SolidBrush tb = new SolidBrush(UiTheme.TrackBackground))
            {
                g.FillPath(tb, tp);
            }

            int range = Maximum - Minimum;
            double frac = range <= 0 ? 0 : (double)(Value - Minimum) / range;
            int fillW = (int)(Width * frac);
            if (fillW > 0)
            {
                Rectangle fill = new Rectangle(0, cy - trackH / 2, fillW, trackH);
                using (GraphicsPath fp = CardPanel.RoundedRect(fill, radius))
                using (SolidBrush fb = new SolidBrush(UiTheme.Accent))
                {
                    g.FillPath(fb, fp);
                }
            }

            // Thumb.
            int thumb = (int)(16 * _scale);
            int tx = (int)(frac * (Width - thumb));
            Rectangle tr = new Rectangle(tx, cy - thumb / 2, thumb, thumb);
            using (SolidBrush shadow = new SolidBrush(Color.FromArgb(45, 0, 0, 0)))
            using (SolidBrush ab = new SolidBrush(UiTheme.Accent))
            using (SolidBrush wb = new SolidBrush(Color.White))
            {
                Rectangle shRect = tr; shRect.Y += (int)(1 * _scale);
                g.FillEllipse(shadow, shRect);
                g.FillEllipse(ab, tr);
                int ring = (int)(3 * _scale);
                g.FillEllipse(wb, new Rectangle(tr.X + ring, tr.Y + ring, thumb - ring * 2, thumb - ring * 2));
            }

            if (Focused)
            {
                using (Pen fp = new Pen(UiTheme.Accent, 1f))
                {
                    g.DrawRectangle(fp, new Rectangle(tx - 2, cy - thumb / 2 - 2, thumb + 4, thumb + 4));
                }
            }
        }
    }

    /// <summary>A small product-specific diagram of the touchpad showing the gesture zones.</summary>
    internal sealed class TouchpadPreview : Panel
    {
        private float _scale = 1f;
        public bool SwapSides { get; set; }
        public bool TopActionsEnabled { get; set; }
        public bool EdgeSlidersEnabled { get; set; }

        public TouchpadPreview()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.CardBackground;
            TopActionsEnabled = true;
            EdgeSlidersEnabled = true;
        }

        public void SetScale(float scale) { _scale = scale; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            using (SolidBrush bg = new SolidBrush(BackColor))
            {
                g.FillRectangle(bg, ClientRectangle);
            }

            int padW = (int)(300 * _scale);
            int padH = (int)(40 * _scale);
            int padX = (Width - padW) / 2;
            int padY = (int)(14 * _scale);
            Rectangle pad = new Rectangle(padX, padY, padW, padH);
            int radius = (int)(8 * _scale);

            // Pad body.
            using (GraphicsPath pp = CardPanel.RoundedRect(pad, radius))
            using (SolidBrush fill = new SolidBrush(Color.FromArgb(248, 250, 252)))
            using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
            {
                g.FillPath(fill, pp);
                g.DrawPath(pen, pp);
            }

            int edgeW = (int)(18 * _scale);
            int stripH = (int)(10 * _scale);
            Color onColor = UiTheme.Accent;
            Color offColor = UiTheme.TrackBackground;

            // Top strip (action picker).
            Rectangle top = new Rectangle(pad.X + radius, pad.Y + (int)(3 * _scale),
                pad.Width - radius * 2, stripH);
            using (SolidBrush b = new SolidBrush(TopActionsEnabled ? onColor : offColor))
            using (GraphicsPath tp = CardPanel.RoundedRect(top, stripH / 2))
            {
                g.FillPath(b, tp);
            }

            // Left / right edge sliders.
            Rectangle left = new Rectangle(pad.X + (int)(3 * _scale), pad.Y + stripH + (int)(5 * _scale),
                edgeW, pad.Height - stripH - (int)(8 * _scale));
            Rectangle right = new Rectangle(pad.Right - edgeW - (int)(3 * _scale), pad.Y + stripH + (int)(5 * _scale),
                edgeW, pad.Height - stripH - (int)(8 * _scale));
            using (SolidBrush b = new SolidBrush(EdgeSlidersEnabled ? onColor : offColor))
            {
                g.FillRectangle(b, left);
                g.FillRectangle(b, right);
            }

            // Zone captions.
            using (Font f = new Font("Segoe UI", 7.5f))
            {
                string leftLabel = SwapSides ? "Volume" : "Brightness";
                string rightLabel = SwapSides ? "Brightness" : "Volume";
                TextRenderer.DrawText(g, "Quick actions", f,
                    new Rectangle(pad.X, 0, pad.Width, (int)(12 * _scale)),
                    UiTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, leftLabel, f,
                    new Rectangle(pad.X - (int)(20 * _scale), pad.Bottom + (int)(2 * _scale), (int)(80 * _scale), (int)(12 * _scale)),
                    UiTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, rightLabel, f,
                    new Rectangle(pad.Right - (int)(60 * _scale), pad.Bottom + (int)(2 * _scale), (int)(80 * _scale), (int)(12 * _scale)),
                    UiTheme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
            }
        }
    }

    /// <summary>
    /// The SideSlide brand mark: a touchpad seen from above. Deep-slate tile,
    /// amber brightness rail on the left, cyan volume rail on the right, white
    /// knobs, and the five-dot action strip along the top. Mirrors
    /// assets/brand/logo-mark.svg (see docs/BRAND.md).
    /// </summary>
    internal sealed class BrandTile : Panel
    {
        private float _scale = 1f;

        public BrandTile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.WindowBackground;
        }

        public void SetScale(float scale) { _scale = scale; Invalidate(); }

        private static void FillRounded(Graphics g, Brush brush, float x, float y, float w, float h, float radius)
        {
            float d = radius * 2f;
            using (GraphicsPath path = new GraphicsPath())
            {
                path.AddArc(x, y, d, d, 180f, 90f);
                path.AddArc(x + w - d, y, d, d, 270f, 90f);
                path.AddArc(x + w - d, y + h - d, d, d, 0f, 90f);
                path.AddArc(x, y + h - d, d, d, 90f, 90f);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // Design in a 38-unit square and scale to the real control size.
            float k = Width / 38f;
            if (k <= 0f) return;
            g.ScaleTransform(k, k);

            using (GraphicsPath tile = CardPanel.RoundedRect(new Rectangle(0, 0, 37, 37), 8))
            using (LinearGradientBrush fill = new LinearGradientBrush(new Rectangle(0, 0, 38, 38),
                UiTheme.DeepSlate, UiTheme.Midnight, 125f))
            {
                g.FillPath(fill, tile);
            }

            using (SolidBrush amberTrack = new SolidBrush(Color.FromArgb(72, 255, 190, 60)))
            using (SolidBrush cyanTrack = new SolidBrush(Color.FromArgb(64, 76, 194, 255)))
            using (SolidBrush amberFill = new SolidBrush(UiTheme.Sunbeam))
            using (SolidBrush cyanFill = new SolidBrush(UiTheme.Cyan))
            using (SolidBrush knob = new SolidBrush(Color.FromArgb(248, 250, 253)))
            using (SolidBrush paleDot = new SolidBrush(Color.FromArgb(232, 241, 255)))
            using (SolidBrush cyanDot = new SolidBrush(Color.FromArgb(108, 212, 255)))
            {
                // Tracks (dim) and active fills from each knob down.
                FillRounded(g, amberTrack, 8.09f, 10.09f, 3.86f, 20.49f, 1.93f);
                FillRounded(g, cyanTrack, 26.05f, 10.09f, 3.86f, 20.49f, 1.93f);
                FillRounded(g, amberFill, 8.09f, 17.14f, 3.86f, 13.44f, 1.93f);
                FillRounded(g, cyanFill, 26.05f, 22.27f, 3.86f, 8.31f, 1.93f);

                // White knobs — where your finger meets the surface.
                FillRounded(g, knob, 6.97f, 15.58f, 6.09f, 3.12f, 1.56f);
                FillRounded(g, knob, 24.93f, 20.71f, 6.09f, 3.12f, 1.56f);

                // Five-dot top action strip; the second dot is the active slot.
                float[] centers = new float[] { 13.4f, 16.2f, 19.0f, 21.8f, 24.6f };
                for (int i = 0; i < centers.Length; i++)
                {
                    g.FillEllipse(i == 1 ? cyanDot : paleDot, centers[i] - 0.8f, 6.6f, 1.6f, 1.6f);
                }
            }
        }
    }

    // ========================================================================
    // KeyRecorderDialog - Small dialog to record a key chord
    // ========================================================================
    internal sealed class KeyRecorderDialog : Form
    {
        private Label _instructionLabel;
        private Label _currentKeysLabel;
        private Button _btnOk;
        private Button _btnCancel;
        private Button _btnClear;
        private List<Keys> _pressedKeys = new List<Keys>();
        private Timer _resetTimer;

        public static string Show(IWin32Window owner)
        {
            using (KeyRecorderDialog dlg = new KeyRecorderDialog())
            {
                if (dlg.ShowDialog(owner) == DialogResult.OK)
                {
                    return dlg.GetKeyString();
                }
                return null;
            }
        }

        public KeyRecorderDialog()
        {
            Text = "Record Keys";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(360, 180);
            BackColor = UiTheme.WindowBackground;
            KeyPreview = true;

            _instructionLabel = new Label();
            _instructionLabel.Text = "Press the key combination you want to assign.\nESC to cancel, Backspace to clear.";
            _instructionLabel.AutoSize = true;
            _instructionLabel.Location = new Point(16, 16);
            _instructionLabel.MaximumSize = new Size(328, 0);
            _instructionLabel.ForeColor = UiTheme.Body;
            Controls.Add(_instructionLabel);

            _currentKeysLabel = new Label();
            _currentKeysLabel.Text = "(none)";
            _currentKeysLabel.AutoSize = true;
            _currentKeysLabel.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            _currentKeysLabel.Location = new Point(16, 64);
            _currentKeysLabel.ForeColor = UiTheme.Accent;
            Controls.Add(_currentKeysLabel);

            _btnClear = new Button();
            _btnClear.Text = "Clear";
            _btnClear.Location = new Point(16, 112);
            _btnClear.Size = new Size(80, 32);
            _btnClear.FlatStyle = FlatStyle.Flat;
            _btnClear.FlatAppearance.BorderColor = UiTheme.CardBorder;
            _btnClear.BackColor = UiTheme.CardBackground;
            _btnClear.ForeColor = UiTheme.Body;
            _btnClear.Click += delegate { ClearKeys(); };
            Controls.Add(_btnClear);

            _btnCancel = new Button();
            _btnCancel.Text = "Cancel";
            _btnCancel.DialogResult = DialogResult.Cancel;
            _btnCancel.Location = new Point(184, 112);
            _btnCancel.Size = new Size(80, 32);
            _btnCancel.FlatStyle = FlatStyle.Flat;
            _btnCancel.FlatAppearance.BorderColor = UiTheme.CardBorder;
            _btnCancel.BackColor = UiTheme.CardBackground;
            _btnCancel.ForeColor = UiTheme.Body;
            Controls.Add(_btnCancel);

            _btnOk = new Button();
            _btnOk.Text = "OK";
            _btnOk.DialogResult = DialogResult.OK;
            _btnOk.Enabled = false;
            _btnOk.Location = new Point(272, 112);
            _btnOk.Size = new Size(72, 32);
            _btnOk.FlatStyle = FlatStyle.Flat;
            _btnOk.FlatAppearance.BorderColor = UiTheme.Accent;
            _btnOk.BackColor = UiTheme.Accent;
            _btnOk.ForeColor = Color.White;
            Controls.Add(_btnOk);

            AcceptButton = _btnOk;
            CancelButton = _btnCancel;

            _resetTimer = new Timer();
            _resetTimer.Interval = 1500;
            _resetTimer.Tick += delegate
            {
                _resetTimer.Stop();
                if (_pressedKeys.Count > 0)
                {
                    // Auto-accept after pause
                    DialogResult = DialogResult.OK;
                    Close();
                }
            };
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            Keys key = e.KeyCode;

            // Ignore modifier-only presses
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin)
            {
                if (!_pressedKeys.Contains(key)) _pressedKeys.Add(key);
                UpdateDisplay();
                return;
            }

            // ESC cancels
            if (key == Keys.Escape)
            {
                DialogResult = DialogResult.Cancel;
                Close();
                return;
            }

            // Backspace clears
            if (key == Keys.Back)
            {
                ClearKeys();
                return;
            }

            // Add the key
            if (!_pressedKeys.Contains(key)) _pressedKeys.Add(key);
            UpdateDisplay();

            // Reset timer for auto-accept
            _resetTimer.Stop();
            _resetTimer.Start();
        }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            base.OnKeyUp(e);
            // Don't remove modifiers on key up - wait for timer or explicit clear
        }

        private void ClearKeys()
        {
            _pressedKeys.Clear();
            UpdateDisplay();
            _resetTimer.Stop();
        }

        private void UpdateDisplay()
        {
            if (_pressedKeys.Count == 0)
            {
                _currentKeysLabel.Text = "(none)";
                _btnOk.Enabled = false;
            }
            else
            {
                _currentKeysLabel.Text = GetKeyString();
                _btnOk.Enabled = true;
            }
        }

        public string GetKeyString()
        {
            if (_pressedKeys.Count == 0) return "";

            // Separate modifiers and main key
            List<string> parts = new List<string>();
            Keys mainKey = Keys.None;

            foreach (Keys k in _pressedKeys)
            {
                switch (k)
                {
                    case Keys.ControlKey: parts.Add("Ctrl"); break;
                    case Keys.ShiftKey: parts.Add("Shift"); break;
                    case Keys.Menu: parts.Add("Alt"); break;
                    case Keys.LWin:
                    case Keys.RWin: parts.Add("Win"); break;
                    default: mainKey = k; break;
                }
            }

            if (mainKey != Keys.None)
            {
                parts.Add(KeyToString(mainKey));
            }

            return string.Join("+", parts);
        }

        private string KeyToString(Keys key)
        {
            // Letters and digits
            if (key >= Keys.A && key <= Keys.Z) return key.ToString();
            if (key >= Keys.D0 && key <= Keys.D9) return ((char)('0' + (key - Keys.D0))).ToString();
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9) return ((char)('0' + (key - Keys.NumPad0))).ToString();

            // Function keys
            if (key >= Keys.F1 && key <= Keys.F24) return "F" + (key - Keys.F1 + 1);

            // Named keys
            switch (key)
            {
                case Keys.Tab: return "Tab";
                case Keys.Space: return "Space";
                case Keys.Enter: return "Enter";
                case Keys.Escape: return "Esc";
                case Keys.Left: return "Left";
                case Keys.Up: return "Up";
                case Keys.Right: return "Right";
                case Keys.Down: return "Down";
                case Keys.Delete: return "Delete";
                case Keys.Back: return "Backspace";
                case Keys.Insert: return "Insert";
                case Keys.Home: return "Home";
                case Keys.End: return "End";
                case Keys.PageUp: return "PageUp";
                case Keys.PageDown: return "PageDown";
                case Keys.OemPeriod: return ".";
                case (Keys)0xBC: return ","; // OemComma
                case Keys.OemSemicolon: return ";";
                case Keys.OemQuotes: return "'";
                case Keys.OemQuestion: return "/";
                case Keys.OemOpenBrackets: return "[";
                case Keys.OemCloseBrackets: return "]";
                case Keys.OemPipe: return "\\";
                case (Keys)0xBB: return "="; // OemPlus
                case Keys.OemMinus: return "-";
                case (Keys)0xC0: return "`"; // OemTilde
                default: return key.ToString();
            }
        }
    }
}