using System;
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
        private CheckBox _chkTopActions;
        private readonly ComboBox[] _cmbTopActions = new ComboBox[5];

        private TrackBar _tbSensitivity;
        private TrackBar _tbEdgeWidth;
        private TrackBar _tbActivation;
        private TrackBar _tbDuration;
        private ComboBox _cmbPosition;

        private Label _lblSensitivity;
        private Label _lblEdgeWidth;
        private Label _lblActivation;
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

            int y = S(14);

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

            int desiredHeight = y + S(14); // y is already in device pixels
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
            SyncPreview();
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

            return y + S(46);
        }

        private int BuildPreview(int y)
        {
            CardPanel card = MakeCard("Your touchpad", y, 102);
            _preview = new TouchpadPreview();
            _preview.SetScale(_scale);
            _preview.Location = new Point(S(12), S(26));
            _preview.Size = new Size(S(424), S(70));
            card.Controls.Add(_preview);
            return y + S(102) + S(6);
        }

        private int BuildControls(int y, AppConfig config)
        {
            CardPanel card = MakeCard("Controls", y, 184);

            _chkEnabled = MakeToggle("Enable edge sliders", S(26));
            _chkSwap = MakeToggle("Swap sides (left = volume, right = brightness)", S(48));
            _chkInvert = MakeToggle("Invert slide direction", S(70));
            _chkPin = MakeToggle("Pin cursor while sliding", S(92));
            _chkAdaptive = MakeToggle("Adaptive fine control (slow slides give finer steps)", S(114));
            _chkMuteZero = MakeToggle("Mute audio when volume reaches 0%", S(136));
            _chkAutoStart = MakeToggle("Start with Windows (sign-in)", S(158));

            _chkEnabled.Checked = config.Enabled;
            _chkSwap.Checked = config.SwapSides;
            _chkInvert.Checked = config.InvertDirection;
            _chkPin.Checked = config.PinCursor;
            _chkAdaptive.Checked = config.AdaptiveFine;
            _chkMuteZero.Checked = config.MuteAtZero;
            try { _chkAutoStart.Checked = AutoStart.IsEnabled(); }
            catch (Exception) { _chkAutoStart.Checked = false; }

            _chkEnabled.CheckedChanged += delegate { SyncPreview(); };
            _chkSwap.CheckedChanged += delegate { SyncPreview(); };

            card.Controls.Add(_chkEnabled);
            card.Controls.Add(_chkSwap);
            card.Controls.Add(_chkInvert);
            card.Controls.Add(_chkPin);
            card.Controls.Add(_chkAdaptive);
            card.Controls.Add(_chkMuteZero);
            card.Controls.Add(_chkAutoStart);

            return y + S(184) + S(6);
        }

        private int BuildTopActions(int y, AppConfig config)
        {
            CardPanel card = MakeCard("Top-strip actions", y, 132);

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
                if (cmb.Items.Count > 0) cmb.SelectedIndex = selected;
                _cmbTopActions[i] = cmb;
                card.Controls.Add(cmb);
            }
            UpdateTopActionControls();

            return y + S(132) + S(6);
        }

        private int BuildResponseAndOsd(int y, AppConfig config)
        {
            CardPanel card = MakeCard("Touch response and on-screen display", y, 156);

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
            AddRow(card, "Edge width", S(50), _tbEdgeWidth, _lblEdgeWidth);

            int activationValue = (int)Math.Round(config.ActivationDistance * 100.0);
            _tbActivation = MakeTrackBar(1, 8, 1, 2, activationValue);
            _lblActivation = MakeValueLabel();
            _lblActivation.Text = activationValue + "%";
            _tbActivation.ValueChanged += delegate
            {
                _lblActivation.Text = _tbActivation.Value + "%";
            };
            AddRow(card, "Start distance", S(74), _tbActivation, _lblActivation);

            Label lblPosition = new Label();
            lblPosition.Text = "Position";
            lblPosition.AutoSize = true;
            lblPosition.BackColor = UiTheme.CardBackground;
            lblPosition.ForeColor = UiTheme.Body;
            lblPosition.Location = new Point(S(14), S(106));
            card.Controls.Add(lblPosition);

            _cmbPosition = new ComboBox();
            _cmbPosition.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbPosition.BackColor = UiTheme.CardBackground;
            _cmbPosition.Items.Add("Bottom");
            _cmbPosition.Items.Add("Top");
            _cmbPosition.Location = new Point(S(110), S(100));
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
            btnPreview.Location = new Point(S(340), S(100));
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
            AddRow(card, "Visible for", S(130), _tbDuration, _lblDuration);

            return y + S(156) + S(6);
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
            box.Size = new Size(S(420), S(22));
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
            bar.Size = new Size(S(224), S(24));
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
        internal static readonly Color Accent = Color.FromArgb(15, 108, 189);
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

    /// <summary>The app's brand mark: a rounded tile with a simple touchpad glyph.</summary>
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

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int radius = (int)(9 * _scale);
            Rectangle bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            using (GraphicsPath path = CardPanel.RoundedRect(bounds, radius))
            using (LinearGradientBrush fill = new LinearGradientBrush(bounds,
                Color.FromArgb(15, 108, 189), Color.FromArgb(76, 194, 255), 60.0f))
            {
                g.FillPath(fill, path);
            }

            // Touchpad glyph: rounded pad with two edge bars and a top strip.
            int px = (int)(9 * _scale);
            int py = (int)(8 * _scale);
            int pw = Width - px * 2;
            int ph = Height - py * 2;
            using (Pen pen = new Pen(Color.White, (int)Math.Max(1.0, 1.4 * _scale)))
            {
                Rectangle padRect = new Rectangle(px, py, pw, ph);
                g.DrawRectangle(pen, padRect);
                int barW = (int)(2.5 * _scale);
                g.DrawLine(pen, px + barW + (int)(1 * _scale), py + (int)(3 * _scale),
                    px + barW + (int)(1 * _scale), py + ph - (int)(3 * _scale));
                g.DrawLine(pen, padRect.Right - barW - (int)(1 * _scale), py + (int)(3 * _scale),
                    padRect.Right - barW - (int)(1 * _scale), py + ph - (int)(3 * _scale));
                g.DrawLine(pen, px + (int)(4 * _scale), py + barW + (int)(1 * _scale),
                    padRect.Right - (int)(4 * _scale), py + barW + (int)(1 * _scale));
            }
        }
    }
}