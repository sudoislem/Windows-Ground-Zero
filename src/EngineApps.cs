using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace GroundZero
{
    public class AppsResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public List<string> Errors { get; private set; }
        public AppsResult() { Errors = new List<string>(); }
    }

    public class PowerShellPolicyInfo
    {
        public bool Allowed { get; set; }
        public string Policy { get; set; }
        public string Message { get; set; }
    }

    /// <summary>winget setup, app installs and PowerShell launch helpers.</summary>
    public partial class Engine
    {
        // ---------- winget ----------
        public string GetWingetVersion()
        {
            try
            {
                ProcessResult pr = RunProcess("winget.exe", "--version", 15000);
                string v = ParseVersion(pr.ExitCode == 0 ? pr.Output : "");
                if (v.Length > 0) return v;
            }
            catch { }
            try
            {
                ProcessResult pr = RunPowerShell("$w = Get-Command winget -ErrorAction SilentlyContinue; if ($w) { & winget --version }", 30000, null);
                return ParseVersion(pr.Output);
            }
            catch { return ""; }
        }

        private static string ParseVersion(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = StripAnsi(raw).Trim();
                Match m = Regex.Match(line, @"^v?(\d+\.\d+\S*)");
                if (m.Success) return m.Groups[1].Value;
            }
            return "";
        }

        public bool IsWingetAvailable()
        {
            return GetWingetVersion().Length > 0;
        }

        public AppsResult SetupWinget()
        {
            AppsResult r = new AppsResult();
            if (!IsAdmin) { r.Errors.Add("Administrator access is required."); return r; }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("$ErrorActionPreference = 'Continue'; $ProgressPreference = 'SilentlyContinue'");
            sb.AppendLine("try { [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12 } catch { }");
            sb.AppendLine("try { Install-PackageProvider -Name NuGet -Force -ErrorAction Stop | Out-Null; Write-Output 'GZWINGET_OK NuGet' } catch { Write-Output ('GZWINGET_ERR NuGet: ' + $_.Exception.Message) }");
            sb.AppendLine("try { Install-Module -Name Microsoft.WinGet.Client -Force -Repository PSGallery -Confirm:$false -ErrorAction Stop; Write-Output 'GZWINGET_OK WinGetClient' } catch { Write-Output ('GZWINGET_ERR WinGetClient: ' + $_.Exception.Message) }");
            sb.AppendLine("try { Repair-WinGetPackageManager -AllUsers -Force -Latest -ErrorAction Stop; Write-Output 'GZWINGET_OK Repair' } catch { Write-Output ('GZWINGET_ERR Repair: ' + $_.Exception.Message) }");
            sb.AppendLine("Write-Output 'GZWINGET_DONE'");

            ProcessResult pr;
            try { pr = RunPowerShell(sb.ToString(), 600000, null); }
            catch (Exception ex)
            {
                r.Message = "winget setup could not start: " + ex.Message;
                r.Errors.Add(ex.Message);
                return r;
            }

            foreach (string raw in (pr.Output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = StripAnsi(raw).Trim();
                if (line.StartsWith("GZWINGET_ERR ", StringComparison.Ordinal))
                    r.Errors.Add(line.Substring("GZWINGET_ERR ".Length).Trim());
            }

            string version = GetWingetVersion();
            r.Success = version.Length > 0;
            if (r.Success)
            {
                r.Message = "winget is ready (version " + version + ")." +
                            (r.Errors.Count > 0 ? " Some setup steps reported notes; the Activity log has the details." : "");
            }
            else if (pr.TimedOut)
            {
                r.Message = "winget setup timed out. Check your internet connection and try again.";
            }
            else
            {
                r.Message = "winget is still not available after setup. The Activity log has the PowerShell messages.";
                if (r.Errors.Count == 0) r.Errors.Add("winget --version did not answer after setup (exit code " + pr.ExitCode + ").");
            }
            return r;
        }

        public AppsResult InstallApp(AppDef app, bool silent)
        {
            AppsResult r = new AppsResult();
            if (app == null) { r.Message = "No app selected."; return r; }
            if (!IsWingetAvailable()) { r.Message = "winget is not installed."; return r; }

            ProcessResult pr;
            try { pr = RunProcess("winget.exe", AppsCatalog.BuildInstallArgs(app, silent), 900000); }
            catch (Exception ex)
            {
                r.Message = "winget could not start: " + ex.Message;
                r.Errors.Add(ex.Message);
                return r;
            }
            string output = (pr.Output ?? "") + "\n" + (pr.Error ?? "");
            string lower = StripAnsi(output).ToLowerInvariant();

            if (pr.TimedOut)
            {
                r.Message = "winget timed out.";
                r.Errors.Add(LastMeaningfulLine(output));
                return r;
            }
            if (pr.ExitCode == 0)
            {
                r.Success = true;
                r.Message = "Installed";
                return r;
            }
            if (LooksAlreadyInstalled(lower))
            {
                r.Success = true;
                r.Message = "Already installed";
                return r;
            }
            if (silent)
            {
                // Some installers (games, store apps) do not accept --silent. Retry with the normal installer UI.
                try
                {
                    ProcessResult retry = RunProcess("winget.exe", AppsCatalog.BuildInstallArgs(app, false), 900000);
                    string retryOutput = (retry.Output ?? "") + "\n" + (retry.Error ?? "");
                    if (!retry.TimedOut && retry.ExitCode == 0)
                    {
                        r.Success = true;
                        r.Message = "Installed";
                        return r;
                    }
                    if (retry.TimedOut || retry.ExitCode != 0)
                    {
                        if (LooksAlreadyInstalled(StripAnsi(retryOutput).ToLowerInvariant()))
                        {
                            r.Success = true;
                            r.Message = "Already installed";
                            return r;
                        }
                        if (retry.TimedOut) output += "\n" + retryOutput;
                        else output = retryOutput;
                    }
                }
                catch { }
            }

            r.Message = "Failed (winget exit code " + pr.ExitCode + ")";
            string detail = LastMeaningfulLine(output);
            if (detail.Length > 0) r.Errors.Add(detail);
            return r;
        }

        private static bool LooksAlreadyInstalled(string lowerOutput)
        {
            return lowerOutput.Contains("already installed")
                || lowerOutput.Contains("found an existing package")
                || lowerOutput.Contains("no newer package versions are available")
                || lowerOutput.Contains("no applicable update found")
                || lowerOutput.Contains("no available upgrade found");
        }

        private static string LastMeaningfulLine(string output)
        {
            if (string.IsNullOrEmpty(output)) return "";
            string[] lines = StripAnsi(output).Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = lines.Length - 1; i >= 0; i--)
            {
                string line = lines[i].Trim();
                if (line.Length == 0) continue;
                if (line.StartsWith("GZ", StringComparison.Ordinal)) continue;
                if (Regex.IsMatch(line, @"^[\s\-\\|/]+$")) continue; // progress bar
                if (line.StartsWith("-", StringComparison.Ordinal) || line.StartsWith("\\", StringComparison.Ordinal) || line.StartsWith("|", StringComparison.Ordinal) || line.StartsWith("/", StringComparison.Ordinal)) continue;
                return line.Length > 220 ? line.Substring(0, 220) + "…" : line;
            }
            return "";
        }

        private static string StripAnsi(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            return Regex.Replace(text, @"\x1B\[[0-9;?]*[ -/]*[@-~]", "");
        }

        // ----- installed state -----
        private string AppsStatePath
        {
            get { return Path.Combine(DataRoot, "Apps", "installed.txt"); }
        }

        private HashSet<string> LoadInstalledAppIds()
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(AppsStatePath))
                {
                    foreach (string line in File.ReadAllLines(AppsStatePath))
                    {
                        string id = line.Trim();
                        if (id.Length > 0) ids.Add(id);
                    }
                }
            }
            catch { }
            return ids;
        }

        public void MarkAppInstalled(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return;
            try
            {
                HashSet<string> ids = LoadInstalledAppIds();
                if (!ids.Add(id.Trim())) return;
                Directory.CreateDirectory(Path.GetDirectoryName(AppsStatePath));
                File.WriteAllLines(AppsStatePath, ids.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToArray(), new UTF8Encoding(false));
            }
            catch { }
        }

        /// <summary>App IDs that are installed, from the local state file plus one winget list call.</summary>
        public HashSet<string> GetInstalledAppIds()
        {
            HashSet<string> ids = LoadInstalledAppIds();
            try
            {
                ProcessResult pr = RunProcess("winget.exe", "list --accept-source-agreements --disable-interactivity", 90000);
                string text = StripAnsi(pr.Output ?? "");
                if (text.Length > 0)
                {
                    foreach (AppDef app in AppsCatalog.Apps)
                    {
                        if (Regex.IsMatch(text, @"(?i)(?<![A-Za-z0-9_.\-])" + Regex.Escape(app.Id) + @"(?![A-Za-z0-9_.\-])"))
                            ids.Add(app.Id);
                    }
                }
            }
            catch { }
            return ids;
        }

        // ---------- PowerShell script policy / activation launcher ----------
        public static bool IsPolicyAllowingScripts(string policy)
        {
            if (string.IsNullOrEmpty(policy)) return false;
            return policy.Equals("Unrestricted", StringComparison.OrdinalIgnoreCase)
                || policy.Equals("RemoteSigned", StringComparison.OrdinalIgnoreCase)
                || policy.Equals("Bypass", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Runs a command in Windows PowerShell without -ExecutionPolicy Bypass, so the real
        /// execution policy is reported and can be changed even while scripts are blocked.
        /// </summary>
        private static ProcessResult RunPowerShellHost(string script, int timeoutMs)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            return RunProcess(PowerShellExe, "-NoLogo -NoProfile -NonInteractive -EncodedCommand " + encoded, timeoutMs, null);
        }

        /// <summary>
        /// Reads the persistent execution policy scopes (MachinePolicy, UserPolicy, CurrentUser,
        /// LocalMachine) in precedence order. The Process scope is ignored so a caller that was
        /// started with -ExecutionPolicy Bypass does not hide the real saved policy.
        /// </summary>
        public static PowerShellPolicyInfo GetPowerShellPolicy()
        {
            PowerShellPolicyInfo info = new PowerShellPolicyInfo();
            try
            {
                string script =
                    "$vals = @('MachinePolicy','UserPolicy','CurrentUser','LocalMachine') | ForEach-Object { (Get-ExecutionPolicy -Scope $_).ToString() }; " +
                    "Write-Output ('GZPOLICY|' + ($vals -join '|'))";
                ProcessResult pr = RunPowerShellHost(script, 30000);
                string line = FindMarker(pr.Output, "GZPOLICY|");
                if (line != null)
                {
                    string[] parts = line.Split('|');
                    string effective = "Undefined";
                    for (int i = 1; i < parts.Length && i <= 4; i++)
                    {
                        string value = parts[i].Trim();
                        if (value.Length > 0 && !value.Equals("Undefined", StringComparison.OrdinalIgnoreCase))
                        {
                            effective = value;
                            break;
                        }
                    }
                    if (effective.Equals("Undefined", StringComparison.OrdinalIgnoreCase)) effective = "Restricted";
                    info.Policy = effective;
                    info.Allowed = IsPolicyAllowingScripts(effective);
                    if (info.Allowed)
                        info.Message = "PowerShell scripts are allowed (policy: " + effective + ").";
                    else
                        info.Message = "PowerShell scripts are blocked (policy: " + effective + ").";
                    return info;
                }
            }
            catch { }
            info.Policy = "";
            info.Allowed = false;
            info.Message = "Could not read the PowerShell execution policy.";
            return info;
        }

        public static PowerShellPolicyInfo AllowPowerShellScripts()
        {
            PowerShellPolicyInfo before = GetPowerShellPolicy();
            if (before.Allowed) return before;

            string error = null;
            try
            {
                string script =
                    "$ErrorActionPreference = 'Stop'; try { " +
                    "Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned -Force -ErrorAction Stop; " +
                    "Write-Output ('GZPOLICY_OK|' + (Get-ExecutionPolicy).ToString()) " +
                    "} catch { Write-Output ('GZPOLICY_ERR|' + $_.Exception.Message) }";
                ProcessResult pr = RunPowerShellHost(script, 30000);
                string errLine = FindMarker(pr.Output, "GZPOLICY_ERR|");
                if (errLine != null)
                {
                    string[] parts = errLine.Split('|');
                    if (parts.Length > 1) error = parts[1].Trim();
                }
            }
            catch (Exception ex) { error = ex.Message; }

            PowerShellPolicyInfo after = GetPowerShellPolicy();
            if (!after.Allowed)
            {
                after.Message = "PowerShell scripts are still blocked." + (string.IsNullOrEmpty(error) ? "" : " " + error) +
                                " A group policy may override the per-user setting.";
            }
            return after;
        }

        private static string FindMarker(string text, string marker)
        {
            if (string.IsNullOrEmpty(text)) return null;
            foreach (string raw in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string line = raw.Trim();
                if (line.StartsWith(marker, StringComparison.Ordinal)) return line;
            }
            return null;
        }

        public static string BuildPowerShellArguments(string command)
        {
            string args = "-NoLogo -NoExit -ExecutionPolicy Bypass";
            if (!string.IsNullOrEmpty(command))
                args += " -Command \"" + command.Replace("\"", "\\\"") + "\"";
            return args;
        }

        /// <summary>Opens a visible Windows PowerShell window. It stays open after the command ends.</summary>
        public static bool OpenPowerShellWithCommand(string command, out string error)
        {
            error = null;
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = PowerShellExe;
                psi.Arguments = BuildPowerShellArguments(command);
                psi.UseShellExecute = true;
                psi.WindowStyle = ProcessWindowStyle.Normal;
                psi.WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                Process.Start(psi);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
