using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace GroundZero
{
    /// <summary>One entry that runs when the user signs in.</summary>
    public class StartupEntry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Command { get; set; }
        public string Location { get; set; }
        public string Kind { get; set; }         // Run, Run32, StartupFolder
        public string Hive { get; set; }         // HKLM or HKCU
        public string ApprovalKey { get; set; }  // path under the hive, without the StartupApproved root
        public string ValueName { get; set; }    // value name in Run and in StartupApproved
        public string FilePath { get; set; }     // startup folder file (null for registry entries)
        public bool Enabled { get; set; }
    }

    public partial class Engine
    {
        private const string StartupApprovedRoot = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
        // Same 12-byte values Task Manager writes: first DWORD 2 = enabled, 3 = disabled, then 8 bytes of time.
        private static readonly byte[] StartupEnabledState = { 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };
        private static readonly byte[] StartupDisabledState = { 3, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 };

        public List<StartupEntry> GetStartupEntries()
        {
            List<StartupEntry> list = new List<StartupEntry>();
            AddRunEntries(list, Catalog.CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Run", "HKCU · Run (current user)");
            AddRunEntries(list, Catalog.LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Run", "HKLM · Run (all users)");
            AddRunEntries(list, Catalog.LM, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run",
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32", "Run32", "HKLM · Run (32-bit, all users)");
            AddStartupFolder(list, Environment.SpecialFolder.Startup, Catalog.CU, "Startup folder (current user)");
            AddStartupFolder(list, Environment.SpecialFolder.CommonStartup, Catalog.LM, "Startup folder (all users)");

            list.Sort(delegate(StartupEntry a, StartupEntry b)
            {
                int byState = b.Enabled.CompareTo(a.Enabled);
                if (byState != 0) return byState;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        private void AddRunEntries(List<StartupEntry> list, string hive, string runKey, string approvalKey,
            string kind, string location)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(hive))
                using (RegistryKey k = baseKey.OpenSubKey(runKey, false))
                {
                    if (k == null) return;
                    foreach (string valueName in k.GetValueNames())
                    {
                        if (string.IsNullOrWhiteSpace(valueName)) continue;
                        object raw = k.GetValue(valueName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (raw == null) continue;
                        string command = raw is string[] ? string.Join(" ", (string[])raw) : Convert.ToString(raw);
                        string fullApproval = hive == Catalog.LM
                            ? (approvalKey.StartsWith(StartupApprovedRoot, StringComparison.OrdinalIgnoreCase) ? approvalKey : StartupApprovedRoot + @"\" + kind)
                            : StartupApprovedRoot + @"\" + kind;
                        bool enabled = IsStartupApprovedEnabled(hive, fullApproval, valueName);
                        list.Add(new StartupEntry
                        {
                            Id = hive + "|" + kind + "|" + valueName,
                            Name = valueName,
                            Command = string.IsNullOrEmpty(command) ? "(empty)" : command,
                            Location = location,
                            Kind = kind,
                            Hive = hive,
                            ApprovalKey = fullApproval,
                            ValueName = valueName,
                            Enabled = enabled
                        });
                    }
                }
            }
            catch { }
        }

        private void AddStartupFolder(List<StartupEntry> list, Environment.SpecialFolder folder, string hive, string location)
        {
            try
            {
                string dir = Environment.GetFolderPath(folder);
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                string approvalKey = StartupApprovedRoot + @"\StartupFolder";
                string[] allowed = { ".lnk", ".exe", ".bat", ".cmd", ".url", ".vbs" };
                foreach (string file in Directory.GetFiles(dir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (!allowed.Contains(ext)) continue;
                    string fileName = Path.GetFileName(file);
                    bool enabled = IsStartupApprovedEnabled(hive, approvalKey, fileName);
                    list.Add(new StartupEntry
                    {
                        Id = hive + "|Folder|" + fileName,
                        Name = Path.GetFileNameWithoutExtension(file),
                        Command = file,
                        Location = location,
                        Kind = "StartupFolder",
                        Hive = hive,
                        ApprovalKey = approvalKey,
                        ValueName = fileName,
                        FilePath = file,
                        Enabled = enabled
                    });
                }
            }
            catch { }
        }

        private static bool IsStartupApprovedEnabled(string hive, string approvalKey, string valueName)
        {
            try
            {
                using (RegistryKey baseKey = OpenBase(hive))
                using (RegistryKey k = baseKey.OpenSubKey(approvalKey, false))
                {
                    if (k == null) return true;
                    byte[] data = k.GetValue(valueName) as byte[];
                    if (data == null || data.Length == 0) return true;
                    // Task Manager: bit 0 set means disabled (3, 7, ...). 2, 6, ... are enabled.
                    return (data[0] & 1) == 0;
                }
            }
            catch { return true; }
        }

        /// <summary>
        /// Enables or disables a startup entry through the same StartupApproved list Task Manager uses.
        /// The Run value or startup shortcut stays in place, so it can be turned back on at any time.
        /// </summary>
        public bool SetStartupEnabled(StartupEntry entry, bool enabled, out string error)
        {
            error = null;
            if (entry == null) { error = "No startup entry was supplied."; return false; }
            if (!IsAdmin && entry.Hive == Catalog.LM) { error = "Administrator access is required for all-user startup entries."; return false; }
            try
            {
                using (RegistryKey baseKey = OpenBase(entry.Hive))
                using (RegistryKey k = baseKey.CreateSubKey(entry.ApprovalKey))
                {
                    if (k == null) throw new InvalidOperationException("Windows did not let Ground Zero open the startup approval key.");
                    if (enabled)
                    {
                        // No approval value means enabled by default.
                        k.DeleteValue(entry.ValueName, false);
                    }
                    else
                    {
                        k.SetValue(entry.ValueName, StartupDisabledState, RegistryValueKind.Binary);
                    }
                }
                entry.Enabled = enabled;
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
