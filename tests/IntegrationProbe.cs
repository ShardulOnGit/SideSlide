using System;
using System.Drawing;
using System.Windows.Forms;

namespace SideSlide
{
    /// <summary>
    /// End-to-end wiring test (without physical touchpad hardware):
    /// feeds synthetic touch frames through GestureController and checks that
    /// the real volume / brightness controllers change and restore, and that the OSD appears.
    /// </summary>
    internal static class IntegrationProbe
    {
        private static int _passed;
        private static int _failed;

        private static void Check(string name, bool ok, string detail)
        {
            if (ok) { _passed++; Console.WriteLine("PASS  " + name); }
            else { _failed++; Console.WriteLine("FAIL  " + name + " :: " + detail); }
        }

        [STAThread]
        private static int Main()
        {
            Application.EnableVisualStyles();
            NativeMethods.EnableDpiAwareness();
            Log.Init();

            AppConfig config = new AppConfig();
            config.PinCursor = true;
            GestureSettings settings = new GestureSettings();

            VolumeController volume = new VolumeController();
            volume.Refresh();
            BrightnessController brightness = new BrightnessController();
            OsdForm osd = new OsdForm();
            osd.Prepare();

            Check("volume controller available", volume.Available, "no audio endpoint");
            Check("brightness controller available", brightness.Available, "no controllable monitor");
            if (!volume.Available || !brightness.Available)
            {
                Console.WriteLine("Skipping gesture probe: a controller is unavailable.");
                return 2;
            }

            GestureController controller = new GestureController(config, settings, volume, brightness, osd);

            double initialV = volume.Value;
            bool initialMuted = volume.Muted;
            double initialB = brightness.Value;
            double dB = initialB <= 0.70 ? 0.16 : -0.16;
            double dV = initialV <= 0.70 ? 0.06 : -0.06;
            double signB = dB > 0 ? -1.0 : 1.0; // slide up increases
            double signV = dV > 0 ? -1.0 : 1.0;

            double by = 0.50;
            double vy = 0.50;
            double finalB = -1, finalV = -1, restoredB = -1, restoredV = -1;
            bool osdSeen = false;
            int step = 0;

            Console.WriteLine(string.Format("initial: volume={0:0.000} brightness={1:0.000} -> target brightness {2:+0.00;-0.00} volume {3:+0.000;-0.000}",
                initialV, initialB, dB, dV));

            Timer timer = new Timer();
            timer.Interval = 90;
            timer.Tick += delegate
            {
                switch (step)
                {
                    case 0:
                        controller.OnFrame(new TouchContact[] { new TouchContact(1, 0.05, 0.50) }, 1);
                        break;
                    case 1: // brightness: cross activation threshold
                        by += signB * 0.06;
                        controller.OnFrame(new TouchContact[] { new TouchContact(1, 0.05, by) }, 1);
                        break;
                    case 2:
                    case 3:
                    case 4:
                    case 5:
                        if (osd.Visible) osdSeen = true;
                        by += signB * 0.04;
                        controller.OnFrame(new TouchContact[] { new TouchContact(1, 0.05, by) }, 1);
                        break;
                    case 6:
                        if (osd.Visible) osdSeen = true;
                        controller.OnFrame(new TouchContact[0], 0);
                        break;
                    case 7: // volume: touch down at right edge
                        controller.OnFrame(new TouchContact[] { new TouchContact(2, 0.95, 0.50) }, 1);
                        break;
                    case 8:
                        vy += signV * 0.06;
                        controller.OnFrame(new TouchContact[] { new TouchContact(2, 0.95, vy) }, 1);
                        break;
                    case 9:
                    case 10:
                        if (osd.Visible) osdSeen = true;
                        vy += signV * 0.03;
                        controller.OnFrame(new TouchContact[] { new TouchContact(2, 0.95, vy) }, 1);
                        break;
                    case 11:
                        if (osd.Visible) osdSeen = true;
                        controller.OnFrame(new TouchContact[0], 0);
                        break;
                    case 19:
                        // Give the brightness worker plenty of time, then read actual hardware values back.
                        brightness.Refresh();
                        volume.Refresh();
                        finalB = brightness.Value;
                        finalV = volume.Value;
                        // Restore originals.
                        double restoreDeltaB;
                        brightness.Adjust(initialB - finalB, out restoreDeltaB);
                        double restoreDeltaV;
                        volume.Adjust(initialV - finalV, out restoreDeltaV);
                        break;
                    case 28:
                        brightness.Refresh();
                        volume.Refresh();
                        restoredB = brightness.Value;
                        restoredV = volume.Value;
                        timer.Stop();
                        Application.ExitThread();
                        break;
                }
                step++;
            };
            timer.Start();
            Application.Run();

            Console.WriteLine(string.Format("after gesture: brightness={0:0.000} (want {1:0.000}) volume={2:0.000} (want {3:0.000})",
                finalB, initialB + dB, finalV, initialV + dV));
            Console.WriteLine(string.Format("after restore: brightness={0:0.000} volume={1:0.000}", restoredB, restoredV));

            Check("OSD became visible during gesture", osdSeen, "OSD was never visible");
            Check("left edge slider changed brightness by expected amount", Math.Abs(finalB - (initialB + dB)) <= 0.015,
                string.Format("got {0:0.000}, want {1:0.000}", finalB, initialB + dB));
            Check("right edge slider changed volume by expected amount", Math.Abs(finalV - (initialV + dV)) <= 0.012,
                string.Format("got {0:0.000}, want {1:0.000}", finalV, initialV + dV));
            Check("brightness restored to original", Math.Abs(restoredB - initialB) <= 0.015,
                string.Format("got {0:0.000}, want {1:0.000}", restoredB, initialB));
            Check("volume restored to original", Math.Abs(restoredV - initialV) <= 0.012,
                string.Format("got {0:0.000}, want {1:0.000}", restoredV, initialV));

            // ---- mute-at-zero behaviour on the volume controller ----
            volume.MuteAtZero = true;
            double muteDelta;
            volume.Adjust(-1.0, out muteDelta);
            volume.Refresh();
            Check("mute at zero: 0% mutes the device", volume.Value <= 0.001 && volume.Muted,
                string.Format("value={0:0.000} muted={1}", volume.Value, volume.Muted));
            volume.Adjust(0.05, out muteDelta);
            volume.Refresh();
            Check("mute at zero: sliding up unmutes", volume.Value > 0.001 && !volume.Muted,
                string.Format("value={0:0.000} muted={1}", volume.Value, volume.Muted));

            // A mute set elsewhere (not from zero) must not be undone by a slide at > 0%.
            volume.SetMuted(true);
            volume.Refresh();
            volume.Adjust(0.02, out muteDelta);
            volume.Refresh();
            Check("mute at zero: slide above 0 keeps a separate mute", volume.Value > 0.001 && volume.Muted,
                string.Format("value={0:0.000} muted={1}", volume.Value, volume.Muted));

            // Put the audio endpoint back exactly as it was before the probe ran.
            volume.Adjust(initialV - volume.Value, out muteDelta);
            volume.SetMuted(initialMuted);
            volume.MuteAtZero = false;
            volume.Refresh();
            Check("mute at zero: original volume and mute restored",
                Math.Abs(volume.Value - initialV) <= 0.012 && volume.Muted == initialMuted,
                string.Format("got {0:0.000} muted={1}, want {2:0.000} muted={3}",
                    volume.Value, volume.Muted, initialV, initialMuted));

            // ---- top-strip picker routing (real touchpads report contact id 0 for one finger) ----
            // A touch that starts below the strip must not latch the picker against the next touch.
            for (int i = 0; i < new TopActionSettings().SlotCount; i++) config.SetTopAction(i, QuickActions.None);
            config.TopActionsEnabled = true;
            double band = new TopActionSettings().BandHeight;
            controller.OnFrame(new TouchContact[] { new TouchContact(0, 0.50, band + 0.05) }, 1);
            controller.OnFrame(new TouchContact[] { new TouchContact(0, 0.56, band + 0.05) }, 1);
            controller.OnFrame(new TouchContact[0], 0);
            Application.DoEvents();
            Check("picker routing: touch below the top strip stays silent", !osd.IsPickerOpen, "picker opened below band");
            controller.OnFrame(new TouchContact[] { new TouchContact(0, 0.50, 0.05) }, 1);
            controller.OnFrame(new TouchContact[] { new TouchContact(0, 0.60, 0.05) }, 1);
            Application.DoEvents();
            Check("picker routing: same contact id opens the picker after a below-band touch", osd.IsPickerOpen,
                "picker did not open");
            controller.OnFrame(new TouchContact[0], 0); // commit slot None: closes silently
            Application.DoEvents();
            Check("picker routing: lift closes the picker", !osd.IsPickerOpen, "picker still open");

            controller.Reset();
            osd.Dispose();
            volume.Dispose();
            brightness.Dispose();

            Console.WriteLine();
            Console.WriteLine("Passed: " + _passed + "  Failed: " + _failed);
            return _failed == 0 ? 0 : 1;
        }
    }
}
