using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace GroundZero
{
    public class AppDef
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Source { get; set; }
        public string Category { get; set; }

        public bool IsStore { get { return Source == "msstore"; } }

        /// <summary>The command shown in the Activity log, in the same form the user asked for.</summary>
        public string DisplayCommand
        {
            get
            {
                return IsStore
                    ? "winget install --id " + Id + " --source msstore"
                    : "winget install --id " + Id + " -e";
            }
        }
    }

    public class AppCategoryDef
    {
        public string Key { get; set; }
        public string Title { get; set; }
    }

    public static class AppsCatalog
    {
        // ----- Windows activation (Microsoft Activation Scripts) -----
        public const string ActivateMethod1 = "irm https://get.activated.win | iex";
        public const string ActivateMethod2 = "iex (curl.exe -s --doh-url https://1.1.1.1/dns-query https://get.activated.win | Out-String)";
        public const string AllowScriptsCommand = "Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned -Force";

        // ----- winget setup -----
        public static readonly string[] WingetSetupCommands =
        {
            "Install-PackageProvider -Name NuGet -Force",
            "Install-Module -Name Microsoft.WinGet.Client -Force -Repository PSGallery",
            "Repair-WinGetPackageManager -AllUsers -Force -Latest"
        };

        // ----- App categories (Browsers first) -----
        public static readonly List<AppCategoryDef> Categories = new List<AppCategoryDef>
        {
            new AppCategoryDef { Key = "browsers", Title = "Browsers" },
            new AppCategoryDef { Key = "communication", Title = "Communication" },
            new AppCategoryDef { Key = "ai", Title = "AI tools" },
            new AppCategoryDef { Key = "development", Title = "Development" },
            new AppCategoryDef { Key = "media", Title = "Media & creative" },
            new AppCategoryDef { Key = "gaming", Title = "Gaming" },
            new AppCategoryDef { Key = "productivity", Title = "Productivity" },
            new AppCategoryDef { Key = "utilities", Title = "Utilities" },
        };

        // Flat list: every app has its own checkbox and logo, grouped by category.
        public static readonly List<AppDef> Apps = new List<AppDef>
        {
            // ---- Browsers ----
            App("Mozilla.Firefox", "Mozilla Firefox", "winget", "browsers"),
            App("Google.Chrome", "Google Chrome", "winget", "browsers"),
            App("Brave.Brave", "Brave", "winget", "browsers"),
            App("Opera.Opera", "Opera", "winget", "browsers"),
            App("Vivaldi.Vivaldi", "Vivaldi", "winget", "browsers"),
            App("LibreWolf.LibreWolf", "LibreWolf", "winget", "browsers"),
            App("Hibbiki.Chromium", "Chromium", "winget", "browsers"),

            // ---- Communication ----
            App("Mozilla.Thunderbird", "Mozilla Thunderbird", "winget", "communication"),
            App("Telegram.TelegramDesktop", "Telegram Desktop", "winget", "communication"),
            App("Discord.Discord", "Discord", "winget", "communication"),
            App("Zoom.Zoom", "Zoom Workplace", "winget", "communication"),
            App("SlackTechnologies.Slack", "Slack", "winget", "communication"),
            App("OpenWhisperSystems.Signal", "Signal", "winget", "communication"),
            App("Microsoft.Teams", "Microsoft Teams", "winget", "communication"),
            App("TeamViewer.TeamViewer", "TeamViewer", "winget", "communication"),
            App("AnyDesk.AnyDesk", "AnyDesk", "winget", "communication"),

            // ---- AI tools ----
            App("9NT1R1C2HH7J", "ChatGPT Desktop", "msstore", "ai"),
            App("9P9XG917PWCJ", "Perplexity", "msstore", "ai"),
            App("Anthropic.Claude", "Claude Desktop", "winget", "ai"),
            App("Ollama.Ollama", "Ollama", "winget", "ai"),
            App("ElementLabs.LMStudio", "LM Studio", "winget", "ai"),

            // ---- Development ----
            App("Microsoft.VisualStudioCode", "Visual Studio Code", "winget", "development"),
            App("Anysphere.Cursor", "Cursor", "winget", "development"),
            App("ZedIndustries.Zed", "Zed", "winget", "development"),
            App("Anomaly.OpenCode.Desktop", "OpenCode Desktop", "winget", "development"),
            App("Git.Git", "Git", "winget", "development"),
            App("OpenJS.NodeJS.LTS", "Node.js (LTS)", "winget", "development"),
            App("EclipseAdoptium.Temurin.25.JDK", "OpenJDK 25 (LTS)", "winget", "development"),
            App("EclipseAdoptium.Temurin.27.JDK", "OpenJDK 27", "winget", "development"),
            App("Python.Python.3.15", "Python 3.15.3", "winget", "development"),
            App("GoLang.Go", "Go", "winget", "development"),
            App("Rustlang.Rustup", "Rust", "winget", "development"),
            App("RProject.R", "R", "winget", "development"),
            App("BrechtSanders.WinLibs.POSIX.UCRT", "MinGW-64 (GCC/G++)", "winget", "development"),
            App("Microsoft.WindowsTerminal", "Windows Terminal", "winget", "development"),
            App("Microsoft.PowerShell", "PowerShell 7", "winget", "development"),
            App("Microsoft.VisualStudio.2022.Community", "Visual Studio Community 2022", "winget", "development"),
            App("JetBrains.IntelliJIDEA.Community", "IntelliJ IDEA Community", "winget", "development"),
            App("JetBrains.PyCharm.Community", "PyCharm Community", "winget", "development"),
            App("JetBrains.Toolbox", "JetBrains Toolbox", "winget", "development"),
            App("Google.AndroidStudio", "Android Studio", "winget", "development"),
            App("Postman.Postman", "Postman", "winget", "development"),
            App("DBeaver.DBeaver.Community", "DBeaver Community", "winget", "development"),
            App("Docker.DockerDesktop", "Docker Desktop", "winget", "development"),
            App("Microsoft.WSL", "Windows Subsystem for Linux", "winget", "development"),
            App("WinSCP.WinSCP", "WinSCP", "winget", "development"),
            App("PuTTY.PuTTY", "PuTTY", "winget", "development"),
            App("WiresharkFoundation.Wireshark", "Wireshark", "winget", "development"),
            App("Notepad++.Notepad++", "Notepad++", "winget", "development"),
            App("SublimeHQ.SublimeText.4", "Sublime Text", "winget", "development"),
            App("Neovim.Neovim", "Neovim", "winget", "development"),
            App("GitHub.cli", "GitHub CLI", "winget", "development"),

            // ---- Media & creative ----
            App("VideoLAN.VLC", "VLC media player", "winget", "media"),
            App("Spotify.Spotify", "Spotify", "winget", "media"),
            App("OBSProject.OBSStudio", "OBS Studio", "winget", "media"),
            App("Audacity.Audacity", "Audacity", "winget", "media"),
            App("dotPDN.PaintDotNet", "Paint.NET", "winget", "media"),
            App("BlenderFoundation.Blender", "Blender", "winget", "media"),
            App("ShareX.ShareX", "ShareX", "winget", "media"),
            App("GIMP.GIMP.3", "GIMP", "winget", "media"),
            App("Inkscape.Inkscape", "Inkscape", "winget", "media"),
            App("KDE.Krita", "Krita", "winget", "media"),
            App("KDE.Kdenlive", "Kdenlive", "winget", "media"),
            App("HandBrake.HandBrake", "HandBrake", "winget", "media"),
            App("qBittorrent.qBittorrent", "qBittorrent", "winget", "media"),
            App("Apple.iTunes", "iTunes", "winget", "media"),

            // ---- Gaming ----
            App("Valve.Steam", "Steam", "winget", "gaming"),
            App("EpicGames.EpicGamesLauncher", "Epic Games Launcher", "winget", "gaming"),
            App("Ubisoft.Connect", "Ubisoft Connect", "winget", "gaming"),
            App("ElectronicArts.EADesktop", "EA app", "winget", "gaming"),
            App("GOG.Galaxy", "GOG Galaxy", "winget", "gaming"),
            App("Unity.UnityHub", "Unity Hub", "winget", "gaming"),
            App("GodotEngine.GodotEngine", "Godot Engine", "winget", "gaming"),

            // ---- Productivity ----
            App("Notion.Notion", "Notion", "winget", "productivity"),
            App("Obsidian.Obsidian", "Obsidian", "winget", "productivity"),
            App("Microsoft.PowerToys", "Microsoft PowerToys", "winget", "productivity"),
            App("Bitwarden.Bitwarden", "Bitwarden", "winget", "productivity"),
            App("KeePassXCTeam.KeePassXC", "KeePassXC", "winget", "productivity"),
            App("7zip.7zip", "7-Zip", "winget", "productivity"),
            App("RARLab.WinRAR", "WinRAR", "winget", "productivity"),
            App("Google.GoogleDrive", "Google Drive", "winget", "productivity"),
            App("TheDocumentFoundation.LibreOffice", "LibreOffice", "winget", "productivity"),
            App("Adobe.Acrobat.Reader.64-bit", "Adobe Acrobat Reader", "winget", "productivity"),
            App("SumatraPDF.SumatraPDF", "SumatraPDF", "winget", "productivity"),

            // ---- Utilities ----
            App("voidtools.Everything", "Everything (file search)", "winget", "utilities"),
            App("Rufus.Rufus", "Rufus", "winget", "utilities"),
            App("CPUID.CPU-Z", "CPU-Z", "winget", "utilities"),
            App("TechPowerUp.GPU-Z", "GPU-Z", "winget", "utilities"),
            App("REALiX.HWiNFO", "HWiNFO", "winget", "utilities"),
            App("CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo", "winget", "utilities"),
            App("CrystalDewWorld.CrystalDiskMark", "CrystalDiskMark", "winget", "utilities"),
            App("AntibodySoftware.WizTree", "WizTree", "winget", "utilities"),
            App("Proton.ProtonVPN", "Proton VPN", "winget", "utilities"),
            App("WireGuard.WireGuard", "WireGuard", "winget", "utilities"),
            App("Tailscale.Tailscale", "Tailscale", "winget", "utilities"),
            App("Oracle.VirtualBox", "Oracle VirtualBox", "winget", "utilities"),
        };

        private static AppDef App(string id, string name, string source, string category)
        {
            return new AppDef { Id = id, Name = name, Source = source, Category = category };
        }

        static AppsCatalog()
        {
            Validate();
        }

        public static string CategoryTitle(string key)
        {
            foreach (AppCategoryDef c in Categories)
                if (c.Key == key) return c.Title;
            return key;
        }

        /// <summary>File-name-safe key for the app logo (assets/icons/&lt;key&gt;.png).</summary>
        public static string IconKey(string appId)
        {
            return Regex.Replace(appId ?? "", "[^A-Za-z0-9]", "_");
        }

        public static string IconFileName(string appId)
        {
            return IconKey(appId) + ".png";
        }

        /// <summary>Full winget arguments for one app. Silent first; the engine retries without --silent on failure.</summary>
        public static string BuildInstallArgs(AppDef app, bool silent)
        {
            return "install --id " + app.Id + " -e --source " + (app.IsStore ? "msstore" : "winget") +
                   " --accept-source-agreements --accept-package-agreements --disable-interactivity" +
                   (silent ? " --silent" : "");
        }

        private static void Validate()
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> categories = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (AppCategoryDef c in Categories)
                categories.Add(c.Key);
            foreach (AppDef a in Apps)
            {
                if (string.IsNullOrWhiteSpace(a.Id) || a.Id.Contains(" ")) throw new InvalidOperationException("Bad app id: " + a.Id);
                if (string.IsNullOrWhiteSpace(a.Name)) throw new InvalidOperationException("Empty app name: " + a.Id);
                if (!ids.Add(a.Id)) throw new InvalidOperationException("Duplicate app id: " + a.Id);
                if (!names.Add(a.Name)) throw new InvalidOperationException("Duplicate app name: " + a.Name);
                if (a.Source != "winget" && a.Source != "msstore") throw new InvalidOperationException("Bad app source: " + a.Id);
                if (!categories.Contains(a.Category)) throw new InvalidOperationException("Bad app category: " + a.Id + " (" + a.Category + ")");
            }
            if (Categories.Count == 0 || Categories[0].Key != "browsers") throw new InvalidOperationException("Browsers must be the first app category.");
        }
    }
}
