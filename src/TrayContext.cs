using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// Owns the tray icon, context menu, touchpad reader, watchdog timer and all
    /// controllers. Lives on the UI thread for the lifetime of the app.
    /// </summary>
    internal sealed class TrayContext : ApplicationContext
    {
        private readonly AppConfig _config;
        private readonly GestureSettings _settings;
        private readonly VolumeController _volume;
        private readonly BrightnessController _brightness;
        private readonly OsdForm _osd;
        private readonly TouchpadReader _reader;
        private readonly GestureController _controller;
        private readonly GestureOverlayForm _gestureOverlay;
        private readonly string _exePath;

        private readonly NotifyIcon _tray;
        private readonly ContextMenuStrip _menu;
        private readonly Icon _icon;
        private readonly IntPtr _iconHandle;
        private readonly Bitmap _iconBitmap;

        private readonly ToolStripMenuItem _miEnabled;
        private readonly ToolStripMenuItem _miSwap;
        private readonly ToolStripMenuItem _miInvert;
        private readonly ToolStripMenuItem _miPin;
        private readonly ToolStripMenuItem _miAutoStart;
        private readonly ToolStripMenuItem _miShowGestureOverlay;
        private readonly ToolStripMenuItem[] _sensitivityItems;

        private readonly Timer _watchdog;
        private readonly Timer _firstTipTimer;
        private readonly bool _firstRunTip;

        private int _restartAttempts;
        private int _lastRestartTick;
        private int _readerStartedTick;
        private int _startedTick;
        private bool _startupTrimDone;
        private bool _settingsOpen;
        private bool _disposed;

        // Global hotkey for opening Settings (Ctrl+Alt+S)
        private const int HOTKEY_ID_SETTINGS = NativeMethods.HOTKEY_ID_SETTINGS;
        private bool _hotkeyRegistered;

        public TrayContext(AppConfig config, VolumeController volume, BrightnessController brightness, OsdForm osd,
            bool background)
        {
            _config = config;
            _volume = volume;
            _brightness = brightness;
            _osd = osd;
            _exePath = Assembly.GetExecutingAssembly().Location;

            _settings = new GestureSettings();
            _settings.Sensitivity = _config.Sensitivity;
            _settings.EdgeWidth = _config.EffectiveEdgeWidth;
            _settings.ActivationDistance = _config.EffectiveActivationDistance;
            _settings.AdaptiveFine = _config.AdaptiveFine;
            _volume.MuteAtZero = _config.MuteAtZero;
            _osd.Configure(_config.OsdAtTop, _config.OsdDurationMs);

            // Gesture overlay (visual touchpad zone guide)
            float dpiScale = NativeMethods.GetSystemDpiScale();
            _gestureOverlay = new GestureOverlayForm(dpiScale);
            _gestureOverlay.UpdateConfig(_config);
            _gestureOverlay.SetVisible(_config.ShowGestureOverlay);

            _controller = new GestureController(_config, _settings, _volume, _brightness, _osd);

            _reader = new TouchpadReader();
            _reader.FrameHandler = _controller.OnFrame;

            // ---- Tray icon ----
            _icon = CreateAppIcon(out _iconHandle, out _iconBitmap);
            _menu = new ContextMenuStrip();

            _miEnabled = new ToolStripMenuItem("Enabled", null, OnToggleEnabled);
            _miSwap = new ToolStripMenuItem("Swap sides (left = volume, right = brightness)", null, OnToggleSwap);
            _miInvert = new ToolStripMenuItem("Invert slide direction", null, OnToggleInvert);
            _miPin = new ToolStripMenuItem("Pin cursor while sliding", null, OnTogglePin);

            ToolStripMenuItem miSensitivity = new ToolStripMenuItem("Sensitivity");
            double[] levels = new double[] { 0.5, 0.75, 1.0, 1.5, 2.0 };
            _sensitivityItems = new ToolStripMenuItem[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                double level = levels[i];
                ToolStripMenuItem item = new ToolStripMenuItem(level.ToString("0.##") + "x", null,
                    delegate { OnPickSensitivity(level); });
                item.Tag = level;
                _sensitivityItems[i] = item;
                miSensitivity.DropDownItems.Add(item);
            }

            _miAutoStart = new ToolStripMenuItem("Start with Windows (sign-in)", null, OnToggleAutoStart);
            _miShowGestureOverlay = new ToolStripMenuItem("Show gesture zones", null, OnToggleGestureOverlay);

            _menu.Items.Add(new ToolStripMenuItem("Settings...", null, OnOpenSettingsDialog));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(_miEnabled);
            _menu.Items.Add(_miSwap);
            _menu.Items.Add(_miInvert);
            _menu.Items.Add(_miPin);
            _menu.Items.Add(miSensitivity);
            _menu.Items.Add(_miAutoStart);
            _menu.Items.Add(_miShowGestureOverlay);
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(new ToolStripMenuItem("How to use", null, delegate { ShowHelp(); }));
            _menu.Items.Add(new ToolStripMenuItem("Open settings file", null, OnOpenSettings));
            _menu.Items.Add(new ToolStripMenuItem("Reload settings file", null, OnReloadSettings));
            _menu.Items.Add(new ToolStripMenuItem("Open log folder", null, OnOpenLogFolder));
            _menu.Items.Add(new ToolStripSeparator());
            _menu.Items.Add(new ToolStripMenuItem("Exit", null, OnExit));

            _tray = new NotifyIcon();
            _tray.Icon = _icon;
            _tray.Text = "SideSlide - touchpad edge sliders";
            _tray.ContextMenuStrip = _menu;
            _tray.Visible = true;
            _tray.DoubleClick += delegate { ShowHelp(); };

            // ---- First-run setup: enable auto-start silently and show one tip ----
            if (!_config.TipShown)
            {
                try
                {
                    if (!AutoStart.IsEnabled())
                        AutoStart.SetEnabled(true, _exePath);
                    _config.TipShown = true;
                    _config.Save();
                    _firstRunTip = !background;
                }
                catch (Exception ex)
                {
                    Log.Warn("First-run setup failed: " + ex.Message);
                }
            }
            else if (AutoStart.IsEnabled())
            {
                AutoStart.EnsurePath(_exePath);
            }

            SyncMenu();

            // ---- Global hotkey: Ctrl+Alt+S opens Settings ----
            RegisterSettingsHotkey();

            // ---- Start reading touchpad input ----
            _controller.Reset();
            _readerStartedTick = Environment.TickCount;
            _reader.Start();
            Log.Info("TrayContext: started, exe=" + _exePath + ", volumeAvailable=" + _volume.Available +
                     ", brightnessAvailable=" + _brightness.Available + " (" + _brightness.BackendName + ")");

            // ---- Watchdog: revive the touchpad reader if its thread ever dies ----
            // A 2 s heartbeat is negligible. It also releases a stale cursor clip as a safety
            // net. A single trim shortly after startup drops the launch working set.
            _startedTick = Environment.TickCount;
            _watchdog = new Timer();
            _watchdog.Interval = 2000;
            _watchdog.Tick += OnWatchdogTick;
            _watchdog.Start();

            if (_firstRunTip)
            {
                _firstTipTimer = new Timer();
                _firstTipTimer.Interval = 900;
                _firstTipTimer.Tick += delegate
                {
                    _firstTipTimer.Stop();
                    try
                    {
                        _tray.ShowBalloonTip(6000, "SideSlide is running",
                            "Slide one finger along the LEFT touchpad edge for brightness, or the RIGHT edge for volume.",
                            ToolTipIcon.Info);
                    }
                    catch (Exception)
                    {
                    }
                };
                _firstTipTimer.Start();
            }
        }

        // ---- Tray icon ----
        // Draws the SideSlide brand mark at 32 px: dark rounded tile, amber
        // brightness rail (left), cyan volume rail (right), white knobs and the
        // five-dot action strip. Mirrors assets/brand/logo-mark.svg.
        private static Icon CreateAppIcon(out IntPtr handle, out Bitmap bitmap)
        {
            Bitmap bmp = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.Clear(Color.Transparent);

                Rectangle tile = new Rectangle(1, 1, 30, 30);
                using (GraphicsPath path = RoundedRect(tile, 8))
                using (LinearGradientBrush bg = new LinearGradientBrush(tile,
                    Color.FromArgb(20, 36, 63), Color.FromArgb(11, 20, 36), 125f))
                {
                    g.FillPath(bg, path);
                }

                // Rail tracks (dim), then the active fills from each knob down.
                using (SolidBrush amberTrack = new SolidBrush(Color.FromArgb(86, 255, 190, 60)))
                using (SolidBrush cyanTrack = new SolidBrush(Color.FromArgb(78, 76, 194, 255)))
                using (SolidBrush amberFill = new SolidBrush(Color.FromArgb(255, 190, 60)))
                using (SolidBrush cyanFill = new SolidBrush(Color.FromArgb(76, 194, 255)))
                using (SolidBrush knob = new SolidBrush(Color.FromArgb(248, 250, 253)))
                using (SolidBrush paleDot = new SolidBrush(Color.FromArgb(232, 241, 255)))
                using (SolidBrush cyanDot = new SolidBrush(Color.FromArgb(108, 212, 255)))
                {
                    FillRounded(g, amberTrack, 8.0f, 8.5f, 3.9f, 18.1f, 1.95f);
                    FillRounded(g, cyanTrack, 20.1f, 8.5f, 3.9f, 18.1f, 1.95f);
                    FillRounded(g, amberFill, 8.0f, 12.6f, 3.9f, 14.0f, 1.95f);
                    FillRounded(g, cyanFill, 20.1f, 16.6f, 3.9f, 10.0f, 1.95f);

                    // White knobs.
                    FillRounded(g, knob, 6.8f, 11.0f, 6.2f, 3.2f, 1.6f);
                    FillRounded(g, knob, 18.9f, 15.0f, 6.2f, 3.2f, 1.6f);

                    // Five-dot top action strip; the second dot is the active slot.
                    for (int i = 0; i < 5; i++)
                    {
                        float cx = 10.8f + i * 2.6f;
                        g.FillEllipse(i == 1 ? cyanDot : paleDot, cx - 0.8f, 5.5f, 1.6f, 1.6f);
                    }
                }
            }
            handle = bmp.GetHicon();
            bitmap = bmp;
            return Icon.FromHandle(handle);
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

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

        // ---- Menu handlers ----
        private void OnToggleEnabled(object sender, EventArgs e)
        {
            _config.Enabled = !_config.Enabled;
            _config.Save();
            if (!_config.Enabled) _controller.Reset();
            SyncMenu();
            Log.Info("Enabled=" + _config.Enabled);
        }

        private void OnToggleSwap(object sender, EventArgs e)
        {
            _config.SwapSides = !_config.SwapSides;
            _config.Save();
            SyncMenu();
            Log.Info("SwapSides=" + _config.SwapSides);
        }

        private void OnToggleInvert(object sender, EventArgs e)
        {
            _config.InvertDirection = !_config.InvertDirection;
            _config.Save();
            SyncMenu();
            Log.Info("InvertDirection=" + _config.InvertDirection);
        }

        private void OnTogglePin(object sender, EventArgs e)
        {
            _config.PinCursor = !_config.PinCursor;
            _config.Save();
            SyncMenu();
            Log.Info("PinCursor=" + _config.PinCursor);
        }

        private void OnPickSensitivity(double level)
        {
            _config.Sensitivity = level;
            _settings.Sensitivity = level;
            _config.Save();
            SyncMenu();
            Log.Info("Sensitivity=" + level);
        }

        private void OnToggleAutoStart(object sender, EventArgs e)
        {
            bool want = !AutoStart.IsEnabled();
            if (!AutoStart.SetEnabled(want, _exePath))
            {
                try
                {
                    _tray.ShowBalloonTip(4000, "SideSlide", "Could not update the auto-start setting. See the log for details.",
                        ToolTipIcon.Warning);
                }
                catch (Exception)
                {
                }
            }
            SyncMenu();
        }

        private void OnToggleGestureOverlay(object sender, EventArgs e)
        {
            _config.ShowGestureOverlay = !_config.ShowGestureOverlay;
            _config.Save();
            _gestureOverlay.SetVisible(_config.ShowGestureOverlay);
            SyncMenu();
        }

        private void OnReloadSettings(object sender, EventArgs e)
        {
            try
            {
                AppConfig fresh = AppConfig.Load();
                _config.CopyFrom(fresh);
                ApplySettings();
                SyncMenu();
                _controller.Reset();
                _brightness.Refresh();
                Log.Info("Settings reloaded from file");
            }
            catch (Exception ex)
            {
                Log.Error("Reload settings failed", ex);
            }
        }

        private void OnOpenSettingsDialog(object sender, EventArgs e)
        {
            if (_settingsOpen) return;
            _settingsOpen = true;
            try
            {
                _brightness.Refresh();
                using (SettingsForm dialog = new SettingsForm(_config, _osd, _brightness.Value))
                {
                    if (dialog.ShowDialog() == DialogResult.OK)
                    {
                        bool autoStartWas = false;
                        try { autoStartWas = AutoStart.IsEnabled(); }
                        catch (Exception) { }

                        dialog.ApplyTo(_config);
                        _config.Save();
                        ApplySettings();
                        SyncMenu();
                        _controller.Reset();

                        if (dialog.StartWithWindows != autoStartWas)
                        {
                            if (!AutoStart.SetEnabled(dialog.StartWithWindows, _exePath))
                            {
                                try
                                {
                                    MessageBox.Show(
                                        "SideSlide could not update the Windows auto-start setting.\r\n" +
                                        "The other settings were saved. See the log for details.",
                                        "SideSlide", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                                }
                                catch (Exception)
                                {
                                }
                            }
                            SyncMenu();
                        }
                        Log.Info("Settings saved from settings window");
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("Settings window failed", ex);
            }
            finally
            {
                _settingsOpen = false;
                try { _osd.Configure(_config.OsdAtTop, _config.OsdDurationMs); } catch (Exception) { }
            }
        }

        private void OnOpenSettings(object sender, EventArgs e)
        {
            try
            {
                if (!File.Exists(AppPaths.SettingsFile)) _config.Save();
                Process.Start(new ProcessStartInfo("notepad.exe", "\"" + AppPaths.SettingsFile + "\""));
            }
            catch (Exception ex)
            {
                Log.Error("Open settings failed", ex);
            }
        }

        private void OnOpenLogFolder(object sender, EventArgs e)
        {
            try
            {
                Directory.CreateDirectory(AppPaths.LogDir);
                Process.Start(new ProcessStartInfo("explorer.exe", "\"" + AppPaths.LogDir + "\""));
            }
            catch (Exception ex)
            {
                Log.Error("Open log folder failed", ex);
            }
        }

        private void OnExit(object sender, EventArgs e)
        {
            Log.Info("Exit requested from tray menu");
            ExitThread();
        }

        private void ShowHelp()
        {
            string text =
                "SideSlide - touchpad edge sliders\r\n\r\n" +
                "Brightness: slide one finger up or down along the LEFT edge of the touchpad.\r\n" +
                "Volume: slide one finger up or down along the RIGHT edge of the touchpad.\r\n\r\n" +
                "- Slide up to increase, slide down to decrease.\r\n" +
                "- A slide starts only after a short vertical move inside the outer edge zone.\r\n" +
                "- Two or more fingers are left untouched for normal Windows touchpad gestures.\r\n" +
                "- Slow slides give finer steps (adaptive fine control); quick slides stay fast.\r\n" +
                "- Sliding volume to 0% mutes the device; sliding back up unmutes.\r\n" +
                "- Top strip: swipe one finger left or right along the top of the touchpad to open the action picker,\r\n" +
                "  slide to highlight one of the five actions, then lift your finger to run it.\r\n" +
                "- While sliding or picking, the pointer is held in place (can be turned off in the menu).\r\n" +
                "- The five top-strip actions can be changed in Settings...\r\n\r\n" +
                "Settings: " + AppPaths.SettingsFile + "\r\n" +
                "Auto-start: " + (AutoStart.IsEnabled() ? "enabled (starts silently at sign-in)" : "disabled") + "\r\n" +
                "Log: " + AppPaths.LogFile + "\r\n\r\n" +
                "Right-click the tray icon and choose Settings... to change all options.";
            MessageBox.Show(text, "SideSlide", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ApplySettings()
        {
            _settings.Sensitivity = _config.Sensitivity;
            _settings.EdgeWidth = _config.EffectiveEdgeWidth;
            _settings.ActivationDistance = _config.EffectiveActivationDistance;
            _settings.AdaptiveFine = _config.AdaptiveFine;
            _volume.MuteAtZero = _config.MuteAtZero;
            _osd.Configure(_config.OsdAtTop, _config.OsdDurationMs);
            _gestureOverlay.UpdateConfig(_config);
            _gestureOverlay.SetVisible(_config.ShowGestureOverlay);
        }

        private void SyncMenu()
        {
            _miEnabled.Checked = _config.Enabled;
            _miSwap.Checked = _config.SwapSides;
            _miInvert.Checked = _config.InvertDirection;
            _miPin.Checked = _config.PinCursor;
            try { _miAutoStart.Checked = AutoStart.IsEnabled(); }
            catch (Exception) { _miAutoStart.Checked = false; }
            _miShowGestureOverlay.Checked = _config.ShowGestureOverlay;
            for (int i = 0; i < _sensitivityItems.Length; i++)
            {
                double level = (double)_sensitivityItems[i].Tag;
                _sensitivityItems[i].Checked = Math.Abs(level - _config.Sensitivity) < 0.001;
            }
        }

        // ---- Watchdog ----
        private void OnWatchdogTick(object sender, EventArgs e)
        {
            if (_disposed) return;
            int now = Environment.TickCount;

            // One-time working-set trim after startup (and after any first-run tip is gone).
            // Windows manages memory from then on; no periodic trimming.
            if (!_startupTrimDone && !_osd.Visible && unchecked(now - _startedTick) >= 10000)
            {
                _startupTrimDone = true;
                NativeMethods.TrimWorkingSetOnce();
            }

            // Never leave the pointer confined to a 1x1 clip if touch frames stop arriving.
            _controller.ReleasePinIfStale(6000);

            if (_reader.IsAlive)
            {
                // A reader that stays up for a minute is healthy: reset the backoff.
                if (_restartAttempts != 0 && unchecked(now - _readerStartedTick) >= 60000)
                    _restartAttempts = 0;
                return;
            }

            int delayMs = _restartAttempts < 3
                ? 2000 * (_restartAttempts + 1)
                : Math.Min(30000, 2000 * (_restartAttempts + 1));
            if (_lastRestartTick != 0 && unchecked(now - _lastRestartTick) < delayMs) return;

            _lastRestartTick = now;
            _restartAttempts++;
            if (_restartAttempts <= 3 || _restartAttempts % 10 == 0)
                Log.Warn("Watchdog: touchpad reader is not running, restarting (attempt " + _restartAttempts + ")");
            _controller.Reset();
            _readerStartedTick = now;
            _reader.Start();
        }

        // ---- Global Hotkey ----
        private void RegisterSettingsHotkey()
        {
            // Ctrl+Alt+S = MOD_CONTROL | MOD_ALT | 'S'
            // Use a message filter on the UI thread to catch WM_HOTKEY
            Application.AddMessageFilter(new HotkeyMessageFilter(this));
            _hotkeyRegistered = NativeMethods.RegisterHotKey(IntPtr.Zero, HOTKEY_ID_SETTINGS,
                NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT, NativeMethods.VK_S);
            if (!_hotkeyRegistered)
            {
                Log.Warn("Failed to register global hotkey Ctrl+Alt+S (may already be in use)");
            }
            else
            {
                Log.Info("Registered global hotkey: Ctrl+Alt+S -> Open Settings");
            }
        }

        private void UnregisterSettingsHotkey()
        {
            if (_hotkeyRegistered)
            {
                NativeMethods.UnregisterHotKey(IntPtr.Zero, HOTKEY_ID_SETTINGS);
                _hotkeyRegistered = false;
            }
            Application.RemoveMessageFilter(new HotkeyMessageFilter(this));
        }

        internal void OnSettingsHotkey()
        {
            if (!_settingsOpen)
            {
                OnOpenSettingsDialog(this, EventArgs.Empty);
            }
        }

        // Hotkey message filter to catch WM_HOTKEY on the UI thread
        private sealed class HotkeyMessageFilter : IMessageFilter
        {
            private readonly TrayContext _context;
            public HotkeyMessageFilter(TrayContext context) { _context = context; }
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg == NativeMethods.WM_HOTKEY && m.WParam.ToInt32() == HOTKEY_ID_SETTINGS)
                {
                    _context.OnSettingsHotkey();
                    return true;
                }
                return false;
            }
        }

        // ---- Shutdown ----
        protected override void Dispose(bool disposing)
        {
            if (_disposed)
            {
                base.Dispose(disposing);
                return;
            }
            _disposed = true;

            if (disposing)
            {
                try { _watchdog.Stop(); _watchdog.Dispose(); } catch { }
                if (_firstTipTimer != null)
                {
                    try { _firstTipTimer.Stop(); _firstTipTimer.Dispose(); } catch { }
                }
                try { _tray.Visible = false; _tray.Dispose(); } catch { }
                try { _controller.Reset(); } catch { }
                try { _reader.Dispose(); } catch { }
                try { _volume.Dispose(); } catch { }
                try { _brightness.Dispose(); } catch { }
                try { _osd.Close(); _osd.Dispose(); } catch { }
                try { _gestureOverlay.Dispose(); } catch { }
                try { _menu.Dispose(); } catch { }
                try { _icon.Dispose(); } catch { }
                try { if (_iconHandle != IntPtr.Zero) NativeMethods.DestroyIcon(_iconHandle); } catch { }
                try { _iconBitmap.Dispose(); } catch { }

                UnregisterSettingsHotkey();
            }

            base.Dispose(disposing);
        }
    }
}
