using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;

namespace PanelApp
{
    sealed class WslResult
    {
        public int Code;
        public string Output = "";
        public bool TimedOut;
    }

    // Everything Panel.exe does in Linux goes through wsl.exe without a console window.
    static class Wsl
    {
        public static string Exe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "wsl.exe");

        public static WslResult Run(IList<string> args, string stdin = null, int timeoutMs = 600000,
            Action<string> onLine = null, CancellationToken cancel = default(CancellationToken))
        {
            var result = new WslResult();
            if (!File.Exists(Exe))
            {
                result.Code = -2;
                result.Output = "wsl.exe not found";
                return result;
            }
            var psi = new ProcessStartInfo(Exe, string.Join(" ", args.Select(Quote)))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                RedirectStandardInput = stdin != null,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };
            psi.EnvironmentVariables["WSL_UTF8"] = "1";  // wsl.exe's own messages in UTF-8, not UTF-16
            var text = new StringBuilder();
            var gate = new object();
            using (var process = new Process { StartInfo = psi })
            {
                DataReceivedEventHandler collect = (sender, e) =>
                {
                    if (e.Data == null) return;
                    string line = e.Data.Replace("\0", "");
                    lock (gate) text.AppendLine(line);
                    onLine?.Invoke(line);
                };
                process.OutputDataReceived += collect;
                process.ErrorDataReceived += collect;
                process.Start();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
                if (stdin != null)
                {
                    try
                    {
                        byte[] bytes = new UTF8Encoding(false).GetBytes(stdin);
                        process.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                        process.StandardInput.Close();
                    }
                    catch (IOException)
                    {
                        // The program ended before reading its input; its exit code tells the rest.
                    }
                }
                DateTime deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                bool stopped = false;
                while (!process.WaitForExit(250))
                {
                    if (cancel.IsCancellationRequested || DateTime.UtcNow > deadline)
                    {
                        result.TimedOut = !cancel.IsCancellationRequested;
                        try { process.Kill(); } catch { }
                        stopped = true;
                        break;
                    }
                }
                process.WaitForExit();
                result.Code = stopped ? -1 : process.ExitCode;
            }
            lock (gate) result.Output = text.ToString();
            return result;
        }

        public static WslResult Exec(string user, IList<string> command, string stdin = null, int timeoutMs = 600000,
            Action<string> onLine = null, CancellationToken cancel = default(CancellationToken))
        {
            var args = new List<string> { "-d", AppInfo.Distro, "-u", user, "--exec" };
            args.AddRange(command);
            return Run(args, stdin, timeoutMs, onLine, cancel);
        }

        // Store WSL (the one that supports systemd) answers --version.
        public static bool IsInstalled() => Run(new[] { "--version" }, null, 60000).Code == 0;

        public static List<string> Distros()
        {
            var r = Run(new[] { "--list", "--quiet" }, null, 60000);
            if (r.Code != 0) return new List<string>();
            return r.Output.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }

        public static bool DistroExists() =>
            Distros().Any(d => string.Equals(d, AppInfo.Distro, StringComparison.OrdinalIgnoreCase));

        // key=value lines from /opt/panel/bin/status.sh (an empty map when Linux does not answer).
        public static Dictionary<string, string> Status()
        {
            var r = Exec("root", new[] { "/opt/panel/bin/status.sh" }, null, 180000);
            var map = new Dictionary<string, string>();
            foreach (string line in r.Output.Split('\n'))
            {
                int i = line.IndexOf('=');
                if (i > 0) map[line.Substring(0, i).Trim()] = line.Substring(i + 1).Trim();
            }
            return map;
        }

        public static string Get(Dictionary<string, string> status, string key) =>
            status.TryGetValue(key, out string value) ? value : "";

        public static Process StartKeepAlive()
        {
            // WSL stops a Linux environment when no Windows program uses it; this hidden process keeps it running.
            var psi = new ProcessStartInfo(Exe, "-d " + AppInfo.Distro + " -u panel --exec /bin/sleep infinity")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            return Process.Start(psi);
        }

        public static bool Healthy()
        {
            try
            {
                var request = (HttpWebRequest)WebRequest.Create(AppInfo.HealthUrl);
                request.Timeout = 2500;
                request.ReadWriteTimeout = 2500;
                request.Proxy = null;
                using (var response = (HttpWebResponse)request.GetResponse())
                    return response.StatusCode == HttpStatusCode.OK;
            }
            catch
            {
                return false;
            }
        }

        // Runs a Windows program with administrator rights (UAC). -2 = the user said no.
        public static int RunElevated(string file, string arguments)
        {
            try
            {
                var psi = new ProcessStartInfo(file, arguments)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                    WindowStyle = ProcessWindowStyle.Hidden,
                };
                using (var process = Process.Start(psi))
                {
                    process.WaitForExit();
                    return process.ExitCode;
                }
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return -2;
            }
        }

        public static string ToLinuxPath(string windowsPath)
        {
            string full = Path.GetFullPath(windowsPath);
            return "/mnt/" + char.ToLowerInvariant(full[0]) + full.Substring(2).Replace('\\', '/');
        }

        // Friendly text for known WSL / panel error codes in a command's output; null when unknown.
        public static string Explain(string output)
        {
            string o = output ?? "";
            if (Has(o, "0x80370102", "HCS_E_HYPERV_NOT_INSTALLED")) return T.ErrVirtualization;
            if (Has(o, "0x80370114", "0x8007019e", "0x800701bc")) return T.ErrRestartForWsl;
            if (Has(o, "0x80070070", "ERROR_DISK_FULL", "0x80070008")) return T.ErrDiskFull;
            if (Has(o, "port-in-use")) return T.ErrPortInUse;
            if (Has(o, "systemd is not running")) return T.ErrWslOld;
            if (Has(o, "Could not resolve host", "Temporary failure in name resolution", "ENOTFOUND", "EAI_AGAIN"))
                return T.ErrNoInternet;
            return null;
        }

        static bool Has(string text, params string[] parts) =>
            parts.Any(p => text.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0);

        // Standard Windows command-line quoting (CommandLineToArgvW rules).
        public static string Quote(string arg)
        {
            if (arg.Length > 0 && arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\')
                {
                    backslashes++;
                    continue;
                }
                if (c == '"')
                {
                    sb.Append('\\', backslashes * 2 + 1).Append('"');
                }
                else
                {
                    sb.Append('\\', backslashes).Append(c);
                }
                backslashes = 0;
            }
            sb.Append('\\', backslashes * 2).Append('"');
            return sb.ToString();
        }
    }
}
