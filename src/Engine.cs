using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace GroundZero
{
    public class StepOutcome
    {
        public bool Failed { get; set; }
        public int Warnings { get; set; }
        public string Summary { get; set; }
    }

    public class RunSummary
    {
        public int Applied { get; set; }
        public int Failed { get; set; }
        public int Warnings { get; set; }
        public int Completed { get; set; }
        public int Total { get; set; }
        public bool Stopped { get; set; }
        public string BackupFile { get; set; }
        public SessionBackup Backup { get; set; }
    }

    public class ProcessResult
    {
        public int ExitCode { get; set; }
        public string Output { get; set; }
        public string Error { get; set; }
        public bool TimedOut { get; set; }
    }

    /// <summary>
    /// Executes the selected tweaks. Every reversible change is captured to a session
    /// backup before it is made, so it can be rolled back from the Restore page.
    /// </summary>
    public partial class Engine
    {
        public const string PowerShellExe = @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe";

        private readonly Action<string, string> _logCallback;
        private readonly object _logLock = new object();
        private StreamWriter _logWriter;
        private readonly HashSet<string> _seenReg = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _seenSvc = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _seenTask = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public string DataRoot { get; private set; }
        public string LogsDir { get; private set; }
        public string BackupsDir { get; private set; }
        public bool IsAdmin { get; private set; }
        public SessionBackup CurrentBackup { get; private set; }
        public string CurrentLogPath { get; private set; }
        public string PresetKey { get; private set; }
        public string PlanTitle { get; private set; }

        public Engine(Action<string, string> logCallback)
        {
            _logCallback = logCallback;
            IsAdmin = IsAdministrator();
            string root = IsAdmin
                ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "GroundZero")
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GroundZero");
            DataRoot = root;
            LogsDir = Path.Combine(root, "Logs");
            BackupsDir = Path.Combine(root, "Backups");
            try
            {
                Directory.CreateDirectory(LogsDir);
                Directory.CreateDirectory(BackupsDir);
            }
            catch { /* logging will still work in-memory if directories are unavailable */ }
        }

        public static bool IsAdministrator()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal p = new WindowsPrincipal(id);
                    return p.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch { return false; }
        }

        // ---------- logging ----------
        public void BeginLog(string presetKey)
        {
            lock (_logLock)
            {
                try
                {
                    string name = "session-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".log";
                    CurrentLogPath = Path.Combine(LogsDir, name);
                    _logWriter = new StreamWriter(CurrentLogPath, false, new UTF8Encoding(false));
                    _logWriter.AutoFlush = true;
                }
                catch { _logWriter = null; }
            }
            Log("INFO", "Ground Zero session started. Plan: " + presetKey + ". Administrator: " + IsAdmin + ".");
        }

        public void EndLog()
        {
            lock (_logLock)
            {
                if (_logWriter != null)
                {
                    try { _logWriter.Flush(); _logWriter.Dispose(); } catch { }
                    _logWriter = null;
                }
            }
        }

        public void Log(string level, string message)
        {
            string stamp = DateTime.Now.ToString("HH:mm:ss");
            lock (_logLock)
            {
                if (_logWriter != null)
                {
                    try { _logWriter.WriteLine("[" + stamp + "] [" + level + "] " + message); } catch { }
                }
            }
            if (_logCallback != null) _logCallback(level, message);
        }

        // ---------- session / apply ----------
        public void BeginSession(string presetKey, string planTitle, bool restorePointCreated, string restorePointDescription)
        {
            PresetKey = presetKey;
            PlanTitle = planTitle;
            _seenReg.Clear(); _seenSvc.Clear(); _seenTask.Clear();
            string id = "session-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
            CurrentBackup = new SessionBackup
            {
                Id = id,
                Timestamp = DateTime.Now.ToString("o"),
                Preset = presetKey,
                PlanTitle = planTitle,
                RestorePointCreated = restorePointCreated,
                RestorePointDescription = restorePointDescription
            };
        }

        public RunSummary ApplyPlan(List<TweakDef> tweaks, CancellationToken token,
            Action<int, TweakDef> stepStarting, Action<int, TweakDef, StepOutcome> stepFinished)
        {
            RunSummary summary = new RunSummary();
            summary.Total = tweaks.Count;
            summary.Backup = CurrentBackup;

            int index = 0;
            foreach (TweakDef tweak in tweaks)
            {
                if (token.IsCancellationRequested)
                {
                    summary.Stopped = true;
                    Log("WARN", "Stop requested. Remaining tweaks were skipped.");
                    break;
                }

                if (stepStarting != null) stepStarting(index, tweak);
                if (CurrentBackup != null) CurrentBackup.TweakIds.Add(tweak.Id);
                Log("STEP", "Applying: " + tweak.Title);

                StepOutcome outcome;
                try
                {
                    outcome = ApplyTweak(tweak);
                }
                catch (Exception ex)
                {
                    outcome = new StepOutcome { Failed = true, Summary = ex.Message };
                }

                if (outcome.Summary == null) outcome.Summary = outcome.Failed ? "Tweak failed." : "Applied.";
                if (outcome.Failed)
                {
                    summary.Failed++;
                    Log("FAIL", outcome.Summary);
                }
                else
                {
                    summary.Applied++;
                    summary.Warnings += outcome.Warnings;
                    if (outcome.Warnings > 0) Log("WARN", outcome.Summary);
                    else Log("OK", outcome.Summary);
                }
                summary.Completed = index + 1;
                summary.Backup.TweakCount = summary.Completed;

                if (CurrentBackup != null && CurrentBackup.HasRollbackData)
                {
                    try
                    {
                        summary.BackupFile = SaveBackup(CurrentBackup);
                    }
                    catch (Exception ex)
                    {
                        Log("WARN", "Could not write rollback backup: " + ex.Message);
                    }
                }

                if (stepFinished != null) stepFinished(index, tweak, outcome);
                index++;
            }

            return summary;
        }

        private StepOutcome ApplyTweak(TweakDef tweak)
        {
            StepOutcome outcome = new StepOutcome();
            List<string> parts = new List<string>();

            if (tweak.Registry.Count > 0) ApplyRegistry(tweak, outcome, parts);
            if (tweak.Services.Count > 0) ApplyServices(tweak, outcome, parts);
            if (tweak.Tasks.Count > 0) ApplyTasks(tweak, outcome, parts);
            if (tweak.Appx.Count > 0) ApplyAppx(tweak, outcome, parts);
            if (tweak.Special != SpecialAction.None) ApplySpecial(tweak, outcome, parts);

            outcome.Summary = string.Join(" · ", parts.ToArray());
            if (string.IsNullOrEmpty(outcome.Summary)) outcome.Summary = outcome.Failed ? "No action could be completed." : "Applied.";
            return outcome;
        }

        // ---------- registry ----------
        private static RegistryKey OpenBase(string hive)
        {
            RegistryHive h = hive == Catalog.LM ? RegistryHive.LocalMachine : RegistryHive.CurrentUser;
            RegistryView view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default;
            return RegistryKey.OpenBaseKey(h, view);
        }

        private static string RegValueToString(object value)
        {
            if (value == null) return null;
            byte[] bytes = value as byte[];
            if (bytes != null) return Convert.ToBase64String(bytes);
            string[] strings = value as string[];
            if (strings != null) return string.Join("\n", strings);
            if (value is int) return ((int)value).ToString(CultureInfo.InvariantCulture);
            if (value is long) return ((long)value).ToString(CultureInfo.InvariantCulture);
            return Convert.ToString(value, CultureInfo.InvariantCulture);
        }

        private void CaptureRegistry(string hive, string key, string name)
        {
            string id = hive + "|" + key + "|" + name;
            if (!_seenReg.Add(id)) return;
            RegBackup b = new RegBackup { Hive = hive, Key = key, Name = name, Existed = false };
            try
            {
                using (RegistryKey baseKey = OpenBase(hive))
                using (RegistryKey k = baseKey.OpenSubKey(key, false))
                {
                    if (k != null)
                    {
                        object v = k.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (v != null)
                        {
                            b.Existed = true;
                            b.Kind = k.GetValueKind(name).ToString();
                            b.Value = RegValueToString(v);
                        }
                    }
                }
            }
            catch { b.Existed = false; }
            CurrentBackup.Registry.Add(b);
        }

        private static RegistryValueKind ParseKind(string kind)
        {
            return (RegistryValueKind)Enum.Parse(typeof(RegistryValueKind), kind, true);
        }

        private void ApplyRegistry(TweakDef tweak, StepOutcome outcome, List<string> parts)
        {
            int written = 0, errors = 0;
            foreach (RegMutation m in tweak.Registry)
            {
                try
                {
                    CaptureRegistry(m.Hive, m.Key, m.Name);
                    using (RegistryKey baseKey = OpenBase(m.Hive))
                    using (RegistryKey k = baseKey.CreateSubKey(m.Key))
                    {
                        if (k == null) throw new InvalidOperationException("Could not open or create key.");
                        if (m.Delete)
                        {
                            k.DeleteValue(m.Name, false);
                        }
                        else
                        {
                            RegistryValueKind kind = ParseKind(m.Kind);
                            object data = m.Data;
                            if (kind == RegistryValueKind.DWord && !(data is int)) data = Convert.ToInt32(data, CultureInfo.InvariantCulture);
                            if (kind == RegistryValueKind.QWord && !(data is long)) data = Convert.ToInt64(data, CultureInfo.InvariantCulture);
                            k.SetValue(m.Name, data, kind);
                        }
                        written++;
                    }
                }
                catch (Exception ex)
                {
                    errors++;
                    Log("WARN", "Registry value could not be written (" + m.Hive + "\\" + m.Key + "\\" + m.Name + "): " + ex.Message);
                }
            }
            outcome.Warnings += errors;
            if (written > 0) parts.Add(written + (written == 1 ? " registry value" : " registry values") + " updated");
            if (errors > 0) parts.Add(errors + " registry " + (errors == 1 ? "write failed" : "writes failed"));
        }

        // ---------- services ----------
        private static bool ServiceExists(string name)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.LM))
                using (RegistryKey k = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, false))
                { return k != null; }
            }
            catch { return false; }
        }

        private static int ReadServiceStart(string name)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.LM))
                using (RegistryKey k = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, false))
                {
                    if (k == null) return -1;
                    object v = k.GetValue("Start", null);
                    if (v is int) return (int)v;
                }
            }
            catch { }
            return -1;
        }

        private void ApplyServices(TweakDef tweak, StepOutcome outcome, List<string> parts)
        {
            int disabled = 0, missing = 0, errors = 0;
            foreach (string name in tweak.Services)
            {
                if (!ServiceExists(name)) { missing++; continue; }
                if (_seenSvc.Add(name))
                {
                    CurrentBackup.Services.Add(new ServiceBackup { Name = name, Start = ReadServiceStart(name) });
                }
                try
                {
                    RunProcess("sc.exe", "stop \"" + name + "\"", 15000);
                    ProcessResult pr = RunProcess("sc.exe", "config \"" + name + "\" start= disabled", 20000);
                    if (pr.ExitCode != 0)
                    {
                        // Fall back to writing the start type directly.
                        using (RegistryKey baseKey = OpenBase(Catalog.LM))
                        using (RegistryKey k = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, true))
                        {
                            if (k == null) throw new InvalidOperationException("Service key is not writable.");
                            k.SetValue("Start", 4, RegistryValueKind.DWord);
                        }
                    }
                    disabled++;
                }
                catch (Exception ex)
                {
                    errors++;
                    Log("WARN", "Service could not be disabled (" + name + "): " + ex.Message);
                }
            }
            outcome.Warnings += errors;
            if (disabled > 0) parts.Add(disabled + (disabled == 1 ? " service disabled" : " services disabled"));
            if (missing > 0) parts.Add(missing + " not installed");
            if (errors > 0) parts.Add(errors + " service " + (errors == 1 ? "error" : "errors"));
            if (disabled == 0 && missing > 0 && errors == 0) parts.Add("skipped");
        }

        // ---------- scheduled tasks ----------
        private class TaskChangeReport
        {
            public List<string> Changed = new List<string>();
            public List<string> Missing = new List<string>();
            public List<string> Failed = new List<string>();
            public Dictionary<string, string> Errors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Disables or enables scheduled tasks. If Windows denies access (some tasks are owned by
        /// SYSTEM only), a short-lived helper task runs the same change as SYSTEM.
        /// </summary>
        private TaskChangeReport ChangeTasks(IEnumerable<string> tasks, bool disable)
        {
            TaskChangeReport report = new TaskChangeReport();
            List<string> denied = new List<string>();
            foreach (string task in tasks)
            {
                if (string.IsNullOrEmpty(task)) continue;
                ProcessResult pr = RunProcess("schtasks.exe", "/Change /TN \"" + task + "\" " + (disable ? "/Disable" : "/Enable"), 15000);
                if (pr.ExitCode == 0)
                {
                    report.Changed.Add(task);
                    continue;
                }
                string all = ((pr.Output ?? "") + " " + (pr.Error ?? "")).ToLowerInvariant();
                if (all.Contains("denied") || all.Contains("0x80070005")) denied.Add(task);
                else report.Missing.Add(task);
            }
            if (denied.Count > 0)
            {
                TaskChangeReport sys = ChangeTasksAsSystem(denied, disable);
                report.Changed.AddRange(sys.Changed);
                report.Missing.AddRange(sys.Missing);
                report.Failed.AddRange(sys.Failed);
                foreach (KeyValuePair<string, string> kv in sys.Errors) report.Errors[kv.Key] = kv.Value;
            }
            return report;
        }

        private TaskChangeReport ChangeTasksAsSystem(List<string> tasks, bool disable)
        {
            TaskChangeReport report = new TaskChangeReport();
            string tempDir = Path.Combine(DataRoot, "Temp");
            string id = Guid.NewGuid().ToString("N");
            string scriptPath = Path.Combine(tempDir, "task-" + id + ".ps1");
            string resultPath = Path.Combine(tempDir, "task-" + id + ".txt");
            string helperName = "GZ Task Helper " + id.Substring(0, 8);
            try
            {
                Directory.CreateDirectory(tempDir);
                File.WriteAllText(resultPath, "", new UTF8Encoding(false));

                StringBuilder sb = new StringBuilder();
                sb.AppendLine("$ErrorActionPreference = 'SilentlyContinue'");
                sb.AppendLine("$out = '" + resultPath.Replace("'", "''") + "'");
                sb.AppendLine("$tasks = @(" + string.Join(",", tasks.Select(t => "'" + t.Replace("'", "''") + "'").ToArray()) + ")");
                sb.AppendLine("foreach ($t in $tasks) {");
                sb.AppendLine("  $name = $t.Substring($t.LastIndexOf('\\') + 1)");
                sb.AppendLine("  $path = $t.Substring(0, $t.LastIndexOf('\\') + 1)");
                sb.AppendLine("  $task = Get-ScheduledTask -TaskPath $path -TaskName $name -ErrorAction SilentlyContinue");
                sb.AppendLine("  if (-not $task) { Add-Content -Path $out -Value ('MISSING|' + $t); continue }");
                sb.AppendLine(disable
                    ? "  try { Disable-ScheduledTask -TaskPath $path -TaskName $name -ErrorAction Stop | Out-Null; Add-Content -Path $out -Value ('OK|' + $t) } catch { Add-Content -Path $out -Value ('FAIL|' + $t + '|' + $_.Exception.Message) }"
                    : "  try { Enable-ScheduledTask -TaskPath $path -TaskName $name -ErrorAction Stop | Out-Null; Add-Content -Path $out -Value ('OK|' + $t) } catch { Add-Content -Path $out -Value ('FAIL|' + $t + '|' + $_.Exception.Message) }");
                sb.AppendLine("}");
                sb.AppendLine("Add-Content -Path $out -Value 'DONE|'");
                File.WriteAllText(scriptPath, sb.ToString(), new UTF8Encoding(true));

                string arg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + scriptPath + "\"";
                string ps =
                    "$ErrorActionPreference='SilentlyContinue'; " +
                    "$a = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument '" + arg.Replace("'", "''") + "'; " +
                    "$p = New-ScheduledTaskPrincipal -UserId 'SYSTEM' -LogonType ServiceAccount -RunLevel Highest; " +
                    "$s = New-ScheduledTaskSettingsSet -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries -ExecutionTimeLimit (New-TimeSpan -Minutes 2); " +
                    "Register-ScheduledTask -TaskName '" + helperName + "' -TaskPath '\\' -Action $a -Principal $p -Settings $s -Force | Out-Null; " +
                    "Start-ScheduledTask -TaskName '" + helperName + "' -TaskPath '\\'; " +
                    "for ($i = 0; $i -lt 120; $i++) { Start-Sleep -Milliseconds 500; if ((Test-Path '" + resultPath.Replace("'", "''") + "') -and (Select-String -Path '" + resultPath.Replace("'", "''") + "' -Pattern '^DONE\\|' -Quiet)) { break } }; " +
                    "Unregister-ScheduledTask -TaskName '" + helperName + "' -TaskPath '\\' -Confirm:$false -ErrorAction SilentlyContinue; " +
                    "Write-Output 'GZHELPER_DONE'";
                RunPowerShell(ps, 90000, null);

                if (File.Exists(resultPath))
                {
                    foreach (string raw in File.ReadAllLines(resultPath))
                    {
                        string[] parts = raw.Split(new[] { '|' }, 3);
                        if (parts.Length < 2) continue;
                        if (parts[0] == "DONE") continue;
                        if (parts[0] == "OK") report.Changed.Add(parts[1]);
                        else if (parts[0] == "MISSING") report.Missing.Add(parts[1]);
                        else
                        {
                            report.Failed.Add(parts[1]);
                            report.Errors[parts[1]] = parts.Length > 2 ? parts[2] : "Task change failed as SYSTEM.";
                        }
                    }
                }
                foreach (string t in tasks)
                {
                    if (!report.Changed.Contains(t) && !report.Missing.Contains(t) && !report.Failed.Contains(t))
                    {
                        report.Failed.Add(t);
                        report.Errors[t] = "The SYSTEM helper did not report a result.";
                    }
                }
            }
            catch (Exception ex)
            {
                foreach (string t in tasks)
                {
                    report.Failed.Add(t);
                    report.Errors[t] = ex.Message;
                }
            }
            finally
            {
                try { if (File.Exists(scriptPath)) File.Delete(scriptPath); } catch { }
                try { if (File.Exists(resultPath)) File.Delete(resultPath); } catch { }
            }
            return report;
        }

        private void ApplyTasks(TweakDef tweak, StepOutcome outcome, List<string> parts)
        {
            TaskChangeReport report = ChangeTasks(tweak.Tasks, true);
            foreach (string task in report.Changed)
            {
                if (_seenTask.Add(task)) CurrentBackup.DisabledTasks.Add(task);
            }
            foreach (KeyValuePair<string, string> kv in report.Errors)
                Log("WARN", "Scheduled task could not be changed (" + kv.Key + "): " + kv.Value);

            int disabled = report.Changed.Count, missing = report.Missing.Count, errors = report.Failed.Count;
            outcome.Warnings += errors;
            if (disabled > 0) parts.Add(disabled + (disabled == 1 ? " scheduled task disabled" : " scheduled tasks disabled"));
            if (missing > 0) parts.Add(missing + " not present");
            if (errors > 0) parts.Add(errors + " task " + (errors == 1 ? "error" : "errors"));
            if (disabled == 0 && missing > 0 && errors == 0) parts.Add("skipped");
        }

        // ---------- packages ----------
        private void ApplyAppx(TweakDef tweak, StepOutcome outcome, List<string> parts)
        {
            StringBuilder names = new StringBuilder();
            foreach (string n in tweak.Appx)
            {
                if (names.Length > 0) names.Append(",");
                names.Append("'").Append(n.Replace("'", "''")).Append("'");
            }
            string script =
                "$ErrorActionPreference = 'SilentlyContinue'; $ProgressPreference = 'SilentlyContinue'; " +
                "$names = @(" + names + "); $removed = @(); " +
                "foreach ($n in $names) { " +
                "  try { Get-AppxPackage -AllUsers -Name $n | ForEach-Object { " +
                "    $full = $_.PackageFullName; $ok = $false; " +
                "    try { Remove-AppxPackage -Package $full -AllUsers -ErrorAction Stop; $ok = $true } catch { " +
                "      try { Remove-AppxPackage -Package $full -ErrorAction Stop; $ok = $true } catch { } }; " +
                "    if ($ok) { $removed += $n } } } catch { }; " +
                "  try { Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like $n } | ForEach-Object { " +
                "    Remove-AppxProvisionedPackage -Online -PackageName $_.PackageName -ErrorAction SilentlyContinue | Out-Null } } catch { } }; " +
                "$removed | Sort-Object -Unique | ForEach-Object { Write-Output ('GZREMOVED ' + $_) }; Write-Output 'GZDONE'";

            try
            {
                ProcessResult pr = RunPowerShell(script, 300000, null);
                List<string> removed = new List<string>();
                foreach (string raw in (pr.Output ?? "").Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("GZREMOVED ", StringComparison.Ordinal))
                        removed.Add(line.Substring(10).Trim());
                }
                bool done = pr.Output != null && pr.Output.Contains("GZDONE");
                if (pr.TimedOut)
                {
                    outcome.Warnings++;
                    parts.Add("package removal timed out");
                    Log("WARN", "Package removal timed out for: " + tweak.Title);
                }
                else if (!done)
                {
                    outcome.Warnings++;
                    string err = (pr.Error ?? "").Trim();
                    if (err.Length > 160) err = err.Substring(0, 160) + "…";
                    parts.Add("package engine returned exit code " + pr.ExitCode);
                    if (err.Length > 0) Log("WARN", "PowerShell package engine: " + err.Replace("\r", " ").Replace("\n", " "));
                }

                if (removed.Count > 0)
                {
                    List<string> shortNames = removed.Take(5).Select(x => x.Replace("Microsoft.", "").Replace("microsoft.", "")).ToList();
                    string list = string.Join(", ", shortNames.ToArray());
                    if (removed.Count > 5) list += " +" + (removed.Count - 5) + " more";
                    parts.Add(removed.Count + (removed.Count == 1 ? " package removed" : " packages removed") + " (" + list + ")");
                }
                else if (pr.ExitCode == 0 && done)
                {
                    parts.Add("no matching packages installed");
                }
            }
            catch (Exception ex)
            {
                outcome.Failed = true;
                parts.Add("package removal failed: " + ex.Message);
            }
        }

        // ---------- process helpers ----------
        public static ProcessResult RunPowerShell(string script, int timeoutMs, IDictionary<string, string> env)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
            return RunProcess(PowerShellExe, "-NoLogo -NoProfile -NonInteractive -ExecutionPolicy Bypass -EncodedCommand " + encoded, timeoutMs, env);
        }

        public static ProcessResult RunProcess(string fileName, string arguments, int timeoutMs)
        {
            return RunProcess(fileName, arguments, timeoutMs, null);
        }

        public static ProcessResult RunProcess(string fileName, string arguments, int timeoutMs, IDictionary<string, string> env)
        {
            ProcessResult result = new ProcessResult();
            StringBuilder stdout = new StringBuilder();
            StringBuilder stderr = new StringBuilder();
            using (Process p = new Process())
            {
                p.StartInfo.FileName = fileName;
                p.StartInfo.Arguments = arguments;
                p.StartInfo.UseShellExecute = false;
                p.StartInfo.CreateNoWindow = true;
                p.StartInfo.RedirectStandardOutput = true;
                p.StartInfo.RedirectStandardError = true;
                if (env != null)
                {
                    foreach (KeyValuePair<string, string> kv in env) p.StartInfo.EnvironmentVariables[kv.Key] = kv.Value;
                }
                p.OutputDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) { lock (stdout) stdout.AppendLine(e.Data); } };
                p.ErrorDataReceived += delegate(object s, DataReceivedEventArgs e) { if (e.Data != null) { lock (stderr) stderr.AppendLine(e.Data); } };
                p.Start();
                p.BeginOutputReadLine();
                p.BeginErrorReadLine();
                if (!p.WaitForExit(timeoutMs))
                {
                    result.TimedOut = true;
                    try { p.Kill(); } catch { }
                    try { p.WaitForExit(2000); } catch { }
                    result.ExitCode = -1;
                }
                else
                {
                    p.WaitForExit(); // flush async output handlers
                    result.ExitCode = p.ExitCode;
                }
            }
            lock (stdout) result.Output = stdout.ToString();
            lock (stderr) result.Error = stderr.ToString();
            return result;
        }

        public static void KillProcesses(string[] names)
        {
            foreach (string name in names)
            {
                try
                {
                    foreach (Process p in Process.GetProcessesByName(name))
                    {
                        try { p.Kill(); } catch { }
                        try { p.WaitForExit(2000); } catch { }
                        try { p.Dispose(); } catch { }
                    }
                }
                catch { }
            }
        }

        // ---------- backup persistence ----------
        public string SaveBackup(SessionBackup backup)
        {
            Directory.CreateDirectory(BackupsDir);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 16 * 1024 * 1024;
            string json = ser.Serialize(backup);
            string path = Path.Combine(BackupsDir, backup.Id + ".json");
            File.WriteAllText(path, json, new UTF8Encoding(false));
            return path;
        }

        public List<SessionBackup> LoadBackups()
        {
            List<SessionBackup> list = new List<SessionBackup>();
            try
            {
                if (!Directory.Exists(BackupsDir)) return list;
                JavaScriptSerializer ser = new JavaScriptSerializer();
                ser.MaxJsonLength = 16 * 1024 * 1024;
                foreach (string file in Directory.GetFiles(BackupsDir, "session-*.json"))
                {
                    try
                    {
                        SessionBackup b = ser.Deserialize<SessionBackup>(File.ReadAllText(file));
                        if (b != null && !string.IsNullOrEmpty(b.Id)) list.Add(b);
                    }
                    catch { }
                }
            }
            catch { }
            list.Sort((a, b) => string.Compare(b.Timestamp, a.Timestamp, StringComparison.Ordinal));
            return list;
        }

        public void MarkBackupRolledBack(SessionBackup backup)
        {
            backup.RolledBack = true;
            SaveBackup(backup);
        }
    }
}
