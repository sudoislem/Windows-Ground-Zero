using System;
using System.IO;
using System.Linq;
using System.Threading;
using GroundZero;
using Microsoft.Win32;

// Elevated live checks for the Apps page, PowerPoint activation helpers and the event guard.
// Compile with csc together with src\Engine*.cs, Catalog.cs, Models.cs, AppsCatalog.cs.
public static class LiveTests
{
    static int fails;
    static void Check(bool ok, string name, string detail)
    {
        if (detail != null && detail.Length > 240) detail = detail.Substring(0, 240) + "…";
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (detail != null ? " :: " + detail : ""));
        if (!ok) fails++;
    }

    static string RunPs(string script)
    {
        ProcessResult p = Engine.RunPowerShell(script, 60000, null);
        return (p.Output ?? "") + (p.Error ?? "");
    }

    static string CurrentPolicy()
    {
        ProcessResult p = Engine.RunProcess(Engine.PowerShellExe, "-NoLogo -NoProfile -NonInteractive -Command \"(Get-ExecutionPolicy -Scope CurrentUser).ToString()\"", 20000);
        return (p.Output ?? "").Trim();
    }

    static bool SetPolicy(string policy)
    {
        ProcessResult p = Engine.RunProcess(Engine.PowerShellExe, "-NoLogo -NoProfile -NonInteractive -Command \"Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy " + policy + " -Force; (Get-ExecutionPolicy -Scope CurrentUser).ToString()\"", 20000);
        return p.ExitCode == 0;
    }

    static string BitsStart()
    {
        using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\BITS", false))
            return k == null ? "" : Convert.ToString(k.GetValue("Start"));
    }

    public static int Main()
    {
        Engine e = new Engine(delegate(string l, string m) { Console.WriteLine("  [log " + l + "] " + m); });
        Console.WriteLine("Admin=" + Engine.IsAdministrator() + " DataRoot=" + e.DataRoot);

        // 1. winget detection while elevated
        string ver = e.GetWingetVersion();
        Check(ver.Length > 0, "elevated winget detection", ver);

        // 2. winget setup: the three commands from the request
        AppsResult setup = e.SetupWinget();
        Console.WriteLine("SetupWinget: success=" + setup.Success + " msg=" + setup.Message);
        foreach (string er in setup.Errors) Console.WriteLine("  setup note: " + er);
        Check(setup.Success, "SetupWinget (NuGet + WinGet.Client + Repair)", setup.Message);

        // 3. InstallApp on an app that is already installed and has no upgrade
        AppDef sevenZip = AppsCatalog.Apps.First(a => a.Id == "7zip.7zip");
        AppsResult inst = e.InstallApp(sevenZip, true);
        Console.WriteLine("InstallApp(7zip.7zip): success=" + inst.Success + " msg=" + inst.Message);
        foreach (string er in inst.Errors) Console.WriteLine("  install note: " + er);
        Check(inst.Success, "InstallApp on installed app", inst.Message + " / " + string.Join(" | ", inst.Errors.ToArray()));

        // 4. PowerShell policy: blocked -> allow -> idempotent -> restore
        string original = CurrentPolicy();
        Console.WriteLine("Original CurrentUser policy: " + original);
        try
        {
            Check(SetPolicy("Restricted"), "set CurrentUser policy to Restricted for test", "");
            PowerShellPolicyInfo blocked = Engine.GetPowerShellPolicy();
            Check(!blocked.Allowed, "detect blocked PowerShell scripts", blocked.Policy + " / " + blocked.Message);
            PowerShellPolicyInfo fixedInfo = Engine.AllowPowerShellScripts();
            Check(fixedInfo.Allowed && fixedInfo.Policy == "RemoteSigned", "allow PowerShell scripts", fixedInfo.Policy + " / " + fixedInfo.Message);
            PowerShellPolicyInfo again = Engine.AllowPowerShellScripts();
            Check(again.Allowed, "allow is idempotent", again.Message);
        }
        finally
        {
            if (original.Length > 0) SetPolicy(original);
            Console.WriteLine("Restored CurrentUser policy: " + CurrentPolicy());
            Check(CurrentPolicy() == original, "original PowerShell policy restored", original + " -> " + CurrentPolicy());
        }

        // 5. launch a visible PowerShell window that exits at once
        string openErr;
        Check(Engine.OpenPowerShellWithCommand("exit", out openErr), "OpenPowerShellWithCommand launches powershell", openErr);

        // 5b. Startup apps: temporary HKCU Run entry -> list -> disable -> enable -> clean up
        string runKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run";
        string approvalKeyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        string testName = "GZ Test Startup";
        try
        {
            using (RegistryKey rk = Registry.CurrentUser.CreateSubKey(runKeyPath))
                rk.SetValue(testName, "cmd.exe /c exit", RegistryValueKind.String);
            StartupEntry entry = e.GetStartupEntries().FirstOrDefault(x => x.ValueName == testName && x.Hive == Catalog.CU);
            Check(entry != null && entry.Enabled, "startup entry listed as enabled", entry == null ? "missing" : entry.Location + " / " + entry.Command);
            string err = "";
            bool disabledOk = entry != null && e.SetStartupEnabled(entry, false, out err);
            Check(disabledOk, "disable startup entry", err ?? "");
            byte[] raw = null;
            using (RegistryKey ak = Registry.CurrentUser.OpenSubKey(approvalKeyPath, false))
                if (ak != null) raw = ak.GetValue(testName) as byte[];
            Check(raw != null && raw.Length == 12 && raw[0] == 3, "StartupApproved disabled value written", raw == null ? "missing" : BitConverter.ToString(raw));
            StartupEntry afterOff = e.GetStartupEntries().FirstOrDefault(x => x.ValueName == testName && x.Hive == Catalog.CU);
            Check(afterOff != null && !afterOff.Enabled, "disabled startup entry reads back as disabled", afterOff == null ? "missing" : afterOff.Enabled.ToString());
            bool enabledOk = afterOff != null && e.SetStartupEnabled(afterOff, true, out err);
            Check(enabledOk, "enable startup entry again", err ?? "");
            raw = null;
            using (RegistryKey ak = Registry.CurrentUser.OpenSubKey(approvalKeyPath, false))
                if (ak != null) raw = ak.GetValue(testName) as byte[];
            Check(raw == null, "StartupApproved value removed on enable", raw == null ? "" : BitConverter.ToString(raw));
            StartupEntry afterOn = e.GetStartupEntries().FirstOrDefault(x => x.ValueName == testName && x.Hive == Catalog.CU);
            Check(afterOn != null && afterOn.Enabled, "enabled startup entry reads back as enabled", afterOn == null ? "missing" : afterOn.Enabled.ToString());
        }
        catch (Exception ex) { Check(false, "startup apps test", ex.Message); }
        finally
        {
            try { using (RegistryKey rk = Registry.CurrentUser.OpenSubKey(runKeyPath, true)) if (rk != null) rk.DeleteValue(testName, false); } catch { }
            try { using (RegistryKey ak = Registry.CurrentUser.OpenSubKey(approvalKeyPath, true)) if (ak != null) ak.DeleteValue(testName, false); } catch { }
            Check(e.GetStartupEntries().All(x => x.ValueName != testName), "startup test entry cleaned up", "");
        }

        // 6. register the real guard task XMLs (Task Scheduler validates the event queries)
        string tdir = Path.Combine(Path.GetTempPath(), "gz-test");
        foreach (string id in new[] { "defender", "windowsupdate" })
        {
            string taskName = "GZ Test " + id;
            try
            {
                string xml = File.ReadAllText(Path.Combine(tdir, id + "-task.xml"));
                string ps =
                    "$ErrorActionPreference='Stop'; " +
                    "$xml = Get-Content -Path '" + Path.Combine(tdir, id + "-task.xml").Replace("'", "''") + "' -Raw; " +
                    "Register-ScheduledTask -TaskName '" + taskName + "' -TaskPath '\\GroundZero\\' -Xml $xml -Force | Out-Null; " +
                    "$t = Get-ScheduledTask -TaskName '" + taskName + "' -TaskPath '\\GroundZero\\'; " +
                    "$t.Triggers | ForEach-Object { Write-Output ('TRIGGER ' + $_.CimClass.CimClassName) }; " +
                    "Write-Output ('STATE ' + $t.State)";
                ProcessResult reg = Engine.RunPowerShell(ps, 60000, null);
                string outp = reg.Output ?? "";
                bool hasBoot = outp.Contains("TRIGGER MSFT_TaskBootTrigger");
                bool hasEvent = outp.Contains("TRIGGER MSFT_TaskEventTrigger");
                Check(reg.ExitCode == 0 && hasBoot && hasEvent, "register guard task (" + id + ")", outp.Replace("\r", "").Replace("\n", " | ") + " " + (reg.Error ?? ""));
            }
            catch (Exception ex) { Check(false, "register guard task (" + id + ")", ex.Message); }
            finally { RunPs("Unregister-ScheduledTask -TaskName '" + taskName + "' -TaskPath '\\GroundZero\\' -Confirm:$false -ErrorAction SilentlyContinue"); }
        }

        // 7. event trigger fires on a 7040 Service Control Manager event for BITS
        string marker = Path.Combine(tdir, "windowsupdate-fired.txt");
        string eventTask = "GZ Test Update Event";
        string bitsBefore = BitsStart();
        try
        {
            if (File.Exists(marker)) File.Delete(marker);
            string testXmlPath = Path.Combine(tdir, "windowsupdate-test-task.xml").Replace("'", "''");
            string regOut = RunPs("$ErrorActionPreference='Stop'; $xml = Get-Content -Path '" + testXmlPath + "' -Raw; Register-ScheduledTask -TaskName '" + eventTask + "' -TaskPath '\\GroundZero\\' -Xml $xml -Force | Out-Null; Write-Output 'REG_OK'");
            Check(regOut.Contains("REG_OK"), "register marker guard task", regOut.Trim());

            Engine.RunProcess("sc.exe", "config BITS start= delayed-auto", 15000);
            Thread.Sleep(1500);
            string mode = bitsBefore == "2" ? "auto" : bitsBefore == "4" ? "disabled" : bitsBefore == "3" ? "demand" : "demand";
            Engine.RunProcess("sc.exe", "config BITS start= " + mode, 15000);

            bool fired = false;
            for (int i = 0; i < 30; i++)
            {
                if (File.Exists(marker)) { fired = true; break; }
                Thread.Sleep(500);
            }
            string info = RunPs("$i = Get-ScheduledTaskInfo -TaskName '" + eventTask + "' -TaskPath '\\GroundZero\\' -ErrorAction SilentlyContinue; if ($i) { Write-Output ('LASTRUN=' + $i.LastRunTime.ToString('o') + ' RESULT=' + $i.LastTaskResult) }");
            Check(fired, "event trigger fires on BITS start-type change (event 7040)", (info ?? "").Replace("\r", "").Replace("\n", " | "));
        }
        catch (Exception ex) { Check(false, "event trigger test", ex.Message); }
        finally
        {
            RunPs("Unregister-ScheduledTask -TaskName '" + eventTask + "' -TaskPath '\\GroundZero\\' -Confirm:$false -ErrorAction SilentlyContinue");
            if (bitsBefore.Length > 0)
            {
                string mode = bitsBefore == "2" ? "auto" : bitsBefore == "4" ? "disabled" : bitsBefore == "0" ? "boot" : bitsBefore == "1" ? "system" : "demand";
                Engine.RunProcess("sc.exe", "config BITS start= " + mode, 15000);
            }
            string after = BitsStart();
            Check(bitsBefore == after, "BITS start type restored", bitsBefore + " -> " + after);
        }

        // 8. no leftover test tasks
        string left = (Engine.RunPowerShell("(Get-ScheduledTask -TaskPath '\\GroundZero\\' -ErrorAction SilentlyContinue | Where-Object { $_.TaskName -like 'GZ Test*' } | Measure-Object).Count", 30000, null).Output ?? "").Trim();
        Check(left == "0", "no leftover test tasks", left);

        Console.WriteLine(fails == 0 ? "ALL LIVE CHECKS PASSED" : fails + " LIVE CHECK(S) FAILED");
        return fails == 0 ? 0 : 1;
    }
}
