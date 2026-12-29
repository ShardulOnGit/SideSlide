using System;
using System.Diagnostics;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace SideSlide
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool background = false;
            for (int i = 0; i < args.Length; i++)
            {
                if (string.Equals(args[i], "--background", StringComparison.OrdinalIgnoreCase)) background = true;
            }

            Log.Init();
            NativeMethods.EnableDpiAwareness();
            // Stay below normal priority so the background tray helper can never compete with
            // the foreground app, mouse input or games.
            try { Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
            string version = Assembly.GetExecutingAssembly().GetName().Version.ToString();
            Log.Info("SideSlide " + version + " starting, args=[" + string.Join(" ", args) + "]");

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\SideSlide.SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    Log.Info("Another instance is already running; exiting");
                    if (!background)
                    {
                        MessageBox.Show("SideSlide is already running.\r\nLook for its icon in the notification area (tray).",
                            "SideSlide", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    }
                    return 0;
                }

                try
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                    Application.ThreadException += OnThreadException;
                    AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

                    AppConfig config = AppConfig.Load();

                    VolumeController volume = new VolumeController();
                    volume.Refresh();
                    BrightnessController brightness = new BrightnessController();

                    OsdForm osd = new OsdForm();
                    osd.Prepare(); // handle exists on the UI thread before the reader thread can BeginInvoke

                    TrayContext context = new TrayContext(config, volume, brightness, osd, background);
                    try
                    {
                        Application.Run(context);
                    }
                    finally
                    {
                        context.Dispose();
                    }

                    Log.Info("SideSlide exited normally");
                    return 0;
                }
                catch (Exception ex)
                {
                    Log.Error("Fatal error in Main", ex);
                    if (!background)
                    {
                        MessageBox.Show(
                            "SideSlide stopped because of an unexpected error:\r\n" + ex.Message +
                            "\r\n\r\nDetails were written to:\r\n" + AppPaths.LogFile,
                            "SideSlide", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    }
                    return 1;
                }
            }
        }

        private static void OnThreadException(object sender, ThreadExceptionEventArgs e)
        {
            Log.Error("UI thread exception", e.Exception);
        }

        private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            Log.Error("Unhandled exception (terminating=" + e.IsTerminating + ")", e.ExceptionObject as Exception);
        }
    }
}
