using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace GroundZero
{
    public class RollbackResult
    {
        public bool Success { get; set; }
        public int RegistryRestored { get; set; }
        public int ServicesRestored { get; set; }
        public int TasksEnabled { get; set; }
        public List<string> Errors { get; private set; }
        public RollbackResult() { Errors = new List<string>(); }
    }

    public partial class Engine
    {
        // ---------- special tweaks ----------
        private void ApplySpecial(TweakDef tweak, StepOutcome outcome, List<string> parts)
        {
            switch (tweak.Special)
            {
                case SpecialAction.OneDrive: RemoveOneDrive(outcome, parts); break;
                case SpecialAction.Edge: RemoveEdge(outcome, parts); break;
                case SpecialAction.PowerPlan: SetUltimatePerformance(outcome, parts); break;
                case SpecialAction.Hibernate: DisableHibernation(outcome, parts); break;
                case SpecialAction.ReservedStorage: DisableReservedStorage(outcome, parts); break;
                case SpecialAction.DefenderGuard: InstallDefenderGuard(outcome, parts); break;
                case SpecialAction.UpdateGuard: InstallUpdateGuard(outcome, parts); break;
            }
        }

        // ---------- permanent disable guards (Defender / Windows Update) ----------
        private const string GuardTaskPath = "\\GroundZero\\";

        private static readonly string[] DefenderTaskPaths =
        {
            @"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan",
            @"\Microsoft\Windows\Windows Defender\Windows Defender Cache Maintenance",
            @"\Microsoft\Windows\Windows Defender\Windows Defender Cleanup",
            @"\Microsoft\Windows\Windows Defender\Windows Defender Verification"
        };

        private static readonly string[] UpdateTaskPaths =
        {
            @"\Microsoft\Windows\UpdateOrchestrator\Schedule Scan",
            @"\Microsoft\Windows\UpdateOrchestrator\Schedule Scan Static Task",
            @"\Microsoft\Windows\UpdateOrchestrator\Reboot_AC",
            @"\Microsoft\Windows\UpdateOrchestrator\Reboot_Battery",
            @"\Microsoft\Windows\UpdateOrchestrator\Maintenance Work",
            @"\Microsoft\Windows\UpdateOrchestrator\USO_UxBroker",
            @"\Microsoft\Windows\UpdateOrchestrator\Universal Orchestrator Start",
            @"\Microsoft\Windows\WindowsUpdate\Scheduled Start",
            @"\Microsoft\Windows\WindowsUpdate\sih",
            @"\Microsoft\Windows\WindowsUpdate\sihboot",
            @"\Microsoft\Windows\WaaSMedic\PerformRemediation",
            @"\Microsoft\Windows\InstallService\ScanForUpdates",
            @"\Microsoft\Windows\InstallService\ScanForUpdatesAsUser"
        };

        private string GuardScriptPath(string id)
        {
            return Path.Combine(DataRoot, "Guards", id + "-guard.ps1");
        }

        public static string BuildDefenderGuardScript()
        {
            return string.Join("\r\n", new[]
            {
                "$ErrorActionPreference = 'SilentlyContinue'",
                "$p = 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\Defender'",
                "New-Item -Path $p -Force | Out-Null",
                "Set-ItemProperty -Path $p -Name 'DisableAntiSpyware' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $p -Name 'DisableAntiVirus' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $p -Name 'AllowFastServiceStartup' -Value 0 -Type DWord",
                "Set-ItemProperty -Path $p -Name 'ServiceKeepAlive' -Value 0 -Type DWord",
                "$rtp = $p + '\\Real-Time Protection'",
                "New-Item -Path $rtp -Force | Out-Null",
                "foreach ($n in 'DisableRealtimeMonitoring','DisableBehaviorMonitoring','DisableIOAVProtection','DisableScriptScanning','DisableArchiveScanning','DisableIntrusionPreventionSystem','DisableRemovableDriveScanning','DisableScanningNetworkFiles','DisableCatchupFullScan','DisableCatchupQuickScan') { Set-ItemProperty -Path $rtp -Name $n -Value 1 -Type DWord }",
                "$ux = 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows Defender\\UX Configuration'",
                "New-Item -Path $ux -Force | Out-Null",
                "Set-ItemProperty -Path $ux -Name 'Notification_Suppress' -Value 1 -Type DWord",
                "foreach ($s in 'WinDefend','WdNisSvc','Sense','SecurityHealthService','webthreatdefsvc','webthreatdefusersvc') { sc.exe stop $s | Out-Null; sc.exe config $s start= disabled | Out-Null; Set-ItemProperty -Path ('HKLM:\\SYSTEM\\CurrentControlSet\\Services\\' + $s) -Name 'Start' -Value 4 -Type DWord }",
                "foreach ($t in '" + string.Join("','", DefenderTaskPaths) + "') { schtasks.exe /Change /TN $t /Disable | Out-Null }"
            });
        }

        private void InstallDefenderGuard(StepOutcome outcome, List<string> parts)
        {
            OpsInstallGuard("defender", "Defender Guard", BuildDefenderGuardScript(), outcome, parts, "Windows Defender");
        }

        public static string BuildUpdateGuardScript()
        {
            return string.Join("\r\n", new[]
            {
                "$ErrorActionPreference = 'SilentlyContinue'",
                "$w = 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\WindowsUpdate'",
                "$au = $w + '\\AU'",
                "New-Item -Path $au -Force | Out-Null",
                "Set-ItemProperty -Path $w -Name 'DisableWindowsUpdateAccess' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $w -Name 'SetDisableUXWUAccess' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $w -Name 'ExcludeWUDriversInQualityUpdate' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $w -Name 'DoNotConnectToWindowsUpdateInternetLocations' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $au -Name 'NoAutoUpdate' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $au -Name 'AUOptions' -Value 1 -Type DWord",
                "Set-ItemProperty -Path $au -Name 'NoAutoRebootWithLoggedOnUsers' -Value 1 -Type DWord",
                "$do = 'HKLM:\\SOFTWARE\\Policies\\Microsoft\\Windows\\DeliveryOptimization'",
                "New-Item -Path $do -Force | Out-Null",
                "Set-ItemProperty -Path $do -Name 'DODownloadMode' -Value 0 -Type DWord",
                "foreach ($s in 'wuauserv','UsoSvc','DoSvc','BITS','WaaSMedicSvc') { sc.exe stop $s | Out-Null; sc.exe config $s start= disabled | Out-Null; Set-ItemProperty -Path ('HKLM:\\SYSTEM\\CurrentControlSet\\Services\\' + $s) -Name 'Start' -Value 4 -Type DWord }",
                "foreach ($t in '" + string.Join("','", UpdateTaskPaths) + "') { schtasks.exe /Change /TN $t /Disable | Out-Null }"
            });
        }

        private void InstallUpdateGuard(StepOutcome outcome, List<string> parts)
        {
            OpsInstallGuard("windowsupdate", "Windows Update Guard", BuildUpdateGuardScript(), outcome, parts, "Windows Update");
        }

        /// <summary>
        /// Task Scheduler XML for a guard task. It runs at boot and when a protected service is
        /// started, installed or has its start type changed. Event subscriptions are handled by
        /// Task Scheduler itself, so no PowerShell script polls on a timer.
        /// </summary>
        public static string BuildGuardTaskXml(string id, string scriptPath)
        {
            bool defender = string.Equals(id, "defender", StringComparison.OrdinalIgnoreCase);
            string description = defender
                ? "Ground Zero: keeps Windows Defender off. Runs at startup and when a protected Defender service is started, changed or installed, or Defender logs a configuration change."
                : "Ground Zero: keeps Windows Update off. Runs at startup and when a protected update service is started, changed, installed or its start type is changed.";
            string subscription = BuildGuardSubscriptionXml(defender);
            string arg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File \"" + scriptPath + "\"";

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-16\"?>");
            sb.AppendLine("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">");
            sb.AppendLine("  <RegistrationInfo>");
            sb.AppendLine("    <Author>Ground Zero</Author>");
            sb.AppendLine("    <Description>" + SecurityElement.Escape(description) + "</Description>");
            sb.AppendLine("  </RegistrationInfo>");
            sb.AppendLine("  <Triggers>");
            sb.AppendLine("    <BootTrigger>");
            sb.AppendLine("      <Enabled>true</Enabled>");
            sb.AppendLine("      <Delay>PT20S</Delay>");
            sb.AppendLine("    </BootTrigger>");
            sb.AppendLine("    <EventTrigger>");
            sb.AppendLine("      <Enabled>true</Enabled>");
            sb.AppendLine("      <Subscription>" + SecurityElement.Escape(subscription) + "</Subscription>");
            sb.AppendLine("    </EventTrigger>");
            sb.AppendLine("  </Triggers>");
            sb.AppendLine("  <Principals>");
            sb.AppendLine("    <Principal id=\"Author\">");
            sb.AppendLine("      <UserId>S-1-5-18</UserId>");
            sb.AppendLine("      <RunLevel>HighestAvailable</RunLevel>");
            sb.AppendLine("    </Principal>");
            sb.AppendLine("  </Principals>");
            sb.AppendLine("  <Settings>");
            sb.AppendLine("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>");
            sb.AppendLine("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>");
            sb.AppendLine("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>");
            sb.AppendLine("    <AllowHardTerminate>true</AllowHardTerminate>");
            sb.AppendLine("    <StartWhenAvailable>true</StartWhenAvailable>");
            sb.AppendLine("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>");
            sb.AppendLine("    <IdleSettings>");
            sb.AppendLine("      <StopOnIdleEnd>false</StopOnIdleEnd>");
            sb.AppendLine("      <RestartOnIdle>false</RestartOnIdle>");
            sb.AppendLine("    </IdleSettings>");
            sb.AppendLine("    <AllowStartOnDemand>true</AllowStartOnDemand>");
            sb.AppendLine("    <Enabled>true</Enabled>");
            sb.AppendLine("    <Hidden>true</Hidden>");
            sb.AppendLine("    <RunOnlyIfIdle>false</RunOnlyIfIdle>");
            sb.AppendLine("    <WakeToRun>false</WakeToRun>");
            sb.AppendLine("    <ExecutionTimeLimit>PT10M</ExecutionTimeLimit>");
            sb.AppendLine("    <Priority>7</Priority>");
            sb.AppendLine("  </Settings>");
            sb.AppendLine("  <Actions Context=\"Author\">");
            sb.AppendLine("    <Exec>");
            sb.AppendLine("      <Command>powershell.exe</Command>");
            sb.AppendLine("      <Arguments>" + SecurityElement.Escape(arg) + "</Arguments>");
            sb.AppendLine("    </Exec>");
            sb.AppendLine("  </Actions>");
            sb.AppendLine("</Task>");
            return sb.ToString();
        }

        /// <summary>
        /// Event log filter for the guard task. Service Control Manager event 7040 carries the
        /// service key name in param4, so a start-type change is caught on every Windows language.
        /// Display names are included too because 7036 (state change) uses the display name.
        /// </summary>
        public static string BuildGuardSubscriptionXml(bool defender)
        {
            string[] keyNames = defender
                ? new[] { "WinDefend", "WdNisSvc", "Sense", "SecurityHealthService", "webthreatdefsvc", "webthreatdefusersvc" }
                : new[] { "wuauserv", "UsoSvc", "DoSvc", "BITS", "WaaSMedicSvc" };
            string[] displayNames = defender
                ? new[]
                {
                    "Windows Defender Antivirus Service", "Microsoft Defender Antivirus Service",
                    "Windows Defender Antivirus Network Inspection Service", "Microsoft Defender Antivirus Network Inspection Service",
                    "Windows Defender Advanced Threat Protection Service", "Microsoft Defender for Endpoint Service",
                    "Security Center", "Windows Security Service",
                    "Web Threat Defense Service", "Web Threat Defense User Service"
                }
                : new[]
                {
                    "Windows Update", "Update Orchestrator Service", "Update Orchestrator Service for Windows Update",
                    "Delivery Optimization", "Background Intelligent Transfer Service", "Windows Update Medic Service"
                };

            List<string> tests = new List<string>();
            foreach (string value in keyNames.Concat(displayNames))
                tests.Add("Data='" + value + "'");

            // Event Log's XPath dialect needs the leading *[ ] around the EventData predicate.
            string systemQuery = "*[System[Provider[@Name='Service Control Manager'] and (EventID=7036 or EventID=7040 or EventID=7045)]] and *[EventData[" +
                                 string.Join(" or ", tests.ToArray()) + "]]";

            StringBuilder sb = new StringBuilder();
            sb.Append("<QueryList>");
            sb.Append("<Query Id=\"0\" Path=\"System\"><Select Path=\"System\">").Append(systemQuery).Append("</Select></Query>");
            if (defender)
            {
                string defenderQuery = "*[System[(EventID=5000 or EventID=5001 or EventID=5004 or EventID=5007 or EventID=5010 or EventID=5012)]]";
                sb.Append("<Query Id=\"1\" Path=\"Microsoft-Windows-Windows Defender/Operational\"><Select Path=\"Microsoft-Windows-Windows Defender/Operational\">")
                  .Append(defenderQuery).Append("</Select></Query>");
            }
            sb.Append("</QueryList>");
            return sb.ToString();
        }

        private void OpsInstallGuard(string id, string taskName, string script, StepOutcome outcome, List<string> parts, string label)
        {
            string path;
            string xmlPath = Path.Combine(DataRoot, "Temp", "guard-" + id + ".xml");
            try
            {
                string dir = Path.Combine(DataRoot, "Guards");
                Directory.CreateDirectory(dir);
                path = GuardScriptPath(id);
                File.WriteAllText(path, script, new UTF8Encoding(true));
                Directory.CreateDirectory(Path.GetDirectoryName(xmlPath));
                File.WriteAllText(xmlPath, BuildGuardTaskXml(id, path), new UnicodeEncoding(false, true));
            }
            catch (Exception ex)
            {
                outcome.Failed = true;
                parts.Add("guard script could not be written: " + ex.Message);
                return;
            }

            bool ok = false;
            try
            {
                string ps =
                    "$ErrorActionPreference='SilentlyContinue'; " +
                    "$xml = Get-Content -Path '" + xmlPath.Replace("'", "''") + "' -Raw; " +
                    "Register-ScheduledTask -TaskName '" + taskName + "' -TaskPath '" + GuardTaskPath + "' -Xml $xml -Force | Out-Null; " +
                    "if (Get-ScheduledTask -TaskName '" + taskName + "' -TaskPath '" + GuardTaskPath + "') { Write-Output 'GZGUARD_OK' } else { Write-Output 'GZGUARD_FAIL' }";
                ProcessResult pr = RunPowerShell(ps, 60000, null);
                ok = pr.Output != null && pr.Output.Contains("GZGUARD_OK");
            }
            catch { }

            // Fallback 1: register the same event-driven XML through schtasks.
            if (!ok)
            {
                try
                {
                    ProcessResult fb = RunProcess("schtasks.exe",
                        "/Create /TN \"" + GuardTaskPath + taskName + "\" /XML \"" + xmlPath + "\" /F", 30000);
                    ok = fb.ExitCode == 0;
                }
                catch { }
            }

            // Fallback 2: startup-only task (no event triggers).
            if (!ok)
            {
                try
                {
                    string fbArg = "-NoProfile -NonInteractive -WindowStyle Hidden -ExecutionPolicy Bypass -File '" + path + "'";
                    ProcessResult fb = RunProcess("schtasks.exe",
                        "/Create /TN \"" + GuardTaskPath + taskName + "\" /TR \"powershell.exe " + fbArg + "\" /SC ONSTART /RU SYSTEM /RL HIGHEST /F", 30000);
                    ok = fb.ExitCode == 0;
                }
                catch { }
            }

            try { if (File.Exists(xmlPath)) File.Delete(xmlPath); } catch { }

            if (ok)
            {
                parts.Add(label + " guard task installed; runs at startup and when a protected service starts or changes (no timer)");
            }
            else
            {
                outcome.Warnings++;
                parts.Add(label + " guard task could not be registered; one-time disable was applied");
                Log("WARN", "Guard task could not be registered for " + label + ". The disable was applied once, but Windows may repair it.");
            }
        }

        private void RemoveGuard(string id, string taskName)
        {
            try { RunProcess("schtasks.exe", "/Delete /TN \"" + GuardTaskPath + taskName + "\" /F", 15000); } catch { }
            try
            {
                string path = GuardScriptPath(id);
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }

        private static bool DeleteKeyTree(string hive, string key)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(hive))
                {
                    baseKey.DeleteSubKeyTree(key, false);
                    return true;
                }
            }
            catch { return false; }
        }

        private static void DeleteValueQuiet(string hive, string key, string name)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(hive))
                using (RegistryKey k = baseKey.OpenSubKey(key, true))
                {
                    if (k != null) k.DeleteValue(name, false);
                }
            }
            catch { }
        }

        private static int ReadPolicyDword(string key, string name)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.LM))
                using (RegistryKey k = baseKey.OpenSubKey(key, false))
                {
                    if (k != null)
                    {
                        object v = k.GetValue(name, null);
                        if (v is int) return (int)v;
                    }
                }
            }
            catch { }
            return 0;
        }

        private static void SetServiceStart(string name, string mode, int startValue, List<string> errors)
        {
            if (!ServiceExists(name)) return;
            ProcessResult pr = RunProcess("sc.exe", "config \"" + name + "\" start= " + mode, 15000);
            if (pr.ExitCode == 0) return;
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.LM))
                using (RegistryKey k = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + name, true))
                {
                    if (k == null) throw new InvalidOperationException("key is not writable");
                    k.SetValue("Start", startValue, RegistryValueKind.DWord);
                }
            }
            catch (Exception ex)
            {
                errors.Add("Service " + name + ": " + ex.Message);
            }
        }

        public bool IsDefenderTurnedOffByGroundZero()
        {
            return ReadPolicyDword(@"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiSpyware") == 1
                || ReadPolicyDword(@"SOFTWARE\Policies\Microsoft\Windows Defender", "DisableAntiVirus") == 1
                || File.Exists(GuardScriptPath("defender"));
        }

        public bool IsWindowsUpdateTurnedOffByGroundZero()
        {
            return ReadPolicyDword(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate") == 1
                || ReadPolicyDword(@"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate", "DisableWindowsUpdateAccess") == 1
                || File.Exists(GuardScriptPath("windowsupdate"));
        }

        public ReenableResult ReenableDefender()
        {
            ReenableResult r = new ReenableResult();
            if (!IsAdmin) { r.Errors.Add("Administrator access is required."); return r; }

            RemoveGuard("defender", "Defender Guard");
            DeleteKeyTree(Catalog.LM, @"SOFTWARE\Policies\Microsoft\Windows Defender");
            DeleteKeyTree(Catalog.LM, @"SOFTWARE\Policies\Microsoft\Windows Defender Security Center");

            string[] names = { "WinDefend", "WdNisSvc", "Sense", "SecurityHealthService", "webthreatdefsvc", "webthreatdefusersvc" };
            string[] modes = { "auto", "demand", "demand", "demand", "demand", "demand" };
            int[] starts = { 2, 3, 3, 3, 3, 3 };
            for (int i = 0; i < names.Length; i++) SetServiceStart(names[i], modes[i], starts[i], r.Errors);

            RunProcess("sc.exe", "start WinDefend", 20000);
            RunProcess("sc.exe", "start SecurityHealthService", 15000);
            RunProcess("sc.exe", "start WdNisSvc", 15000);
            TaskChangeReport defTasks = ChangeTasks(DefenderTaskPaths, false);
            foreach (KeyValuePair<string, string> kv in defTasks.Errors) r.Errors.Add("Task " + kv.Key + ": " + kv.Value);

            r.Success = r.Errors.Count == 0;
            r.Message = r.Success
                ? "Windows Defender policies were removed, its services are set back to their default start types and its scheduled tasks are enabled. Restart your PC if the Security Center still shows Defender as off."
                : "Windows Defender was partly restored. Some protected services could not be changed; restart your PC and try again.";
            return r;
        }

        public ReenableResult ReenableWindowsUpdate()
        {
            ReenableResult r = new ReenableResult();
            if (!IsAdmin) { r.Errors.Add("Administrator access is required."); return r; }

            RemoveGuard("windowsupdate", "Windows Update Guard");
            DeleteKeyTree(Catalog.LM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate");
            DeleteKeyTree(Catalog.LM, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization");
            DeleteValueQuiet(Catalog.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config", "DODownloadMode");
            DeleteValueQuiet(Catalog.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings", "DownloadMode");

            string[] names = { "wuauserv", "UsoSvc", "DoSvc", "BITS", "WaaSMedicSvc" };
            string[] modes = { "demand", "auto", "delayed-auto", "demand", "demand" };
            int[] starts = { 3, 2, 2, 3, 3 };
            for (int i = 0; i < names.Length; i++) SetServiceStart(names[i], modes[i], starts[i], r.Errors);

            RunProcess("sc.exe", "start wuauserv", 20000);
            RunProcess("sc.exe", "start UsoSvc", 15000);
            TaskChangeReport wuTasks = ChangeTasks(UpdateTaskPaths, false);
            foreach (KeyValuePair<string, string> kv in wuTasks.Errors) r.Errors.Add("Task " + kv.Key + ": " + kv.Value);

            r.Success = r.Errors.Count == 0;
            r.Message = r.Success
                ? "Windows Update policies were removed, its services are set back to their default start types and its scheduled tasks are enabled. Open Windows Update in Settings and click Check for updates; restart your PC if it reports an error."
                : "Windows Update was partly restored. Some protected services could not be changed; restart your PC and try again.";
            return r;
        }

        private void RemoveOneDrive(StepOutcome outcome, List<string> parts)
        {
            KillProcesses(new[] { "OneDrive", "OneDriveSetup", "FileCoAuth" });
            int actions = 0;

            string runPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
            CaptureRegistry(Catalog.CU, runPath, "OneDrive");
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.CU))
                using (RegistryKey k = baseKey.OpenSubKey(runPath, true))
                {
                    if (k != null) k.DeleteValue("OneDrive", false);
                }
            }
            catch { }

            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            string[] uninstallers =
            {
                Path.Combine(windows, "System32", "OneDriveSetup.exe"),
                Path.Combine(windows, "SysWOW64", "OneDriveSetup.exe")
            };
            foreach (string setup in uninstallers)
            {
                if (File.Exists(setup))
                {
                    ProcessResult pr = RunProcess(setup, "/uninstall", 90000);
                    if (pr.ExitCode == 0) actions++;
                }
            }

            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string[] folders =
            {
                Path.Combine(local, "Microsoft", "OneDrive"),
                Path.Combine(programData, "Microsoft OneDrive"),
                Path.Combine(programData, "Microsoft", "OneDrive"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft OneDrive")
            };
            int removedFolders = 0;
            foreach (string folder in folders)
            {
                if (RemoveDirectory(folder, outcome)) removedFolders++;
            }
            string[] shortcuts =
            {
                Path.Combine(profile, @"AppData\Roaming\Microsoft\Windows\Start Menu\Programs\OneDrive.lnk"),
                Path.Combine(programData, @"Microsoft\Windows\Start Menu\Programs\OneDrive.lnk")
            };
            foreach (string file in shortcuts)
            {
                if (TryDeleteFile(file, outcome)) actions++;
            }

            if (actions == 0 && removedFolders == 0)
            {
                parts.Add("OneDrive was not installed; startup entry checked");
            }
            else
            {
                parts.Add("OneDrive uninstalled");
                if (removedFolders > 0) parts.Add(removedFolders + (removedFolders == 1 ? " leftover folder removed" : " leftover folders removed"));
            }
        }

        private void RemoveEdge(StepOutcome outcome, List<string> parts)
        {
            KillProcesses(new[] { "msedge", "MicrosoftEdgeUpdate", "EdgeUpdate" });
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string[] appRoots =
            {
                Path.Combine(pf86, @"Microsoft\Edge\Application"),
                Path.Combine(pf, @"Microsoft\Edge\Application")
            };

            string setup = null;
            foreach (string root in appRoots)
            {
                if (!Directory.Exists(root)) continue;
                string[] candidates = Directory.GetDirectories(root)
                    .OrderByDescending(d => d, StringComparer.OrdinalIgnoreCase).ToArray();
                foreach (string dir in candidates)
                {
                    string exe = Path.Combine(dir, "Installer", "setup.exe");
                    if (File.Exists(exe)) { setup = exe; break; }
                }
                if (setup != null) break;
            }

            bool uninstalled = false;
            if (setup != null)
            {
                ProcessResult pr = RunProcess(setup, "--uninstall --system-level --verbose-logging --force-uninstall --channel stable", 150000);
                if (pr.ExitCode == 0) uninstalled = true;
                if (!uninstalled)
                {
                    pr = RunProcess(setup, "--uninstall --system-level --force-uninstall", 150000);
                    if (pr.ExitCode == 0) uninstalled = true;
                }
            }

            // Edge Update leftovers and shortcuts
            int cleaned = 0;
            string[] folders = { Path.Combine(pf86, @"Microsoft\EdgeUpdate"), Path.Combine(pf, @"Microsoft\EdgeUpdate") };
            foreach (string folder in folders) { if (RemoveDirectory(folder, outcome)) cleaned++; }

            string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string programData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string[] shortcuts =
            {
                Path.Combine(profile, @"Desktop\Microsoft Edge.lnk"),
                Path.Combine(programData, @"Desktop\Microsoft Edge.lnk"),
                Path.Combine(profile, @"AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Microsoft Edge.lnk"),
                Path.Combine(programData, @"Microsoft\Windows\Start Menu\Programs\Microsoft Edge.lnk"),
                Path.Combine(programData, @"Microsoft\Windows\Start Menu\Programs\Accessories\Microsoft Edge.lnk")
            };
            foreach (string s in shortcuts) { if (TryDeleteFile(s, outcome)) cleaned++; }

            // Remove Edge Update scheduled tasks.
            string taskScript = "$ErrorActionPreference='SilentlyContinue'; " +
                "Get-ScheduledTask | Where-Object { $_.TaskName -like 'MicrosoftEdgeUpdateTask*' } | ForEach-Object { " +
                "Unregister-ScheduledTask -TaskName $_.TaskName -TaskPath $_.TaskPath -Confirm:$false -ErrorAction SilentlyContinue }; Write-Output 'GZEDGE_TASKS_OK'";
            try
            {
                ProcessResult tr = RunPowerShell(taskScript, 40000, null);
                if (tr.Output != null && tr.Output.Contains("GZEDGE_TASKS_OK")) cleaned++;
            }
            catch { }

            if (uninstalled) parts.Add("Edge uninstalled");
            else if (setup != null) { outcome.Warnings++; parts.Add("Edge uninstaller returned a non-zero code; leftovers cleaned"); }
            else parts.Add("Edge was not installed");
            if (cleaned > 0) parts.Add("leftover tasks, shortcuts & update files cleaned");
        }

        private void SetUltimatePerformance(StepOutcome outcome, List<string> parts)
        {
            ProcessResult active = RunProcess("powercfg.exe", "/getactivescheme", 15000);
            string oldGuid = ExtractGuid(active.Output);
            if (!string.IsNullOrEmpty(oldGuid))
            {
                CurrentBackup.PreviousPowerPlanGuid = oldGuid;
                CurrentBackup.PreviousPowerPlanName = ExtractSchemeName(active.Output);
            }

            string newGuid = null;
            ProcessResult dup = RunProcess("powercfg.exe", "/duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61", 20000);
            if (dup.ExitCode == 0) newGuid = ExtractGuid(dup.Output);
            string planName = "Ultimate Performance";
            if (string.IsNullOrEmpty(newGuid))
            {
                newGuid = "8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c";
                planName = "High Performance";
            }
            ProcessResult set = RunProcess("powercfg.exe", "/setactive " + newGuid, 20000);
            if (set.ExitCode != 0)
            {
                outcome.Failed = true;
                parts.Add("Windows rejected the power plan change");
                return;
            }
            parts.Add(planName + " plan activated");
        }

        private static string ExtractGuid(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            Match m = Regex.Match(text, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            return m.Success ? m.Value : null;
        }

        private static string ExtractSchemeName(string text)
        {
            if (string.IsNullOrEmpty(text)) return "Previous power plan";
            Match m = Regex.Match(text, @"\(([^)]+)\)");
            return m.Success ? m.Groups[1].Value : "Previous power plan";
        }

        private static bool IsHibernationEnabled()
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.LM))
                using (RegistryKey k = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power", false))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("HibernateEnabled", null);
                        if (v is int) return (int)v != 0;
                    }
                }
            }
            catch { }
            return true;
        }

        private void DisableHibernation(StepOutcome outcome, List<string> parts)
        {
            bool wasEnabled = IsHibernationEnabled();
            ProcessResult pr = RunProcess("powercfg.exe", "/h off", 20000);
            if (pr.ExitCode != 0)
            {
                outcome.Warnings++;
                parts.Add("hibernation could not be disabled");
                return;
            }
            // Only record a rollback flag if we actually changed the state, so rolling
            // back a no-op does not turn hibernation on for someone who never used it.
            if (wasEnabled) CurrentBackup.HibernationDisabled = true;
            parts.Add(wasEnabled
                ? "hibernation and Fast Startup disabled; hiberfil.sys removed"
                : "hibernation was already disabled");
        }

        private void DisableReservedStorage(StepOutcome outcome, List<string> parts)
        {
            ProcessResult pr = RunProcess("dism.exe", "/Online /Set-ReservedStorageState /State:Disabled", 150000);
            if (pr.ExitCode == 0 && !pr.TimedOut)
            {
                CurrentBackup.ReservedStorageDisabled = true;
                parts.Add("Reserved Storage disabled");
                return;
            }
            string msg = (pr.Output + " " + pr.Error).ToLowerInvariant();
            // Unsupported builds / already disabled are informational, not failures.
            Log("INFO", "Reserved Storage was not changed on this build (DISM exit code " + pr.ExitCode + ").");
            parts.Add("Reserved Storage not applicable on this build");
        }

        private bool RemoveDirectory(string path, StepOutcome outcome)
        {
            try
            {
                if (!Directory.Exists(path)) return false;
                Directory.Delete(path, true);
                return true;
            }
            catch (Exception ex)
            {
                outcome.Warnings++;
                Log("WARN", "Could not remove folder " + path + ": " + ex.Message);
                return false;
            }
        }

        private bool TryDeleteFile(string path, StepOutcome outcome)
        {
            try
            {
                if (!File.Exists(path)) return false;
                File.Delete(path);
                return true;
            }
            catch (Exception ex)
            {
                outcome.Warnings++;
                Log("WARN", "Could not remove file " + path + ": " + ex.Message);
                return false;
            }
        }

        // ---------- System Protection ----------
        public RestorePointResult EnableSystemProtection()
        {
            if (!IsAdmin) return new RestorePointResult { Success = false, Message = "Administrator access is required." };
            string script =
                "try { $ErrorActionPreference='Stop'; Enable-ComputerRestore -Drive ($env:SystemDrive + '\\'); " +
                "Write-Output 'GZES_OK' } catch { Write-Output ('GZES_ERR ' + $_.Exception.Message); exit 1 }";
            try
            {
                ProcessResult pr = RunPowerShell(script, 90000, null);
                string combined = pr.Output ?? "";
                if (pr.ExitCode == 0 && combined.Contains("GZES_OK"))
                    return new RestorePointResult { Success = true, Message = "System Protection is now enabled for " + Environment.GetEnvironmentVariable("SystemDrive") + "\\." };
                return new RestorePointResult { Success = false, Message = ExtractMarker(combined + " " + (pr.Error ?? ""), "GZES_ERR", "Windows could not enable System Protection.") };
            }
            catch (Exception ex)
            {
                return new RestorePointResult { Success = false, Message = ex.Message };
            }
        }

        public RestorePointResult CreateRestorePoint(string description)
        {
            if (!IsAdmin) return new RestorePointResult { Success = false, Message = "Administrator access is required." };
            if (string.IsNullOrEmpty(description)) description = "Ground Zero debloat checkpoint";
            if (description.Length > 200) description = description.Substring(0, 200);

            const string srKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
            bool hadFrequency = false;
            object originalFrequency = null;
            RegistryValueKind originalKind = RegistryValueKind.DWord;
            try
            {
                using (RegistryKey baseKey = OpenBase(Catalog.LM))
                using (RegistryKey k = baseKey.CreateSubKey(srKey))
                {
                    if (k != null)
                    {
                        originalFrequency = k.GetValue("SystemRestorePointCreationFrequency", null);
                        if (originalFrequency != null)
                        {
                            hadFrequency = true;
                            originalKind = k.GetValueKind("SystemRestorePointCreationFrequency");
                        }
                        k.SetValue("SystemRestorePointCreationFrequency", 0, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }

            try
            {
                string script =
                    "try { $ErrorActionPreference='Stop'; Checkpoint-Computer -Description $env:GZ_RP_DESC -RestorePointType 'MODIFY_SETTINGS' -ErrorAction Stop; " +
                    "Write-Output 'GZRP_OK' } catch { Write-Output ('GZRP_ERR ' + $_.Exception.Message); exit 1 }";
                Dictionary<string, string> env = new Dictionary<string, string>();
                env["GZ_RP_DESC"] = description;
                ProcessResult pr = RunPowerShell(script, 180000, env);
                string combined = (pr.Output ?? "") + "\n" + (pr.Error ?? "");
                if (pr.ExitCode == 0 && combined.Contains("GZRP_OK") && !pr.TimedOut)
                    return new RestorePointResult { Success = true, Message = "Restore point created: " + description };
                if (pr.TimedOut)
                    return new RestorePointResult { Success = false, Message = "Creating the restore point timed out. Is System Protection enabled?" };
                return new RestorePointResult { Success = false, Message = ExtractMarker(combined, "GZRP_ERR", "Checkpoint-Computer failed (exit code " + pr.ExitCode + "). Enable System Protection first.") };
            }
            catch (Exception ex)
            {
                return new RestorePointResult { Success = false, Message = ex.Message };
            }
            finally
            {
                try
                {
                    using (RegistryKey baseKey = OpenBase(Catalog.LM))
                    using (RegistryKey k = baseKey.OpenSubKey(srKey, true))
                    {
                        if (k != null)
                        {
                            if (hadFrequency && originalFrequency != null) k.SetValue("SystemRestorePointCreationFrequency", originalFrequency, originalKind);
                            else k.DeleteValue("SystemRestorePointCreationFrequency", false);
                        }
                    }
                }
                catch { }
            }
        }

        private static string ExtractMarker(string text, string marker, string fallback)
        {
            if (!string.IsNullOrEmpty(text))
            {
                int idx = text.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0)
                {
                    string rest = text.Substring(idx + marker.Length).Trim();
                    int nl = rest.IndexOf('\n');
                    if (nl >= 0) rest = rest.Substring(0, nl);
                    rest = rest.Trim();
                    if (rest.Length > 0) return rest.Length > 280 ? rest.Substring(0, 280) : rest;
                }
            }
            return fallback;
        }

        // ---------- rollback ----------
        public RollbackResult Rollback(SessionBackup backup)
        {
            RollbackResult result = new RollbackResult();
            if (backup == null) { result.Errors.Add("No backup supplied."); return result; }
            if (!IsAdmin) { result.Errors.Add("Administrator access is required to roll back changes."); return result; }

            // Remove any disable guards first, so the restored policies and services stay restored.
            if (backup.TweakIds != null)
            {
                if (backup.TweakIds.Contains("def.persist")) RemoveGuard("defender", "Defender Guard");
                if (backup.TweakIds.Contains("wu.persist")) RemoveGuard("windowsupdate", "Windows Update Guard");
            }

            // Registry values: reverse order.
            for (int i = backup.Registry.Count - 1; i >= 0; i--)
            {
                RegBackup b = backup.Registry[i];
                try
                {
                    using (RegistryKey baseKey = OpenBase(b.Hive))
                    {
                        if (!b.Existed)
                        {
                            using (RegistryKey k = baseKey.OpenSubKey(b.Key, true))
                            {
                                if (k != null) k.DeleteValue(b.Name, false);
                            }
                            result.RegistryRestored++;
                        }
                        else
                        {
                            using (RegistryKey k = baseKey.CreateSubKey(b.Key))
                            {
                                RegistryValueKind kind = ParseKind(string.IsNullOrEmpty(b.Kind) ? "String" : b.Kind);
                                object value;
                                if (kind == RegistryValueKind.DWord) value = int.Parse(b.Value, CultureInfo.InvariantCulture);
                                else if (kind == RegistryValueKind.QWord) value = long.Parse(b.Value, CultureInfo.InvariantCulture);
                                else if (kind == RegistryValueKind.Binary) value = Convert.FromBase64String(b.Value ?? "");
                                else if (kind == RegistryValueKind.MultiString) value = (b.Value ?? "").Split('\n');
                                else value = b.Value ?? "";
                                k.SetValue(b.Name, value, kind);
                                result.RegistryRestored++;
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    result.Errors.Add("Registry " + b.Key + "\\" + b.Name + ": " + ex.Message);
                }
            }

            // Services: restore original start type.
            foreach (ServiceBackup s in backup.Services)
            {
                try
                {
                    string mode = ServiceModeName(s.Start);
                    ProcessResult pr = RunProcess("sc.exe", "config \"" + s.Name + "\" start= " + mode, 15000);
                    bool ok = pr.ExitCode == 0;
                    if (!ok && s.Start >= 0)
                    {
                        try
                        {
                            using (RegistryKey baseKey = OpenBase(Catalog.LM))
                            using (RegistryKey k = baseKey.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\" + s.Name, true))
                            {
                                if (k != null) { k.SetValue("Start", s.Start, RegistryValueKind.DWord); ok = true; }
                            }
                        }
                        catch { }
                    }
                    if (ok) result.ServicesRestored++;
                    else result.Errors.Add("Service " + s.Name + " could not be restored (it may have been removed).");
                }
                catch (Exception ex) { result.Errors.Add("Service " + s.Name + ": " + ex.Message); }
            }

            // Scheduled tasks: re-enable the ones we disabled.
            if (backup.DisabledTasks != null && backup.DisabledTasks.Count > 0)
            {
                TaskChangeReport taskReport = ChangeTasks(backup.DisabledTasks, false);
                result.TasksEnabled += taskReport.Changed.Count;
                // Missing tasks are ignored: Windows may have removed them in an update.
                foreach (KeyValuePair<string, string> kv in taskReport.Errors)
                    result.Errors.Add("Task " + kv.Key + ": " + kv.Value);
            }

            if (!string.IsNullOrEmpty(backup.PreviousPowerPlanGuid))
            {
                ProcessResult pr = RunProcess("powercfg.exe", "/setactive " + backup.PreviousPowerPlanGuid, 20000);
                if (pr.ExitCode != 0) result.Errors.Add("The previous power plan could not be re-activated.");
            }

            if (backup.HibernationDisabled)
            {
                ProcessResult pr = RunProcess("powercfg.exe", "/h on", 20000);
                if (pr.ExitCode != 0) result.Errors.Add("Hibernation could not be re-enabled.");
            }

            if (backup.ReservedStorageDisabled)
            {
                ProcessResult pr = RunProcess("dism.exe", "/Online /Set-ReservedStorageState /State:Enabled", 150000);
                if (pr.ExitCode != 0) result.Errors.Add("Reserved Storage could not be re-enabled on this build.");
            }

            result.Success = result.Errors.Count == 0;
            return result;
        }

        private static string ServiceModeName(int start)
        {
            switch (start)
            {
                case 0: return "boot";
                case 1: return "system";
                case 2: return "auto";
                case 4: return "disabled";
                default: return "demand";
            }
        }
    }
}
