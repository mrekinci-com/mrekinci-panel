using System;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PanelApp
{
    // Panel.exe modes (installer, shortcuts and Windows start-up use these):
    //   (none) / --open   start if needed and open the panel in the browser (or the setup window)
    //   --first-run       after the installer: run the setup window, then open the panel
    //   --background      Windows start-up: start quietly in the tray
    //   --quit            stop the running copy (installer, before replacing files)
    //   --uninstall       uninstaller: stop, then remove the Linux environment if the user agrees
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            string mode = args.Length > 0 ? args[0].ToLowerInvariant() : "--open";
            Log.Write("start " + mode + " " + AppInfo.BundledVersion);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (mode == "--uninstall") return Uninstall();

            using (var mutex = new Mutex(true, Signals.MutexName, out bool first))
            {
                if (!first)
                {
                    if (mode == "--quit")
                    {
                        using (var quit = Signals.Quit()) quit.Set();
                        Signals.WaitUntilClosed(mutex, 60000);
                    }
                    else if (mode != "--background")
                    {
                        using (var open = Signals.Open()) open.Set();
                    }
                    return 0;
                }
                if (mode == "--quit") return 0;
                Application.Run(new TrayApp(mode));
                return 0;
            }
        }

        static int Uninstall()
        {
            using (var quit = Signals.Quit()) quit.Set();
            using (var mutex = new Mutex(false, Signals.MutexName)) Signals.WaitUntilClosed(mutex, 60000);
            try
            {
                if (Wsl.IsInstalled() && Wsl.DistroExists())
                {
                    var answer = MessageBox.Show(T.UninstallAskData, AppInfo.Name, MessageBoxButtons.YesNo,
                        MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                    Wsl.Run(new[] { "--terminate", AppInfo.Distro }, null, 60000);
                    if (answer == DialogResult.Yes)
                    {
                        var r = Wsl.Run(new[] { "--unregister", AppInfo.Distro }, null, 300000);
                        Log.Write("unregister: " + r.Code);
                        try { Directory.Delete(AppInfo.DistroDir, true); } catch (Exception ex) { Log.Write("delete: " + ex.Message); }
                    }
                }
                Autostart.Set(false);
                Autostart.CancelResume();
            }
            catch (Exception ex)
            {
                Log.Write("uninstall: " + ex);
            }
            return 0;
        }
    }

    static class AppInfo
    {
        public const string Name = "Mrekinci Panel";
        public const string Distro = "MrekinciPanel";
        public const string Url = "http://localhost:9292/";
        public const string TerminalUrl = "http://localhost:9292/claude";
        public const string HealthUrl = "http://127.0.0.1:9292/api/health";

        public static string InstallDir => AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        public static string ExePath => Application.ExecutablePath;
        public static string Rootfs => Path.Combine(InstallDir, "distro", "panel-rootfs.tar.gz");
        public static string DataRoot => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MrekinciPanel");
        public static string DistroDir => Path.Combine(DataRoot, "wsl");
        public static string LogDir => Path.Combine(DataRoot, "logs");

        public static string BundledVersion
        {
            get
            {
                try { return File.ReadAllText(Path.Combine(InstallDir, "VERSION")).Trim(); }
                catch { return ""; }
            }
        }

        public static Icon LoadIcon(Size size)
        {
            using (var stream = typeof(AppInfo).Assembly.GetManifestResourceStream("panel.ico"))
                return new Icon(stream, size);
        }
    }

    static class Signals
    {
        public const string MutexName = @"Local\MrekinciPanel.App";

        public static EventWaitHandle Open() =>
            new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\MrekinciPanel.Open");

        public static EventWaitHandle Quit() =>
            new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\MrekinciPanel.Quit");

        public static void WaitUntilClosed(Mutex mutex, int timeoutMs)
        {
            try
            {
                if (mutex.WaitOne(timeoutMs)) mutex.ReleaseMutex();
            }
            catch (AbandonedMutexException)
            {
                try { mutex.ReleaseMutex(); } catch { }
            }
        }
    }

    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RunOnceKey = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
        const string RunValue = "MrekinciPanel";
        const string ResumeValue = "MrekinciPanelSetup";

        public static bool IsOn
        {
            get
            {
                using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
                    return key?.GetValue(RunValue) != null;
            }
        }

        public static void Set(bool on)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) key.SetValue(RunValue, "\"" + AppInfo.ExePath + "\" --background");
                else key.DeleteValue(RunValue, false);
            }
        }

        // After a restart that WSL needed, continue the setup once.
        public static void ResumeAfterRestart()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunOnceKey))
                key.SetValue(ResumeValue, "\"" + AppInfo.ExePath + "\" --first-run");
        }

        public static void CancelResume()
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunOnceKey))
                key.DeleteValue(ResumeValue, false);
        }
    }

    static class Log
    {
        static readonly object Gate = new object();
        public static string FilePath => Path.Combine(AppInfo.LogDir, "panel.log");

        // Never called with passwords: account input goes to Linux through standard input only.
        public static void Write(string line)
        {
            try
            {
                lock (Gate)
                {
                    Directory.CreateDirectory(AppInfo.LogDir);
                    var info = new FileInfo(FilePath);
                    if (info.Exists && info.Length > 2000000)
                    {
                        File.Delete(FilePath + ".1");
                        File.Move(FilePath, FilePath + ".1");
                    }
                    File.AppendAllText(FilePath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + line + Environment.NewLine);
                }
            }
            catch
            {
                // Logging must never stop the panel.
            }
        }
    }
}
