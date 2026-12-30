using System;
using Microsoft.Win32;

namespace GroundZero
{
    /// <summary>Windows version detection and the supported-version rule.</summary>
    public static class WindowsSupport
    {
        // Windows 10 version 2004 (May 2020 Update) is the oldest supported build.
        public const int MinWindows10Build = 19041;
        // Windows 11 starts at build 22000.
        public const int MinWindows11Build = 22000;

        public static string GetProductName()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (k != null) return Convert.ToString(k.GetValue("ProductName", "Windows"));
                }
            }
            catch { }
            return "Windows";
        }

        public static int GetBuildNumber()
        {
            int build = 0;
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (k != null)
                    {
                        string text = Convert.ToString(k.GetValue("CurrentBuildNumber", k.GetValue("CurrentBuild", "0")));
                        int.TryParse(text, out build);
                    }
                }
            }
            catch { }
            if (build <= 0)
            {
                try { build = Environment.OSVersion.Version.Build; } catch { }
            }
            return build;
        }

        public static bool IsWindows11Build(int build)
        {
            return build >= MinWindows11Build;
        }

        /// <summary>
        /// Supported: Windows 10 build 19041 (version 2004) or later, and every Windows 11 build.
        /// Not supported: Windows Server, Windows 8.1 and older, and Windows 10 builds before 19041.
        /// </summary>
        public static bool IsSupportedBuild(int build, string productName)
        {
            if (build < MinWindows10Build) return false;
            if (!string.IsNullOrEmpty(productName) &&
                productName.IndexOf("Server", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            return true;
        }

        public static bool IsCurrentSupported
        {
            get { return IsSupportedBuild(GetBuildNumber(), GetProductName()); }
        }

        public static string FriendlyName(int build, string productName)
        {
            string name = string.IsNullOrEmpty(productName) ? "Windows" : productName;
            if (IsWindows11Build(build) && name.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                name = "Windows 11" + name.Substring(10);
            return name;
        }

        public static string UnsupportedMessage(int build, string productName)
        {
            return "Ground Zero cannot run on this version of Windows.\n\n" +
                   "Detected: " + FriendlyName(build, productName) + " (build " + build + ")\n" +
                   "Supported: Windows 10 version 2004 (build " + MinWindows10Build + ") or later, and Windows 11 (build " + MinWindows11Build + " or later).\n\n" +
                   "Windows Server, Windows 7, Windows 8.1 and older Windows 10 builds are not supported.\nNo changes were made to this PC.";
        }
    }
}
