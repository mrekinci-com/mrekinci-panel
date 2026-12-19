using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace PanelApp
{
    // "Başka hesaba terminal aç": gives another panel account the Claude terminal (its own session and
    // project folders; optionally its own Claude login). The password goes to Linux through standard input.
    sealed class TerminalAccountForm : Form
    {
        static readonly Color Accent = Color.FromArgb(37, 99, 235);
        static readonly Color Ink = Color.FromArgb(17, 24, 39);
        static readonly Color Muted = Color.FromArgb(107, 114, 128);
        static readonly Color Red = Color.FromArgb(220, 38, 38);
        static readonly Color Green = Color.FromArgb(22, 163, 74);

        readonly TextBox email, password;
        readonly CheckBox separate;
        readonly Label result;
        readonly Button primary, secondary;
        bool busy, done;

        public TerminalAccountForm()
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.75F);
            Text = AppInfo.Name;
            Icon = AppInfo.LoadIcon(new Size(32, 32));
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.White;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var layout = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(24, 20, 24, 16) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            var title = new Label { Text = T.TermTitle, AutoSize = true, ForeColor = Ink, Font = new Font("Segoe UI Semibold", 12F), Margin = new Padding(0, 0, 0, 6) };
            var text = new Label { Text = T.TermText, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(470, 0), Margin = new Padding(0, 0, 0, 14) };
            layout.Controls.Add(title, 0, 0);
            layout.SetColumnSpan(title, 2);
            layout.Controls.Add(text, 0, 1);
            layout.SetColumnSpan(text, 2);
            email = Field(layout, 2, T.Email, false);
            password = Field(layout, 3, T.Password, true);
            separate = new CheckBox { Text = T.TermSeparate, AutoSize = true, MaximumSize = new Size(360, 0), Margin = new Padding(0, 8, 0, 4) };
            layout.Controls.Add(separate, 1, 4);
            var hint = new Label { Text = T.TermSeparateHint, AutoSize = true, ForeColor = Muted, MaximumSize = new Size(340, 0), Margin = new Padding(18, 0, 0, 6) };
            layout.Controls.Add(hint, 1, 5);
            result = new Label { AutoSize = true, ForeColor = Red, MaximumSize = new Size(360, 0), Margin = new Padding(0, 6, 0, 6) };
            layout.Controls.Add(result, 1, 6);

            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, 10, 0, 0) };
            primary = new Button
            {
                Text = T.TermButton, AutoSize = true, MinimumSize = new Size(140, 34), FlatStyle = FlatStyle.Flat,
                BackColor = Accent, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 9.75F), Margin = new Padding(8, 0, 0, 0),
            };
            primary.FlatAppearance.BorderSize = 0;
            secondary = new Button { Text = T.Close, AutoSize = true, MinimumSize = new Size(100, 34), FlatStyle = FlatStyle.Flat, Margin = Padding.Empty };
            primary.Click += async (s, e) => { if (done) Close(); else await SubmitAsync(); };
            secondary.Click += (s, e) => Close();
            buttons.Controls.Add(primary);
            buttons.Controls.Add(secondary);
            layout.Controls.Add(buttons, 0, 7);
            layout.SetColumnSpan(buttons, 2);
            Controls.Add(layout);
            AcceptButton = primary;
            FormClosing += (s, e) => { if (busy) e.Cancel = true; };
            ResumeLayout(false);
            PerformLayout();
        }

        async Task SubmitAsync()
        {
            result.ForeColor = Red;
            result.Text = "";
            string mail = email.Text.Trim();
            // Mechanical format checks only; the Linux side checks again.
            if (!Regex.IsMatch(mail, @"^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}$")) { result.Text = T.AccountInvalidEmail; email.Focus(); return; }
            if (password.Text.Length == 0 || password.Text.IndexOfAny(new[] { '\r', '\n' }) >= 0) { result.Text = T.TermNoPassword; password.Focus(); return; }

            busy = true;
            primary.Enabled = secondary.Enabled = false;
            result.ForeColor = Muted;
            result.Text = T.Working;
            string mode = separate.Checked ? "separate" : "shared";
            string input = mail + "\n" + password.Text + "\n";
            var r = await Task.Run(() => Wsl.Exec("root", new[] { "/opt/panel/bin/enable-terminal.sh", mode }, input, 5 * 60000,
                line => Log.Write("[terminal-account] " + line)));
            input = null;
            busy = false;
            primary.Enabled = secondary.Enabled = true;
            result.ForeColor = Red;
            switch (r.Code)
            {
                case 0:
                    password.Text = "";
                    result.ForeColor = Green;
                    result.Text = separate.Checked ? T.TermDoneSeparate : T.TermDone;
                    primary.Text = T.Close;
                    secondary.Visible = false;
                    done = true;
                    break;
                case 2:
                    result.Text = r.Output.Contains("invalid-email") ? T.AccountInvalidEmail : T.TermNoPassword;
                    break;
                case 3:
                    result.Text = T.TermSigninFailed;
                    break;
                default:
                    result.Text = (Wsl.Explain(r.Output) ?? T.TermFailed) + " " + T.TermSeeLog;
                    break;
            }
        }

        static TextBox Field(TableLayoutPanel layout, int row, string label, bool secret)
        {
            layout.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Ink, Margin = new Padding(0, 9, 16, 0) }, 0, row);
            var box = new TextBox { Width = 320, Margin = new Padding(0, 5, 0, 5), UseSystemPasswordChar = secret };
            layout.Controls.Add(box, 1, row);
            return box;
        }
    }
}
