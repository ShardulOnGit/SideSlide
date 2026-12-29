using System;
using System.IO;
using System.Text;

namespace SideSlide
{
    internal static class AppPaths
    {
        public static string DataDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SideSlide");
            }
        }

        public static string LogDir { get { return Path.Combine(DataDir, "logs"); } }
        public static string LogFile { get { return Path.Combine(LogDir, "SideSlide.log"); } }
        public static string SettingsFile { get { return Path.Combine(DataDir, "settings.ini"); } }
        public static string InstallDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Programs", "SideSlide");
            }
        }
    }

    internal static class Log
    {
        private static readonly object Gate = new object();
        private static bool _initialized;

        public static void Init()
        {
            lock (Gate)
            {
                if (_initialized) return;
                try
                {
                    string dir = AppPaths.LogDir;
                    Directory.CreateDirectory(dir);
                    string file = AppPaths.LogFile;
                    if (File.Exists(file))
                    {
                        FileInfo fi = new FileInfo(file);
                        if (fi.Length > 512 * 1024)
                        {
                            string old = file + ".1";
                            if (File.Exists(old)) File.Delete(old);
                            File.Move(file, old);
                        }
                    }
                    _initialized = true;
                }
                catch
                {
                    // Logging must never prevent the app from running.
                }
            }
        }

        public static void Info(string message) { Write("INFO", message); }
        public static void Warn(string message) { Write("WARN", message); }

        public static void Error(string context, Exception ex)
        {
            if (ex == null)
            {
                Write("ERROR", context);
                return;
            }
            Write("ERROR", context + ": " + ex.GetType().Name + ": " + ex.Message + Environment.NewLine + ex.StackTrace);
        }

        private static void Write(string level, string message)
        {
            try
            {
                lock (Gate)
                {
                    Init();
                    string line = string.Format("{0:yyyy-MM-dd HH:mm:ss.fff} [{1}] {2}{3}",
                        DateTime.Now, level, message, Environment.NewLine);
                    File.AppendAllText(AppPaths.LogFile, line, Encoding.UTF8);
                }
            }
            catch
            {
                // Never let logging failures affect gesture handling.
            }
        }
    }
}
