using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// Persistent overlay showing touchpad gesture zones (left edge, right edge, top strip).
    /// Rendered as a per-pixel alpha layered window so it stays transparent over any wallpaper.
    /// Updates live when settings change (swap sides, edge width, etc.).
    /// </summary>
    internal sealed class GestureOverlayForm : Form
    {
        private const int WsExLayered = 0x00080000;
        private const int WsExNoActivate = 0x08000000;
        private const int WsExToolWindow = 0x00000080;
        private const int WsExTransparent = 0x00000020; // Click-through
        private const int UlwAlpha = 0x02;
        private const int AcSrcAlpha = 0x01;

        // Layout in 96-DPI logical units
        private const int BasePadWidth = 300;
        private const int BasePadHeight = 40;
        private const int BaseEdgeWidth = 12;      // 10% of 300 = 30, but we use visual proportion
        private const int BaseStripHeight = 10;
        private const int BaseRadius = 8;

        private readonly float _scale;
        private readonly Timer _updateTimer;
        private AppConfig _config;
        private bool _swapSides;
        private double _edgeWidth;
        private bool _topActionsEnabled;

        // Cached layout (device pixels)
        private Rectangle _padRect;
        private Rectangle _leftZone;
        private Rectangle _rightZone;
        private Rectangle _topZone;
        private int _padRadius;
        private int _zoneRadius;

        public GestureOverlayForm(float scale)
        {
            _scale = scale;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;

            // Layered window with click-through
            var exStyle = WsExLayered | WsExNoActivate | WsExToolWindow | WsExTransparent;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Black; // Will be overridden by layered alpha

            _updateTimer = new Timer();
            _updateTimer.Interval = 500; // Update position/size periodically
            _updateTimer.Tick += OnUpdateTimer;
            _updateTimer.Start();

            // Initial layout
            UpdateLayout();
            PositionOverlay();
        }

        public void UpdateConfig(AppConfig config)
        {
            _config = config;
            _swapSides = config.SwapSides;
            _edgeWidth = config.EffectiveEdgeWidth;
            _topActionsEnabled = config.TopActionsEnabled;
            UpdateLayout();
            PositionOverlay();
        }

        public void SetVisible(bool visible)
        {
            if (visible && !Visible)
            {
                PositionOverlay();
                base.Visible = true;
            }
            else if (!visible && Visible)
            {
                base.Visible = false;
            }
        }

        private void OnUpdateTimer(object sender, EventArgs e)
        {
            // Re-position if screen layout changed
            PositionOverlay();
        }

        private void UpdateLayout()
        {
            int padW = (int)Math.Round(BasePadWidth * _scale);
            int padH = (int)Math.Round(BasePadHeight * _scale);
            int edgeW = (int)Math.Round(padW * _edgeWidth);
            int stripH = (int)Math.Round(BaseStripHeight * _scale);
            _padRadius = (int)Math.Round(BaseRadius * _scale);
            _zoneRadius = (int)Math.Round(4 * _scale);

            // Center of screen horizontally, near bottom (touchpad position)
            Screen screen = Screen.PrimaryScreen;
            int screenW = screen.Bounds.Width;
            int screenH = screen.Bounds.Height;

            int padX = (screenW - padW) / 2;
            int padY = screenH - padH - (int)(50 * _scale); // Above taskbar area

            _padRect = new Rectangle(padX, padY, padW, padH);

            // Top strip (action picker)
            _topZone = new Rectangle(
                padX + _padRadius,
                padY + (int)(3 * _scale),
                padW - _padRadius * 2,
                stripH
            );

            // Left / right edge zones
            int zoneH = padH - stripH - (int)(8 * _scale);
            _leftZone = new Rectangle(
                padX + (int)(3 * _scale),
                padY + stripH + (int)(5 * _scale),
                edgeW, zoneH
            );
            _rightZone = new Rectangle(
                padX + padW - edgeW - (int)(3 * _scale),
                padY + stripH + (int)(5 * _scale),
                edgeW, zoneH
            );

            // Recreate window region for click-through (only zones are clickable conceptually,
            // but we make entire window click-through with WS_EX_TRANSPARENT)
            Region = null; // Full window is click-through
        }

        private void PositionOverlay()
        {
            // Ensure we cover the full screen
            Screen screen = Screen.PrimaryScreen;
            Bounds = screen.Bounds;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WsExLayered | WsExNoActivate | WsExToolWindow | WsExTransparent;
                return cp;
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            // Don't paint background - we handle it in OnPaint with transparency
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            // Clear with transparent
            g.Clear(Color.Transparent);

            // Colors
            Color zoneColor = Color.FromArgb(180, 0, 120, 215);      // Semi-transparent blue
            Color zoneBorder = Color.FromArgb(220, 0, 100, 200);      // Stronger border
            Color stripColor = Color.FromArgb(180, 255, 190, 60);     // Amber for top strip
            Color stripBorder = Color.FromArgb(220, 230, 170, 40);
            Color textColor = Color.FromArgb(200, 255, 255, 255);
            Color bgColor = Color.FromArgb(60, 30, 30, 30);           // Subtle pad background

            // Draw pad background
            using (GraphicsPath padPath = RoundedRect(_padRect, _padRadius))
            using (SolidBrush bgBrush = new SolidBrush(bgColor))
            using (Pen bgPen = new Pen(Color.FromArgb(80, 100, 100, 100), 1f))
            {
                g.FillPath(bgBrush, padPath);
                g.DrawPath(bgPen, padPath);
            }

            // Draw top strip (action picker zone)
            if (_topActionsEnabled)
            {
                using (GraphicsPath stripPath = RoundedRect(_topZone, _topZone.Height / 2))
                using (SolidBrush stripBrush = new SolidBrush(stripColor))
                using (Pen stripPen = new Pen(stripBorder, 1.5f))
                {
                    g.FillPath(stripBrush, stripPath);
                    g.DrawPath(stripPen, stripPath);
                }

                // Label
                using (Font f = new Font("Segoe UI", 7f * _scale, FontStyle.Bold))
                using (SolidBrush textBrush = new SolidBrush(textColor))
                {
                    string label = "Quick Actions";
                    SizeF sz = g.MeasureString(label, f);
                    float x = _topZone.X + (_topZone.Width - sz.Width) / 2;
                    float y = _topZone.Y + (_topZone.Height - sz.Height) / 2;
                    g.DrawString(label, f, textBrush, x, y);
                }
            }

            // Determine which edge is which based on swap
            bool swap = _swapSides;
            string leftLabel = swap ? "Volume" : "Brightness";
            string rightLabel = swap ? "Brightness" : "Volume";
            Color leftColor = swap ? zoneColor : zoneColor;
            Color rightColor = swap ? zoneColor : zoneColor;

            // Draw left edge zone
            using (GraphicsPath leftPath = RoundedRect(_leftZone, _zoneRadius))
            using (SolidBrush leftBrush = new SolidBrush(leftColor))
            using (Pen leftPen = new Pen(zoneBorder, 1.5f))
            {
                g.FillPath(leftBrush, leftPath);
                g.DrawPath(leftPen, leftPath);
            }

            // Draw right edge zone
            using (GraphicsPath rightPath = RoundedRect(_rightZone, _zoneRadius))
            using (SolidBrush rightBrush = new SolidBrush(rightColor))
            using (Pen rightPen = new Pen(zoneBorder, 1.5f))
            {
                g.FillPath(rightBrush, rightPath);
                g.DrawPath(rightPen, rightPath);
            }

            // Labels below pad
            using (Font f = new Font("Segoe UI", 7.5f * _scale, FontStyle.Bold))
            using (SolidBrush textBrush = new SolidBrush(textColor))
            {
                string leftText = leftLabel + " ▲";
                string rightText = "▲ " + rightLabel;

                SizeF leftSz = g.MeasureString(leftText, f);
                SizeF rightSz = g.MeasureString(rightText, f);

                float leftX = _leftZone.X + (_leftZone.Width - leftSz.Width) / 2;
                float rightX = _rightZone.X + (_rightZone.Width - rightSz.Width) / 2;
                float labelY = _padRect.Bottom + (int)(6 * _scale);

                // Draw with subtle background for readability
                using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                {
                    g.FillRectangle(bgBrush, leftX - 4, labelY - 1, leftSz.Width + 8, leftSz.Height + 2);
                    g.FillRectangle(bgBrush, rightX - 4, labelY - 1, rightSz.Width + 8, rightSz.Height + 2);
                }

                g.DrawString(leftText, f, textBrush, leftX, labelY);
                g.DrawString(rightText, f, textBrush, rightX, labelY);
            }
        }

        private static GraphicsPath RoundedRect(Rectangle rect, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_updateTimer != null)
                {
                    _updateTimer.Stop();
                    _updateTimer.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}