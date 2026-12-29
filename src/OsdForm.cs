using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// Small, no-activation on-screen display shown briefly while a slider gesture is active.
    /// Styled after the native Windows 11 pill OSD (dark rounded box, icon, blue bar, number)
    /// with a short slide-up + fade animation. Rendered as a per-pixel alpha layered window so
    /// the rounded corners stay transparent over any wallpaper.
    /// Must be created and used on the UI thread.
    /// </summary>
    internal sealed class OsdForm : Form
    {
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExToolWindow = 0x00000080;
        private const int UlwAlpha = 0x02;
        private const int AcSrcAlpha = 0x01;

        // Layout in 96-DPI units, measured against the native Windows 11 OSD.
        private const int BaseWidth = 192;
        private const int BaseHeight = 47;
        private const float BaseRadius = 8f;
        private const float BarLeft = 42.5f;
        private const float BarWidth = 108f;
        private const float BarHeight = 4f;
        private const float TextRightPadding = 13.5f;
        private const float IconCenterX = 22f;
        private const float IconSize = 16f;

        public const int DefaultHoldMs = 1300;
        public const int MinHoldMs = 400;
        public const int MaxHoldMs = 5000;
        private const int FadeInMs = 140;
        private const int FadeOutMs = 170;
        private const int SlideDistance = 22; // in 96-DPI units

        private static readonly Color PillColor = Color.FromArgb(242, 45, 45, 45);
        private static readonly Color AccentColor = Color.FromArgb(255, 76, 194, 255); // #4CC2FF
        private static readonly Color TrackColor = Color.FromArgb(255, 160, 160, 160);

        private readonly Timer _timer;
        private readonly Font _numberFont;
        private readonly float _scale;

        private string _title = "";
        private double _value;
        private float _visibility;
        private float _slide; // 0 = offset away from the resting edge, 1 = at final position
        private int _animStartTick;
        private int _lastUpdateTick;
        private bool _shownOnce;
        private bool _atTop;
        private int _holdMs = DefaultHoldMs;
        private Bitmap _surface; // content bitmap, redrawn only when the shown value changes
        private IntPtr _hBitmap; // GDI copy of _surface for UpdateLayeredWindow, reused across animation frames
        private bool _hasContent;

        public OsdForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(1, 1);
            BackColor = Color.Black;
            DoubleBuffered = true;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

            float dpi = 96f;
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    dpi = g.DpiX;
                }
            }
            catch
            {
            }
            if (dpi < 72f || dpi > 480f) dpi = 96f;
            _scale = dpi / 96f;

            _numberFont = new Font("Segoe UI", 15.5f * _scale, FontStyle.Regular, GraphicsUnit.Pixel);

            _timer = new Timer();
            // ~33 fps is smooth for the short slide/fade and halves layered-window updates
            // compared with 60+ fps, keeping the OSD light on the compositor and battery.
            _timer.Interval = 30;
            _timer.Tick += OnAnimTick;
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WsExLayered | WsExNoActivate | WsExToolWindow;
                return cp;
            }
        }

        /// <summary>
        /// Creates the window handle up front so the reader thread can BeginInvoke
        /// before the OSD has ever been shown. (Control.CreateControl does nothing
        /// for a top-level form that is not visible; touching Handle does create it.)
        /// </summary>
        public void Prepare()
        {
            IntPtr handle = Handle;
            GC.KeepAlive(handle);
        }

        // The layered window content comes only from UpdateLayeredWindow.
        protected override void OnPaint(PaintEventArgs e)
        {
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
        }

        /// <summary>Where the pill sits on the primary screen and how long it stays visible.</summary>
        public void Configure(bool atTop, int holdMs)
        {
            _atTop = atTop;
            if (holdMs < MinHoldMs) holdMs = MinHoldMs;
            if (holdMs > MaxHoldMs) holdMs = MaxHoldMs;
            _holdMs = holdMs;
        }

        public bool AtTop { get { return _atTop; } }
        public int HoldMs { get { return _holdMs; } }

        /// <summary>
        /// Shows a preview with the supplied options. They stay in effect for the preview's
        /// hold and fade-out; TrayContext re-applies the saved config when the dialog closes.
        /// </summary>
        public void ShowPreview(string title, double value, Color accent, bool atTop, int holdMs)
        {
            Configure(atTop, holdMs);
            ShowLevel(title, value, accent);
        }

        public void ShowLevel(string title, double value, Color accent)
        {
            if (IsDisposed) return;
            if (value < 0.0) value = 0.0;
            if (value > 1.0) value = 1.0;
            string nextTitle = title ?? "";
            if (!_hasContent || _value != value || !string.Equals(_title, nextTitle, StringComparison.Ordinal))
            {
                _title = nextTitle;
                _value = value;
                RenderContent();
            }

            int now = Environment.TickCount;
            _lastUpdateTick = now;

            bool wasActive = _shownOnce && Visible && _visibility > 0f && (_timer.Enabled || _visibility >= 1f);
            if (!Visible || !wasActive)
            {
                _animStartTick = now;
                _slide = 0f;
                _visibility = 0f;
            }

            if (!Visible)
            {
                Show();
            }
            _shownOnce = true;

            if (!_timer.Enabled)
            {
                _timer.Start();
            }

            StepAnimation(now);
            PresentFrame();
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            try
            {
                int now = Environment.TickCount;
                StepAnimation(now);
                if (Visible)
                {
                    PresentFrame();
                }
            }
            catch (Exception ex)
            {
                Log.Warn("OsdForm.OnAnimTick: " + ex.Message);
                HideNow();
            }
        }

        private void StepAnimation(int now)
        {
            int sinceUpdate = unchecked(now - _lastUpdateTick);
            if (sinceUpdate < 0) sinceUpdate = 0;

            if (sinceUpdate >= _holdMs)
            {
                float tOut = (sinceUpdate - _holdMs) / (float)FadeOutMs;
                if (tOut >= 1f)
                {
                    HideNow();
                    return;
                }
                _visibility = 1f - tOut;
                _slide = 1f;
                return;
            }

            float tIn = unchecked(now - _animStartTick) / (float)FadeInMs;
            if (tIn < 0f) tIn = 0f;
            if (tIn > 1f) tIn = 1f;
            float eased = 1f - (1f - tIn) * (1f - tIn); // ease-out
            _slide = eased;
            _visibility = eased;
        }

        private void HideNow()
        {
            _timer.Stop();
            _visibility = 0f;
            _slide = 0f;
            ReleaseContentBitmap();
            _hasContent = false;
            if (Visible) Hide();
        }

        private void ReleaseContentBitmap()
        {
            if (_hBitmap != IntPtr.Zero)
            {
                IntPtr old = _hBitmap;
                _hBitmap = IntPtr.Zero;
                try { NativeMethods.DeleteObject(old); } catch { }
            }
        }

        /// <summary>
        /// Redraws the pill content (icon, bar, number) and caches it as a GDI bitmap.
        /// Animation frames only move/blend this cached bitmap, so no GDI+ drawing or
        /// bitmap allocation happens per frame.
        /// </summary>
        private void RenderContent()
        {
            int width = (int)Math.Round(BaseWidth * _scale);
            int height = (int)Math.Round(BaseHeight * _scale);
            if (width < 8 || height < 8) return;

            if (_surface == null || _surface.Width != width || _surface.Height != height)
            {
                ReleaseContentBitmap();
                if (_surface != null) _surface.Dispose();
                _surface = new Bitmap(width, height, PixelFormat.Format32bppPArgb);
            }

            using (Graphics g = Graphics.FromImage(_surface))
            {
                g.Clear(Color.Transparent);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                DrawContent(g, width, height);
            }

            ReleaseContentBitmap();
            _hBitmap = _surface.GetHbitmap(Color.FromArgb(0, 0, 0, 0));
            _hasContent = _hBitmap != IntPtr.Zero;
        }

        private void PresentFrame()
        {
            if (!Visible || _hBitmap == IntPtr.Zero) return;

            int width = (int)Math.Round(BaseWidth * _scale);
            int height = (int)Math.Round(BaseHeight * _scale);
            if (width < 8 || height < 8) return;

            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            int gap = (int)Math.Round(14f * _scale);
            int finalX = area.Left + (area.Width - width) / 2;
            int finalY = _atTop ? area.Top + gap : area.Bottom - height - gap;
            int slideDir = _atTop ? -1 : 1; // top: slides down into place, bottom: slides up
            int x = finalX;
            int y = finalY + slideDir * (int)Math.Round((1f - _slide) * SlideDistance * _scale);

            byte alpha = (byte)Math.Round(255f * (_visibility < 0f ? 0f : (_visibility > 1f ? 1f : _visibility)));
            if (alpha == 0) return;

            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return;
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr oldObj = IntPtr.Zero;
            try
            {
                oldObj = NativeMethods.SelectObject(memDc, _hBitmap);

                NativeMethods.POINT dst = new NativeMethods.POINT();
                dst.X = x;
                dst.Y = y;
                NativeMethods.SIZE size = new NativeMethods.SIZE();
                size.cx = width;
                size.cy = height;
                NativeMethods.POINT src = new NativeMethods.POINT();
                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = 0; // AC_SRC_OVER
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = alpha;
                blend.AlphaFormat = AcSrcAlpha;

                NativeMethods.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, UlwAlpha);
            }
            finally
            {
                if (oldObj != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldObj);
                if (memDc != IntPtr.Zero) NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void DrawContent(Graphics g, int width, int height)
        {
            float s = _scale;

            // Pill background.
            RectangleF pill = new RectangleF(0f, 0f, width, height);
            using (GraphicsPath path = RoundedRect(pill, BaseRadius * s))
            using (SolidBrush bg = new SolidBrush(PillColor))
            {
                g.FillPath(bg, path);
            }

            // Icon (sun for brightness, speaker for volume).
            float centerX = IconCenterX * s;
            float centerY = height / 2f;
            bool volume = _title.IndexOf("Volume", StringComparison.OrdinalIgnoreCase) >= 0
                || _title.IndexOf("Sound", StringComparison.OrdinalIgnoreCase) >= 0;
            if (volume)
                DrawSpeakerIcon(g, centerX, centerY, IconSize * s);
            else
                DrawSunIcon(g, centerX, centerY, IconSize * s);

            // Bar track and fill.
            float barX = BarLeft * s;
            float barY = centerY - (BarHeight * s) / 2f;
            float barW = BarWidth * s;
            float barH = BarHeight * s;
            using (GraphicsPath track = RoundedRect(new RectangleF(barX, barY, barW, barH), barH / 2f))
            using (SolidBrush trackBrush = new SolidBrush(TrackColor))
            {
                g.FillPath(trackBrush, track);
            }

            float fillW = (float)(barW * _value);
            if (fillW > 0.01f)
            {
                if (fillW < barH) fillW = barH;
                using (GraphicsPath fill = RoundedRect(new RectangleF(barX, barY, fillW, barH), barH / 2f))
                using (SolidBrush fillBrush = new SolidBrush(AccentColor))
                {
                    g.FillPath(fillBrush, fill);
                }
            }

            // Number, right-aligned and vertically centered.
            string text = ((int)Math.Round(_value * 100.0)).ToString();
            float textRight = width - TextRightPadding * s;
            using (SolidBrush textBrush = new SolidBrush(Color.White))
            using (StringFormat format = new StringFormat(StringFormatFlags.NoWrap))
            {
                format.Alignment = StringAlignment.Far;
                format.LineAlignment = StringAlignment.Center;
                format.FormatFlags |= StringFormatFlags.NoClip;
                RectangleF textRect = new RectangleF(textRight - 40f * s, 0f, 40f * s, height);
                g.DrawString(text, _numberFont, textBrush, textRect, format);
            }
        }

        private static void DrawSunIcon(Graphics g, float cx, float cy, float size)
        {
            float unit = size / 16f; // 16-unit design grid
            using (Pen pen = new Pen(Color.White, 1.7f * unit))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                float core = 3.1f * unit;
                g.DrawEllipse(pen, cx - core, cy - core, core * 2f, core * 2f);

                float inner = 5.3f * unit;
                float outer = 7.2f * unit;
                for (int i = 0; i < 8; i++)
                {
                    double angle = i * Math.PI / 4.0;
                    float cos = (float)Math.Cos(angle);
                    float sin = (float)Math.Sin(angle);
                    g.DrawLine(pen, cx + cos * inner, cy + sin * inner, cx + cos * outer, cy + sin * outer);
                }
            }
        }

        private static void DrawSpeakerIcon(Graphics g, float cx, float cy, float size)
        {
            float unit = size / 16f;
            using (Pen pen = new Pen(Color.White, 1.6f * unit))
            {
                pen.StartCap = LineCap.Round;
                pen.EndCap = LineCap.Round;
                pen.LineJoin = LineJoin.Round;

                // Speaker body: small box on the left plus the cone.
                PointF[] body = new PointF[]
                {
                    new PointF(cx - 7.5f * unit, cy - 2.3f * unit),
                    new PointF(cx - 4.3f * unit, cy - 2.3f * unit),
                    new PointF(cx - 0.5f * unit, cy - 6.0f * unit),
                    new PointF(cx - 0.5f * unit, cy + 6.0f * unit),
                    new PointF(cx - 4.3f * unit, cy + 2.3f * unit),
                    new PointF(cx - 7.5f * unit, cy + 2.3f * unit)
                };
                g.DrawPolygon(pen, body);

                // Sound waves.
                g.DrawArc(pen, cx - 0.5f * unit - 2.6f * unit, cy - 3.3f * unit, 5.2f * unit, 6.6f * unit, -50f, 100f);
                g.DrawArc(pen, cx - 0.5f * unit - 4.2f * unit, cy - 5.3f * unit, 8.4f * unit, 10.6f * unit, -50f, 100f);
            }
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0f || d > r.Width) d = Math.Min(r.Width, r.Height);
            if (d <= 0f)
            {
                path.AddRectangle(r);
                return path;
            }
            if (d > r.Height) d = r.Height;
            path.AddArc(r.X, r.Y, d, d, 180f, 90f);
            path.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
            path.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { _timer.Stop(); _timer.Dispose(); } catch { }
                try { _numberFont.Dispose(); } catch { }
                ReleaseContentBitmap();
                _hasContent = false;
                try { if (_surface != null) _surface.Dispose(); } catch { }
                _surface = null;
            }
            base.Dispose(disposing);
        }
    }
}
