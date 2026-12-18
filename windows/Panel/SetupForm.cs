using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PanelApp
{
    // The setup window: checks each part and does only what is missing, so it serves the first install,
    // the continuation after a restart, updates ("Kurulumu denetle") and repairs alike.
    sealed class SetupForm : Form
    {
        enum StepState { Pending, Running, Done, Warning, Failed }

        sealed class StepRow
        {
            public Label Glyph, Title, Note;
            public StepState State;
        }

        sealed class StepResult
        {
            public bool Ok;
            public string Message;
            public string ActionLabel;
            public Func<Task> Action;

            public static StepResult Pass() => new StepResult { Ok = true };
            public static StepResult Fail(string message) => new StepResult { Message = message };
        }

        const int WslStep = 0, EnvStep = 1, ServicesStep = 2, ClaudeStep = 3, CodexStep = 4, AccountStep = 5;

        // Bootstrap for updates: run the NEW version's upgrade.sh from the bundled package.
        const string UpgradeBootstrap =
            "t=$(mktemp -d)\n" +
            "tar -xzf \"$1\" -C \"$t\" --wildcards '*opt/panel/bin/upgrade.sh' || exit 2\n" +
            "bash \"$t/opt/panel/bin/upgrade.sh\" \"$1\"; rc=$?\n" +
            "rm -rf \"$t\"\n" +
            "exit $rc\n";

        static readonly Color Accent = Color.FromArgb(37, 99, 235);
        static readonly Color Ink = Color.FromArgb(17, 24, 39);
        static readonly Color Muted = Color.FromArgb(107, 114, 128);
        static readonly Color Line = Color.FromArgb(229, 231, 235);
        static readonly Color Green = Color.FromArgb(22, 163, 74);
        static readonly Color Amber = Color.FromArgb(217, 119, 6);
        static readonly Color Red = Color.FromArgb(220, 38, 38);
        static readonly string[] Spinner = { "◐", "◓", "◑", "◒" };

        readonly TrayApp tray;
        readonly StepRow[] rows = new StepRow[6];
        readonly Panel stepsPage, accountPage, donePage;
        readonly ProgressBar progress;
        readonly Panel messagePanel;
        readonly Label messageText;
        readonly LinkLabel detailsLink;
        readonly TextBox details;
        readonly Button primary, secondary;
        readonly System.Windows.Forms.Timer spin;
        readonly TextBox email, password, password2;
        readonly Label accountError;
        readonly CancellationTokenSource cancel = new CancellationTokenSource();
        Func<Task> primaryAction;
        Action secondaryAction;
        bool busy, imported, finished;
        int spinFrame;

        public SetupForm(TrayApp tray)
        {
            this.tray = tray;
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.75F);
            Text = AppInfo.Name;
            Icon = AppInfo.LoadIcon(new Size(32, 32));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(640, 500);
            BackColor = Color.White;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Controls.Add(root);

            // Header
            var header = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Padding = new Padding(24, 20, 24, 16),
                BackColor = Color.FromArgb(249, 250, 251), Margin = Padding.Empty,
            };
            header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var logo = new PictureBox
            {
                Image = AppInfo.LoadIcon(new Size(48, 48)).ToBitmap(), SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(44, 44), Margin = new Padding(0, 2, 14, 0),
            };
            header.Controls.Add(logo, 0, 0);
            header.SetRowSpan(logo, 2);
            header.Controls.Add(new Label
            {
                Text = T.SetupTitle, AutoSize = true, ForeColor = Ink, Font = new Font("Segoe UI Semibold", 14F),
                Margin = new Padding(0, 0, 0, 2),
            }, 1, 0);
            header.Controls.Add(new Label
            {
                Text = T.SetupSubtitle, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(540, 0),
                Margin = Padding.Empty,
            }, 1, 1);
            root.Controls.Add(Stack(header, Rule()), 0, 0);

            // Body pages
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 18, 24, 8), Margin = Padding.Empty };
            root.Controls.Add(body, 0, 1);

            stepsPage = new Panel { Dock = DockStyle.Fill };
            var steps = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 3 };
            steps.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 30));
            steps.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            steps.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            string[] titles = { T.StepWsl, T.StepEnvironment, T.StepServices, T.StepClaude, T.StepCodex, T.StepAccount };
            for (int i = 0; i < titles.Length; i++)
            {
                var row = new StepRow
                {
                    Glyph = new Label { AutoSize = true, Font = new Font("Segoe UI Symbol", 11F), Margin = new Padding(0, 5, 0, 5) },
                    Title = new Label { AutoSize = true, Text = titles[i], ForeColor = Ink, Margin = new Padding(0, 7, 0, 5) },
                    Note = new Label { AutoSize = true, ForeColor = Muted, Margin = new Padding(8, 7, 0, 5) },
                };
                steps.Controls.Add(row.Glyph, 0, i);
                steps.Controls.Add(row.Title, 1, i);
                steps.Controls.Add(row.Note, 2, i);
                rows[i] = row;
                SetRow(i, StepState.Pending);
            }
            progress = new ProgressBar
            {
                Dock = DockStyle.Top, Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Height = 6,
                Margin = new Padding(0, 10, 0, 10), Visible = false,
            };
            messageText = new Label { AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Ink };
            messagePanel = new Panel
            {
                Dock = DockStyle.Top, AutoSize = true, Padding = new Padding(12, 10, 12, 10), Visible = false,
                BackColor = Color.FromArgb(254, 242, 242),
            };
            messagePanel.Controls.Add(messageText);
            detailsLink = new LinkLabel { Text = T.ShowDetails, AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(0, 8, 0, 4), LinkColor = Accent };
            details = new TextBox
            {
                Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, Visible = false,
                Font = new Font("Consolas", 8.5F), BackColor = Color.FromArgb(249, 250, 251), BorderStyle = BorderStyle.FixedSingle,
                WordWrap = true,
            };
            detailsLink.LinkClicked += (s, e) =>
            {
                details.Visible = !details.Visible;
                detailsLink.Text = details.Visible ? T.HideDetails : T.ShowDetails;
            };
            // Docking order: last added docks first.
            stepsPage.Controls.Add(details);
            stepsPage.Controls.Add(detailsLink);
            stepsPage.Controls.Add(Spacer(8));
            stepsPage.Controls.Add(messagePanel);
            stepsPage.Controls.Add(Spacer(6));
            stepsPage.Controls.Add(progress);
            stepsPage.Controls.Add(steps);
            body.Controls.Add(stepsPage);

            // Account page
            accountPage = new Panel { Dock = DockStyle.Fill, Visible = false };
            var form = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            var accountTitle = new Label { Text = T.AccountTitle, AutoSize = true, ForeColor = Ink, Font = new Font("Segoe UI Semibold", 12F), Margin = new Padding(0, 0, 0, 4) };
            var accountText = new Label { Text = T.AccountText, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(560, 0), Margin = new Padding(0, 0, 0, 14) };
            form.Controls.Add(accountTitle, 0, 0);
            form.SetColumnSpan(accountTitle, 2);
            form.Controls.Add(accountText, 0, 1);
            form.SetColumnSpan(accountText, 2);
            email = Field(form, 2, T.Email, false);
            password = Field(form, 3, T.Password, true);
            password2 = Field(form, 4, T.PasswordAgain, true);
            var show = new CheckBox { Text = T.ShowPassword, AutoSize = true, Margin = new Padding(0, 4, 0, 8) };
            show.CheckedChanged += (s, e) => password.UseSystemPasswordChar = password2.UseSystemPasswordChar = !show.Checked;
            form.Controls.Add(show, 1, 5);
            accountError = new Label { AutoSize = true, ForeColor = Red, MaximumSize = new Size(430, 0) };
            form.Controls.Add(accountError, 1, 6);
            email.Text = "";
            password2.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; primary.PerformClick(); } };
            accountPage.Controls.Add(form);
            body.Controls.Add(accountPage);

            // Done page
            donePage = new Panel { Dock = DockStyle.Fill, Visible = false };
            var done = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2 };
            done.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            done.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            done.Controls.Add(new Label { Text = "✔", AutoSize = true, ForeColor = Green, Font = new Font("Segoe UI Symbol", 26F), Margin = new Padding(0, 0, 14, 0) }, 0, 0);
            done.Controls.Add(new Label { Text = T.DoneTitle, AutoSize = true, ForeColor = Ink, Font = new Font("Segoe UI Semibold", 14F), Margin = new Padding(0, 12, 0, 0) }, 1, 0);
            var doneText = new Label { Text = T.DoneText, AutoSize = true, ForeColor = Ink, MaximumSize = new Size(560, 0), Margin = new Padding(0, 16, 0, 0) };
            done.Controls.Add(doneText, 0, 1);
            done.SetColumnSpan(doneText, 2);
            donePage.Controls.Add(done);
            body.Controls.Add(donePage);

            // Footer
            var footer = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(24, 12, 24, 16), Margin = Padding.Empty, WrapContents = false,
            };
            primary = new Button
            {
                AutoSize = true, MinimumSize = new Size(120, 34), FlatStyle = FlatStyle.Flat, BackColor = Accent,
                ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.75F), Margin = new Padding(8, 0, 0, 0),
                Visible = false,
            };
            primary.FlatAppearance.BorderSize = 0;
            secondary = new Button
            {
                AutoSize = true, MinimumSize = new Size(100, 34), FlatStyle = FlatStyle.Flat, BackColor = Color.White,
                ForeColor = Ink, Text = T.Close, Margin = Padding.Empty,
            };
            secondary.FlatAppearance.BorderColor = Line;
            primary.Click += async (s, e) => { if (primaryAction != null && !busy) await primaryAction(); };
            secondary.Click += (s, e) => { if (secondaryAction != null) secondaryAction(); else Close(); };
            footer.Controls.Add(primary);
            footer.Controls.Add(secondary);
            root.Controls.Add(Stack(Rule(), footer), 0, 2);
            AcceptButton = primary;

            spin = new System.Windows.Forms.Timer { Interval = 140 };
            spin.Tick += (s, e) =>
            {
                spinFrame = (spinFrame + 1) % Spinner.Length;
                foreach (var row in rows.Where(r => r.State == StepState.Running)) row.Glyph.Text = Spinner[spinFrame];
            };
            spin.Start();
            ResumeLayout(false);
            PerformLayout();

            Shown += async (s, e) => await RunAllAsync();
            FormClosing += OnClosingWindow;
        }

        public bool Finished => finished;

        // ---- flow ----------------------------------------------------------------------------------

        async Task RunAllAsync()
        {
            SetBusy(true);
            HideMessage();
            ShowPage(stepsPage);
            for (int i = 0; i < rows.Length; i++) if (rows[i].State != StepState.Done) SetRow(i, StepState.Pending);
            try
            {
                if (!await Step(WslStep, CheckWsl)) return;
                if (!await Step(EnvStep, PrepareEnvironment)) return;
                if (!await Step(ServicesStep, StartServices)) return;
                if (!await Step(ClaudeStep, () => InstallTool("claude"))) return;
                await Step(CodexStep, () => InstallTool("codex"), optional: true);
                var status = await Task.Run(() => Wsl.Status());
                if (Wsl.Get(status, "account") != "yes")
                {
                    SetRow(AccountStep, StepState.Running);
                    ShowAccountPage();
                    return;
                }
                SetRow(AccountStep, StepState.Done);
                Finish();
            }
            finally
            {
                SetBusy(false);
            }
        }

        async Task<bool> Step(int index, Func<StepResult> work, bool optional = false)
        {
            if (cancel.IsCancellationRequested) return false;
            SetRow(index, StepState.Running);
            StepResult result;
            try
            {
                result = await Task.Run(work);
            }
            catch (Exception ex)
            {
                Detail(ex.ToString());
                result = StepResult.Fail(T.ErrUnexpected + " " + T.SeeDetails);
            }
            if (result.Ok)
            {
                SetRow(index, StepState.Done);
                return true;
            }
            if (optional)
            {
                SetRow(index, StepState.Warning, T.NoteCodexLater);
                return true;
            }
            SetRow(index, StepState.Failed);
            ShowMessage(result.Message, result.ActionLabel ?? T.Retry, result.Action ?? RunAllAsync);
            return false;
        }

        StepResult CheckWsl()
        {
            if (Wsl.IsInstalled()) return StepResult.Pass();
            return new StepResult { Message = T.WslMissing, ActionLabel = T.InstallWsl, Action = InstallWslAsync };
        }

        async Task InstallWslAsync()
        {
            SetBusy(true);
            HideMessage();
            SetRow(WslStep, StepState.Running, T.WslInstalling);
            int code = await Task.Run(() => Wsl.RunElevated(Wsl.Exe, "--install --no-distribution"));
            Detail("wsl --install --no-distribution: " + code);
            SetBusy(false);
            if (code == -2)
            {
                SetRow(WslStep, StepState.Failed);
                ShowMessage(T.WslDeclined, T.InstallWsl, InstallWslAsync);
                return;
            }
            Autostart.ResumeAfterRestart();
            SetRow(WslStep, StepState.Warning);
            ShowMessage(T.RestartNeeded, T.RestartNow, RestartWindowsAsync, info: true);
        }

        async Task UpdateWslAsync()
        {
            SetBusy(true);
            HideMessage();
            SetRow(WslStep, StepState.Running, T.NoteUpdate);
            int code = await Task.Run(() => Wsl.RunElevated(Wsl.Exe, "--update"));
            Detail("wsl --update: " + code);
            await Task.Run(() => Wsl.Run(new[] { "--shutdown" }, null, 120000));
            SetBusy(false);
            await RunAllAsync();
        }

        static Task RestartWindowsAsync()
        {
            Process.Start(new ProcessStartInfo("shutdown.exe", "/r /t 5") { UseShellExecute = false, CreateNoWindow = true });
            return Task.CompletedTask;
        }

        StepResult PrepareEnvironment()
        {
            if (!Wsl.DistroExists())
            {
                StopOldInstall();
                if (!File.Exists(AppInfo.Rootfs)) return StepResult.Fail(T.ErrPackageMissing);
                // A disk left by an interrupted import (not registered) blocks a new import.
                string leftover = Path.Combine(AppInfo.DistroDir, "ext4.vhdx");
                if (File.Exists(leftover)) File.Delete(leftover);
                Directory.CreateDirectory(AppInfo.DistroDir);
                Note(EnvStep, T.NoteImport);
                var r = Wsl.Run(new[] { "--import", AppInfo.Distro, AppInfo.DistroDir, AppInfo.Rootfs, "--version", "2" },
                    null, 45 * 60000, Detail, cancel.Token);
                if (r.Code != 0) return Failure(r, T.ErrImport);
                imported = true;
            }
            tray.EnsureKeepAlive();
            var status = Wsl.Status();
            string version = Wsl.Get(status, "version");
            if (version.Length == 0) return StepResult.Fail(T.ErrBroken);
            if (Wsl.Get(status, "systemd") != "yes")
                return new StepResult { Message = T.ErrWslOld, ActionLabel = T.UpdateWsl, Action = UpdateWslAsync };
            string bundled = AppInfo.BundledVersion;
            if (bundled.Length > 0 && version != bundled && File.Exists(AppInfo.Rootfs))
            {
                Note(EnvStep, T.NoteUpdate);
                Detail("update " + version + " -> " + bundled);
                var r = Wsl.Exec("root", new[] { "/bin/bash", "-s", "--", Wsl.ToLinuxPath(AppInfo.Rootfs) },
                    UpgradeBootstrap, 45 * 60000, Detail, cancel.Token);
                if (r.Code != 0) return Failure(r, T.ErrUpdate);
            }
            Note(EnvStep, "");
            return StepResult.Pass();
        }

        StepResult StartServices()
        {
            var status = Wsl.Status();
            if (!imported && Wsl.Get(status, "prepared") == "yes" && Wsl.Get(status, "health") == "ok")
                return StepResult.Pass();
            var r = Wsl.Exec("root", new[] { "/opt/panel/bin/setup.sh" }, null, 10 * 60000, Detail, cancel.Token);
            if (r.Code == 4) return new StepResult { Message = T.ErrWslOld, ActionLabel = T.UpdateWsl, Action = UpdateWslAsync };
            if (r.Code != 0) return Failure(r, T.ErrServices);
            return StepResult.Pass();
        }

        StepResult InstallTool(string tool)
        {
            var status = Wsl.Status();
            if (Wsl.Get(status, tool) == "yes") return StepResult.Pass();
            Note(tool == "claude" ? ClaudeStep : CodexStep, T.NoteDownload);
            var r = Wsl.Exec("panel", new[] { "/opt/panel/bin/install-tools.sh", tool }, null, 30 * 60000, Detail, cancel.Token);
            Note(tool == "claude" ? ClaudeStep : CodexStep, "");
            if (r.Code != 0) return Failure(r, tool == "claude" ? T.ErrClaude : T.ErrCodex);
            return StepResult.Pass();
        }

        static StepResult Failure(WslResult r, string fallback)
        {
            string known = Wsl.Explain(r.Output);
            var result = StepResult.Fail(known ?? fallback + " " + T.SeeDetails);
            if (known == T.ErrRestartForWsl)
            {
                result.ActionLabel = T.RestartNow;
                result.Action = RestartWindowsAsync;
                Autostart.ResumeAfterRestart();
            }
            return result;
        }

        // A previous script-based install in the "Ubuntu" environment holds port 9292; stop it once.
        void StopOldInstall()
        {
            try
            {
                string marker = Path.Combine(AppInfo.DataRoot, "old-install-checked");
                if (File.Exists(marker)) return;
                if (Wsl.Distros().Any(d => string.Equals(d, "Ubuntu", StringComparison.OrdinalIgnoreCase)))
                {
                    var r = Wsl.Run(new[] { "-d", "Ubuntu", "--exec", "/bin/bash", "-lc",
                        "if [ -x ~/mrekinci-panel/host/stop.sh ]; then ~/mrekinci-panel/host/stop.sh; fi" }, null, 180000, Detail);
                    Detail("old install check: " + r.Code);
                }
                string shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Panel.lnk");
                if (File.Exists(shortcut))
                {
                    Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                    dynamic shell = Activator.CreateInstance(shellType);
                    string target = shell.CreateShortcut(shortcut).TargetPath;
                    if (target.EndsWith("Baslat.bat", StringComparison.OrdinalIgnoreCase)) File.Delete(shortcut);
                }
                Directory.CreateDirectory(AppInfo.DataRoot);
                File.WriteAllText(marker, DateTime.Now.ToString("s"));
            }
            catch (Exception ex)
            {
                Detail("old install: " + ex.Message);
            }
        }

        async Task CreateAccountAsync()
        {
            accountError.Text = "";
            string mail = email.Text.Trim();
            // Mechanical format checks only; the Linux side checks again.
            if (!Regex.IsMatch(mail, @"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$")) { accountError.Text = T.AccountInvalidEmail; email.Focus(); return; }
            if (password.Text.Length < 8) { accountError.Text = T.AccountShortPassword; password.Focus(); return; }
            if (password.Text != password2.Text) { accountError.Text = T.AccountMismatch; password2.Focus(); return; }
            if (password.Text.IndexOfAny(new[] { '\r', '\n' }) >= 0) { accountError.Text = T.AccountShortPassword; return; }

            SetBusy(true);
            accountError.ForeColor = Muted;
            accountError.Text = T.Working;
            string input = mail + "\n" + password.Text + "\n";
            var r = await Task.Run(() => Wsl.Exec("root", new[] { "/opt/panel/bin/create-account.sh", T.Lang }, input, 5 * 60000, Detail));
            input = null;
            SetBusy(false);
            accountError.ForeColor = Red;
            switch (r.Code)
            {
                case 0:
                    password.Text = password2.Text = "";
                    accountError.Text = "";
                    SetRow(AccountStep, StepState.Done);
                    Finish();
                    break;
                case 2:
                    accountError.Text = r.Output.Contains("invalid-email") ? T.AccountInvalidEmail : T.AccountShortPassword;
                    break;
                case 3:
                    accountError.Text = T.AccountSigninFailed;
                    break;
                default:
                    accountError.Text = T.AccountFailed + " " + T.SeeDetails;
                    break;
            }
        }

        void Finish()
        {
            finished = true;
            ShowPage(donePage);
            SetPrimary(T.OpenPanel, () =>
            {
                tray.OpenPanel();
                Close();
                return Task.CompletedTask;
            });
            secondary.Text = T.Close;
            secondaryAction = null;
            tray.OnSetupComplete();
            primary.Focus();
        }

        // ---- UI helpers ------------------------------------------------------------------------------

        void ShowAccountPage()
        {
            ShowPage(accountPage);
            SetPrimary(T.CreateAccount, CreateAccountAsync);
            email.Focus();
        }

        void ShowPage(Panel page)
        {
            foreach (var p in new[] { stepsPage, accountPage, donePage }) p.Visible = p == page;
            if (page != stepsPage) progress.Visible = false;
        }

        void ShowMessage(string text, string actionLabel, Func<Task> action, bool info = false)
        {
            messagePanel.BackColor = info ? Color.FromArgb(239, 246, 255) : Color.FromArgb(254, 242, 242);
            messageText.Text = text;
            messagePanel.Visible = true;
            SetPrimary(actionLabel, action);
        }

        void HideMessage()
        {
            messagePanel.Visible = false;
            primary.Visible = false;
            primaryAction = null;
        }

        void SetPrimary(string text, Func<Task> action)
        {
            primary.Text = text;
            primaryAction = action;
            primary.Visible = true;
        }

        void SetBusy(bool on)
        {
            busy = on;
            progress.Visible = on && stepsPage.Visible;
            primary.Enabled = !on;
            secondary.Text = on ? T.Cancel : T.Close;
            UseWaitCursor = false;
        }

        void SetRow(int index, StepState state, string note = null)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => SetRow(index, state, note))); return; }
            var row = rows[index];
            row.State = state;
            switch (state)
            {
                case StepState.Pending: row.Glyph.Text = "○"; row.Glyph.ForeColor = Color.FromArgb(156, 163, 175); break;
                case StepState.Running: row.Glyph.Text = Spinner[spinFrame]; row.Glyph.ForeColor = Accent; break;
                case StepState.Done: row.Glyph.Text = "✔"; row.Glyph.ForeColor = Green; break;
                case StepState.Warning: row.Glyph.Text = "⚠"; row.Glyph.ForeColor = Amber; break;
                case StepState.Failed: row.Glyph.Text = "✖"; row.Glyph.ForeColor = Red; break;
            }
            row.Title.Font = new Font(Font, state == StepState.Running ? FontStyle.Bold : FontStyle.Regular);
            if (note != null || state == StepState.Done || state == StepState.Pending) row.Note.Text = note ?? "";
        }

        void Note(int index, string text)
        {
            if (InvokeRequired) { BeginInvoke(new Action(() => Note(index, text))); return; }
            rows[index].Note.Text = text;
        }

        void Detail(string line)
        {
            Log.Write("[setup] " + line);
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action(() => Detail2(line))); return; }
            Detail2(line);
        }

        void Detail2(string line)
        {
            if (details.IsDisposed) return;
            if (details.TextLength > 200000) details.Text = details.Text.Substring(details.TextLength - 100000);
            details.AppendText(line + Environment.NewLine);
        }

        void OnClosingWindow(object sender, FormClosingEventArgs e)
        {
            if (busy && e.CloseReason == CloseReason.UserClosing)
            {
                if (MessageBox.Show(this, T.ConfirmCancel, AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                cancel.Cancel();
            }
            spin.Stop();
        }

        TextBox Field(TableLayoutPanel form, int row, string label, bool secret)
        {
            form.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Ink, Margin = new Padding(0, 9, 16, 0) }, 0, row);
            var box = new TextBox { Width = 320, Margin = new Padding(0, 5, 0, 5), UseSystemPasswordChar = secret };
            form.Controls.Add(box, 1, row);
            return box;
        }

        static Control Rule() => new Panel { Height = 1, Dock = DockStyle.Top, BackColor = Line, Margin = Padding.Empty };

        static Control Spacer(int height) => new Panel { Height = height, Dock = DockStyle.Top };

        static Control Stack(params Control[] parts)
        {
            var stack = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = Padding.Empty, Padding = Padding.Empty };
            foreach (var part in parts)
            {
                part.Dock = DockStyle.Fill;
                stack.Controls.Add(part);
            }
            return stack;
        }
    }
}
