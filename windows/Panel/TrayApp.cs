using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PanelApp
{
    // The icon at the bottom right: keeps the Linux environment running, watches the panel and offers
    // open / terminal / restart / check setup / command line / logs / start with Windows / stop.
    sealed class TrayApp : ApplicationContext
    {
        readonly NotifyIcon icon;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem autostartItem;
        readonly SynchronizationContext ui;
        readonly System.Windows.Forms.Timer monitor;
        readonly EventWaitHandle openSignal = Signals.Open();
        readonly EventWaitHandle quitSignal = Signals.Quit();
        readonly object keepAliveGate = new object();
        Process keepAlive;
        SetupForm setup;
        TerminalAccountForm terminalAccount;
        volatile bool stopping;
        bool ready, starting;
        int failures;

        public TrayApp(string mode)
        {
            menu = new ContextMenuStrip { Font = new Font("Segoe UI", 9.75F) };
            var open = new ToolStripMenuItem(T.TrayOpen, null, (s, e) => OpenPanel()) { Font = new Font("Segoe UI Semibold", 9.75F) };
            menu.Items.Add(open);
            menu.Items.Add(new ToolStripMenuItem(T.TrayTerminal, null, (s, e) => OpenUrl(AppInfo.TerminalUrl)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem(T.TrayRestart, null, (s, e) => Restart()));
            menu.Items.Add(new ToolStripMenuItem(T.TrayCheck, null, (s, e) => ShowSetup()));
            menu.Items.Add(new ToolStripMenuItem(T.TrayAddTerminal, null, (s, e) => ShowTerminalAccount()));
            menu.Items.Add(new ToolStripMenuItem(T.TrayShell, null, (s, e) => OpenShell()));
            menu.Items.Add(new ToolStripMenuItem(T.TrayLogs, null, (s, e) => OpenUrl(AppInfo.LogDir)));
            menu.Items.Add(new ToolStripSeparator());
            autostartItem = new ToolStripMenuItem(T.TrayAutostart, null, (s, e) => ToggleAutostart());
            menu.Items.Add(autostartItem);
            menu.Items.Add(new ToolStripMenuItem(T.TrayQuit, null, (s, e) => StopAndExit()));
            menu.Opening += (s, e) => autostartItem.Checked = Autostart.IsOn;

            icon = new NotifyIcon
            {
                Icon = AppInfo.LoadIcon(SystemInformation.SmallIconSize),
                ContextMenuStrip = menu,
                Visible = true,
            };
            SetTooltip(T.StatusStarting);
            icon.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenPanel(); };

            ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            monitor = new System.Windows.Forms.Timer { Interval = 20000 };
            monitor.Tick += (s, e) => Watch();
            new Thread(WaitForSignals) { IsBackground = true, Name = "signals" }.Start();
            _ = StartAsync(mode);
        }

        // ---- start-up --------------------------------------------------------------------------------

        async Task StartAsync(string mode)
        {
            if (starting) return;
            starting = true;
            try
            {
                SetTooltip(T.StatusStarting);
                bool ok = await Task.Run(() => QuickCheck());
                if (!ok)
                {
                    ShowSetup();
                    return;
                }
                MarkReady();
                if (mode != "--background") OpenPanel();
            }
            finally
            {
                starting = false;
            }
        }

        // Everything in place and the panel answering? Otherwise the setup window takes over.
        bool QuickCheck()
        {
            if (!Wsl.IsInstalled() || !Wsl.DistroExists()) return false;
            EnsureKeepAlive();
            var status = Wsl.Status();
            if (Wsl.Get(status, "version") != AppInfo.BundledVersion && AppInfo.BundledVersion.Length > 0) return false;
            if (Wsl.Get(status, "prepared") != "yes" || Wsl.Get(status, "account") != "yes" || Wsl.Get(status, "claude") != "yes")
                return false;
            for (int i = 0; i < 90; i++)
            {
                if (Wsl.Healthy()) return true;
                Thread.Sleep(1000);
            }
            return false;
        }

        void MarkReady()
        {
            ready = true;
            failures = 0;
            SetTooltip(T.StatusRunning);
            monitor.Start();
        }

        public void OnSetupComplete() => MarkReady();

        public void EnsureKeepAlive()
        {
            lock (keepAliveGate)
            {
                if (stopping) return;
                if (keepAlive == null || keepAlive.HasExited)
                {
                    keepAlive?.Dispose();
                    keepAlive = Wsl.StartKeepAlive();
                    Log.Write("keep-alive started");
                }
            }
        }

        // ---- actions ---------------------------------------------------------------------------------

        public void OpenPanel()
        {
            if (!ready)
            {
                if (setup != null && !setup.IsDisposed) ActivateSetup();
                else _ = StartAsync("--open");
                return;
            }
            OpenUrl(AppInfo.Url);
        }

        void ShowSetup()
        {
            if (setup != null && !setup.IsDisposed)
            {
                ActivateSetup();
                return;
            }
            setup = new SetupForm(this);
            setup.FormClosed += (s, e) => setup = null;
            setup.Show();
            setup.Activate();
        }

        void ShowTerminalAccount()
        {
            if (!ready)
            {
                ShowSetup();
                return;
            }
            if (terminalAccount != null && !terminalAccount.IsDisposed)
            {
                terminalAccount.Activate();
                return;
            }
            terminalAccount = new TerminalAccountForm();
            terminalAccount.FormClosed += (s, e) => terminalAccount = null;
            terminalAccount.Show();
            terminalAccount.Activate();
        }

        void ActivateSetup()
        {
            if (setup.WindowState == FormWindowState.Minimized) setup.WindowState = FormWindowState.Normal;
            setup.Activate();
        }

        void Restart()
        {
            Task.Run(() =>
            {
                EnsureKeepAlive();
                var r = Wsl.Exec("root", new[] { "/usr/bin/systemctl", "restart", "panel-app.service", "panel-terminal.service" }, null, 180000);
                Log.Write("restart: " + r.Code);
                return r.Code == 0;
            }).ContinueWith(t => ui.Post(_ =>
            {
                if (t.Result) icon.ShowBalloonTip(4000, AppInfo.Name, T.Restarted, ToolTipIcon.Info);
                else ShowSetup();
            }, null));
        }

        void OpenShell()
        {
            try
            {
                Process.Start(new ProcessStartInfo(Wsl.Exe, "-d " + AppInfo.Distro + " --cd ~") { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Write("shell: " + ex.Message);
            }
        }

        void ToggleAutostart()
        {
            Autostart.Set(!Autostart.IsOn);
            autostartItem.Checked = Autostart.IsOn;
        }

        static void OpenUrl(string target)
        {
            try
            {
                Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Log.Write("open " + target + ": " + ex.Message);
            }
        }

        // ---- watching --------------------------------------------------------------------------------

        void Watch()
        {
            if (stopping || !ready) return;
            Task.Run(() =>
            {
                EnsureKeepAlive();
                return Wsl.Healthy();
            }).ContinueWith(t => ui.Post(_ =>
            {
                if (stopping) return;
                if (t.Result)
                {
                    failures = 0;
                    SetTooltip(T.StatusRunning);
                    return;
                }
                failures++;
                SetTooltip(T.StatusDown);
                if (failures == 3) icon.ShowBalloonTip(6000, AppInfo.Name, T.NotResponding, ToolTipIcon.Warning);
            }, null));
        }

        void SetTooltip(string state)
        {
            string text = AppInfo.Name + " — " + state;
            icon.Text = text.Length > 63 ? text.Substring(0, 63) : text;
        }

        void WaitForSignals()
        {
            var handles = new WaitHandle[] { openSignal, quitSignal };
            while (true)
            {
                int which = WaitHandle.WaitAny(handles);
                if (which == 1)
                {
                    ui.Post(_ => StopAndExit(), null);
                    return;
                }
                ui.Post(_ => OpenPanel(), null);
            }
        }

        // ---- stop ------------------------------------------------------------------------------------

        void StopAndExit()
        {
            if (stopping) return;
            stopping = true;
            monitor.Stop();
            icon.Visible = false;
            if (setup != null && !setup.IsDisposed) setup.Close();
            if (terminalAccount != null && !terminalAccount.IsDisposed) terminalAccount.Dispose();
            Task.Run(() =>
            {
                lock (keepAliveGate)
                {
                    try { if (keepAlive != null && !keepAlive.HasExited) keepAlive.Kill(); } catch { }
                }
                Wsl.Run(new[] { "--terminate", AppInfo.Distro }, null, 60000);
                Log.Write("stopped");
            }).ContinueWith(_ => ui.Post(__ => ExitThread(), null));
        }

        protected override void ExitThreadCore()
        {
            icon.Dispose();
            menu.Dispose();
            monitor.Dispose();
            base.ExitThreadCore();
        }
    }
}
