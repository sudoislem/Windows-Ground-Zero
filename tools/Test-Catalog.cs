using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading;
using System.Xml;
using GroundZero;

public static class TestCatalog
{
    private static int failures;
    private static int registryChecks, serviceChecks, taskChecks, appxChecks, appChecks, guardChecks;

    private static void Fail(string message)
    {
        Console.WriteLine("FAIL: " + message);
        failures++;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) Fail(message);
    }

    public static int Main(string[] args)
    {
        Console.WriteLine("Total tweaks: " + Catalog.TotalCount + " (Essential " + Catalog.EssentialCount + ", Ground Zero " + Catalog.GroundZeroCount + ", opt-in " + Catalog.OptInCount + ")");

        HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        HashSet<string> categories = new HashSet<string>(Catalog.Categories.Select(c => c.Key));
        Regex serviceName = new Regex(@"^[A-Za-z0-9_.\-]+$");
        Regex appxName = new Regex(@"^[A-Za-z0-9.*_\-]+$");
        HashSet<string> kinds = new HashSet<string> { "DWord", "String", "ExpandString", "QWord", "Binary" };

        // Validate every single tweak, registry value, service, task and package entry.
        foreach (TweakDef t in Catalog.Tweaks)
        {
            if (string.IsNullOrWhiteSpace(t.Id)) Fail("empty id");
            if (!ids.Add(t.Id)) Fail("duplicate tweak id: " + t.Id);
            if (string.IsNullOrWhiteSpace(t.Title)) Fail("empty title: " + t.Id);
            if (!titles.Add(t.Title)) Fail("duplicate title: " + t.Title);
            if (string.IsNullOrWhiteSpace(t.Description) || t.Description.Length < 20) Fail("short description: " + t.Id);
            if (!categories.Contains(t.CategoryKey)) Fail("unknown category: " + t.Id);
            if (t.Registry.Count == 0 && t.Services.Count == 0 && t.Tasks.Count == 0 && t.Appx.Count == 0 && t.Special == SpecialAction.None)
                Fail("tweak does nothing: " + t.Id);
            if (!Enum.IsDefined(typeof(SpecialAction), t.Special)) Fail("bad special action: " + t.Id);

            HashSet<string> regSeen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (RegMutation m in t.Registry)
            {
                registryChecks++;
                if (m.Hive != Catalog.LM && m.Hive != Catalog.CU) Fail("bad hive in " + t.Id + ": " + m.Hive);
                if (string.IsNullOrWhiteSpace(m.Key) || m.Key.StartsWith("\\") || m.Key.EndsWith("\\") || m.Key.Contains("\\\\"))
                    Fail("bad registry key in " + t.Id + ": " + m.Key);
                if (string.IsNullOrWhiteSpace(m.Name)) Fail("empty registry name in " + t.Id);
                if (!kinds.Contains(m.Kind)) Fail("bad registry kind in " + t.Id + ": " + m.Kind);
                if (m.Data == null) Fail("null registry data in " + t.Id + ": " + m.Name);
                if (m.Kind == "DWord" && !(m.Data is int)) Fail("DWord data not int in " + t.Id + ": " + m.Name);
                if ((m.Kind == "String" || m.Kind == "ExpandString") && !(m.Data is string)) Fail("String data not string in " + t.Id + ": " + m.Name);
                if (m.Kind == "QWord" && !(m.Data is long)) Fail("QWord data not long in " + t.Id + ": " + m.Name);
                if (!regSeen.Add(m.Hive + "|" + m.Key + "|" + m.Name)) Fail("duplicate registry value in " + t.Id + ": " + m.Key + "\\" + m.Name);
            }

            foreach (string s in t.Services)
            {
                serviceChecks++;
                if (!serviceName.IsMatch(s)) Fail("bad service name in " + t.Id + ": " + s);
            }
            if (t.Services.Count != t.Services.Distinct(StringComparer.OrdinalIgnoreCase).Count()) Fail("duplicate service in " + t.Id);

            foreach (string task in t.Tasks)
            {
                taskChecks++;
                if (!task.StartsWith("\\")) Fail("task path must start with \\ in " + t.Id + ": " + task);
                if (task.EndsWith("\\") || task.Contains("\\\\")) Fail("bad task path in " + t.Id + ": " + task);
                if (task.Split('\\').Length < 3) Fail("task path too short in " + t.Id + ": " + task);
            }
            if (t.Tasks.Count != t.Tasks.Distinct(StringComparer.OrdinalIgnoreCase).Count()) Fail("duplicate task in " + t.Id);

            foreach (string a in t.Appx)
            {
                appxChecks++;
                if (string.IsNullOrWhiteSpace(a) || !appxName.IsMatch(a)) Fail("bad package name in " + t.Id + ": " + a);
            }
            if (t.Appx.Count != t.Appx.Distinct(StringComparer.OrdinalIgnoreCase).Count()) Fail("duplicate package in " + t.Id);
        }

        string[] expected =
        {
            "apps.bing.news", "apps.promo.tips", "apps.xbox.gamebar", "apps.xbox.tasks", "apps.store",
            "apps.builtin.paint", "apps.partner.mcafee", "apps.onedrive", "apps.edge",
            "apps.win11.clipchamp", "apps.win11.crossdevice", "apps.win11.widgetsruntime",
            "telemetry.appcompat", "telemetry.sync", "telemetry.tasks2", "telemetry.recent", "telemetry.office",
            "ads.ai_extras", "ads.edge_extras", "ads.newsfeeds", "ads.taskbarbuttons", "ads.suggesttoasts",
            "ads.win11.start", "ads.win11.chat", "ads.win11.search",
            "svc.diagtrack", "svc.dmwappushservice", "svc.diagnosticshub.standardcollector.service", "svc.dps",
            "svc.cdpsvc", "svc.bthserv", "svc.hvhost", "svc.wbiosrvc", "svc.scardsvr", "svc.wpnservice",
            "svc.diagsvc", "svc.trkwks", "svc.printnotify", "svc.tzautoupdate", "svc.peerdistsvc",
            "svc.widgetservice", "perf.gamemode", "perf.a11y", "def.persist", "wu.persist"
        };
        foreach (string id in expected)
            if (!Catalog.Tweaks.Any(t => t.Id == id)) Fail("missing tweak: " + id);

        // Defender and Windows Update lists: "keep off permanently" (event guard) must be first.
        TweakDef firstDef = Catalog.Tweaks.First(t => t.CategoryKey == "defender");
        TweakDef firstWu = Catalog.Tweaks.First(t => t.CategoryKey == "windowsupdate");
        Check(firstDef.Id == "def.persist", "first Defender tweak must be def.persist, got " + firstDef.Id);
        Check(firstWu.Id == "wu.persist", "first Windows Update tweak must be wu.persist, got " + firstWu.Id);

        // One checkbox per app / package and per service (nothing grouped in one tweak).
        foreach (TweakDef t in Catalog.Tweaks)
        {
            if (t.Services.Count > 1 && t.CategoryKey != "defender" && t.CategoryKey != "windowsupdate")
                Fail("services are grouped in " + t.Id + ": " + string.Join(",", t.Services.ToArray()));
            if (t.CategoryKey == "services" && t.Services.Count != 1) Fail("service tweak without exactly one service: " + t.Id);
            if (t.CategoryKey == "services" && t.Services.Count == 1 && t.Id != "svc." + t.Services[0].ToLowerInvariant())
                Fail("service tweak id should match its service: " + t.Id);
            if (t.Appx.Count > 1) Fail("app packages are grouped in " + t.Id + ": " + string.Join(",", t.Appx.ToArray()));
            if (t.CategoryKey == "apps" && t.Appx.Count == 1 && t.Appx[0].Contains("*") && t.InEssential)
                Fail("wildcard partner tweak must not be in Essential: " + t.Id);
        }
        List<string> exactPackages = Catalog.Tweaks.Where(t => t.CategoryKey == "apps").SelectMany(t => t.Appx).Where(a => !a.Contains("*")).ToList();
        foreach (IGrouping<string, string> g in exactPackages.GroupBy(a => a, StringComparer.OrdinalIgnoreCase))
            if (g.Count() > 1) Fail("package listed in more than one tweak: " + g.Key);

        // Windows 11 options: hidden on Windows 10 builds, shown on Windows 11 builds.
        List<TweakDef> win11Tweaks = Catalog.Tweaks.Where(t => t.Windows11Only).ToList();
        Check(win11Tweaks.Count >= 7, "expected at least 7 Windows 11 tweaks, got " + win11Tweaks.Count);
        foreach (TweakDef t in win11Tweaks)
            if (!(t.Id.Contains(".win11.") || t.Id == "svc.widgetservice")) Fail("Windows 11 tweak id should say win11: " + t.Id);
        List<TweakDef> onWin10 = Catalog.SupportedTweaks(19044);
        List<TweakDef> onWin11 = Catalog.SupportedTweaks(22631);
        Check(onWin10.Count == Catalog.Tweaks.Count - win11Tweaks.Count, "Windows 10 supported count wrong");
        Check(!onWin10.Any(t => t.Windows11Only), "Windows 11 tweak leaked onto Windows 10");
        Check(onWin11.Count == Catalog.Tweaks.Count, "Windows 11 should get the full catalog");
        Check(onWin11.Any(t => t.Id == "ads.win11.start") && onWin11.Any(t => t.Id == "apps.win11.clipchamp") && onWin11.Any(t => t.Id == "svc.widgetservice"), "Windows 11 tweaks missing on build 22631");

        // Windows version support rule.
        Check(WindowsSupport.IsSupportedBuild(19041, "Windows 10 Pro"), "19041 should be supported");
        Check(WindowsSupport.IsSupportedBuild(19044, "Windows 10 Enterprise LTSC 2021"), "19044 should be supported");
        Check(WindowsSupport.IsSupportedBuild(22631, "Windows 11 Pro"), "22631 should be supported");
        Check(!WindowsSupport.IsSupportedBuild(18363, "Windows 10 Pro"), "18363 should be blocked");
        Check(!WindowsSupport.IsSupportedBuild(7601, "Windows 7 Ultimate"), "Windows 7 should be blocked");
        Check(!WindowsSupport.IsSupportedBuild(9600, "Windows 8.1 Pro"), "Windows 8.1 should be blocked");
        Check(!WindowsSupport.IsSupportedBuild(20348, "Windows Server 2022 Standard"), "Windows Server should be blocked");
        Check(WindowsSupport.IsWindows11Build(22631) && !WindowsSupport.IsWindows11Build(19044), "Windows 11 build detection wrong");
        Check(WindowsSupport.FriendlyName(22631, "Windows 10 Pro") == "Windows 11 Pro", "Windows 11 friendly name wrong");
        string blockedMessage = WindowsSupport.UnsupportedMessage(18363, "Windows 10 Pro");
        Check(blockedMessage.Contains("cannot run") && blockedMessage.Contains("18363") && blockedMessage.Contains("19041"), "unsupported message incomplete");

        foreach (TweakDef t in Catalog.Tweaks.Where(t => t.CategoryKey == "defender" || t.CategoryKey == "windowsupdate"))
            if (t.InEssential || t.InGroundZero) Fail("preset leak: " + t.Id);

        foreach (string id in new[] { "def.services", "wu.services" })
        {
            TweakDef t = Catalog.Tweaks.Single(x => x.Id == id);
            foreach (string svc in t.Services)
                if (!t.Registry.Any(m => m.Name == "Start" && Convert.ToInt32(m.Data) == 4 && m.Key.EndsWith("\\" + svc)))
                    Fail("missing start lock: " + id + " " + svc);
        }

        Console.WriteLine("Checked " + Catalog.TotalCount + " tweaks: " + registryChecks + " registry values, " + serviceChecks + " services, " + taskChecks + " tasks, " + appxChecks + " packages.");

        // ---------- Apps catalog (winget presets) ----------
        string[,] expectedApps =
        {
            { "Microsoft.VisualStudioCode", "winget" }, { "Brave.Brave", "winget" }, { "VideoLAN.VLC", "winget" },
            { "Discord.Discord", "winget" }, { "OpenJS.NodeJS.LTS", "winget" }, { "Spotify.Spotify", "winget" },
            { "OBSProject.OBSStudio", "winget" }, { "Valve.Steam", "winget" }, { "EpicGames.EpicGamesLauncher", "winget" },
            { "BlenderFoundation.Blender", "winget" }, { "7zip.7zip", "winget" }, { "RARLab.WinRAR", "winget" },
            { "ShareX.ShareX", "winget" }, { "Git.Git", "winget" }, { "Ollama.Ollama", "winget" },
            { "Audacity.Audacity", "winget" }, { "dotPDN.PaintDotNet", "winget" }, { "Google.GoogleDrive", "winget" },
            { "EclipseAdoptium.Temurin.25.JDK", "winget" }, { "EclipseAdoptium.Temurin.27.JDK", "winget" },
            { "TheDocumentFoundation.LibreOffice", "winget" }, { "Microsoft.WindowsTerminal", "winget" },
            { "ElementLabs.LMStudio", "winget" }, { "9NT1R1C2HH7J", "msstore" }, { "9P9XG917PWCJ", "msstore" },
            { "Anthropic.Claude", "winget" }, { "Anysphere.Cursor", "winget" }, { "Anomaly.OpenCode.Desktop", "winget" },
            { "ZedIndustries.Zed", "winget" }, { "Python.Python.3.15", "winget" }, { "GoLang.Go", "winget" },
            { "Rustlang.Rustup", "winget" }, { "RProject.R", "winget" }, { "BrechtSanders.WinLibs.POSIX.UCRT", "winget" },
            { "Mozilla.Firefox", "winget" }, { "Google.Chrome", "winget" }, { "Opera.Opera", "winget" }, { "Vivaldi.Vivaldi", "winget" },
            { "Hibbiki.Chromium", "winget" }, { "LibreWolf.LibreWolf", "winget" }, { "Mozilla.Thunderbird", "winget" },
            { "Telegram.TelegramDesktop", "winget" }, { "Zoom.Zoom", "winget" }, { "SlackTechnologies.Slack", "winget" },
            { "OpenWhisperSystems.Signal", "winget" }, { "Microsoft.Teams", "winget" }, { "TeamViewer.TeamViewer", "winget" },
            { "AnyDesk.AnyDesk", "winget" }, { "Notion.Notion", "winget" }, { "Obsidian.Obsidian", "winget" },
            { "Microsoft.PowerToys", "winget" }, { "Bitwarden.Bitwarden", "winget" }, { "KeePassXCTeam.KeePassXC", "winget" },
            { "Microsoft.PowerShell", "winget" }, { "Docker.DockerDesktop", "winget" }, { "JetBrains.Toolbox", "winget" },
            { "JetBrains.IntelliJIDEA.Community", "winget" }, { "JetBrains.PyCharm.Community", "winget" },
            { "Microsoft.VisualStudio.2022.Community", "winget" }, { "Google.AndroidStudio", "winget" }, { "Postman.Postman", "winget" },
            { "DBeaver.DBeaver.Community", "winget" }, { "WinSCP.WinSCP", "winget" }, { "PuTTY.PuTTY", "winget" },
            { "WiresharkFoundation.Wireshark", "winget" }, { "Notepad++.Notepad++", "winget" }, { "SublimeHQ.SublimeText.4", "winget" },
            { "Neovim.Neovim", "winget" }, { "GitHub.cli", "winget" }, { "GIMP.GIMP.3", "winget" }, { "Inkscape.Inkscape", "winget" },
            { "KDE.Krita", "winget" }, { "KDE.Kdenlive", "winget" }, { "HandBrake.HandBrake", "winget" }, { "qBittorrent.qBittorrent", "winget" },
            { "Apple.iTunes", "winget" }, { "Ubisoft.Connect", "winget" }, { "ElectronicArts.EADesktop", "winget" }, { "GOG.Galaxy", "winget" },
            { "Unity.UnityHub", "winget" }, { "GodotEngine.GodotEngine", "winget" }, { "voidtools.Everything", "winget" },
            { "Rufus.Rufus", "winget" }, { "CPUID.CPU-Z", "winget" }, { "TechPowerUp.GPU-Z", "winget" }, { "REALiX.HWiNFO", "winget" },
            { "CrystalDewWorld.CrystalDiskInfo", "winget" }, { "CrystalDewWorld.CrystalDiskMark", "winget" },
            { "AntibodySoftware.WizTree", "winget" }, { "Proton.ProtonVPN", "winget" }, { "WireGuard.WireGuard", "winget" },
            { "Tailscale.Tailscale", "winget" }, { "Adobe.Acrobat.Reader.64-bit", "winget" }, { "SumatraPDF.SumatraPDF", "winget" },
            { "Microsoft.WSL", "winget" }, { "Oracle.VirtualBox", "winget" }
        };
        Check(AppsCatalog.Apps.Count >= expectedApps.GetLength(0), "app count should be at least " + expectedApps.GetLength(0) + ", got " + AppsCatalog.Apps.Count);
        string iconDir = Path.Combine(Environment.CurrentDirectory, "assets", "icons");
        Check(Directory.Exists(iconDir), "assets/icons folder missing");
        byte[] pngMagic = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        foreach (AppDef app in AppsCatalog.Apps)
        {
            appChecks++;
            if (string.IsNullOrWhiteSpace(app.Name)) Fail("app name missing: " + app.Id);
            string iconPath = Path.Combine(iconDir, AppsCatalog.IconFileName(app.Id));
            if (!File.Exists(iconPath)) { Fail("missing icon for app: " + app.Id + " (" + AppsCatalog.IconFileName(app.Id) + ")"); continue; }
            byte[] head = File.ReadAllBytes(iconPath).Take(8).ToArray();
            if (!head.SequenceEqual(pngMagic)) Fail("icon is not a PNG: " + AppsCatalog.IconFileName(app.Id));
            if (new FileInfo(iconPath).Length < 200) Fail("icon file looks empty: " + AppsCatalog.IconFileName(app.Id));
            if (app.IsStore)
            {
                Check(app.DisplayCommand == "winget install --id " + app.Id + " --source msstore", "store command mismatch: " + app.Id);
                string storeArgs = AppsCatalog.BuildInstallArgs(app, true);
                Check(storeArgs.Contains("--source msstore"), "store args source: " + app.Id);
                Check(storeArgs.Contains("--silent"), "silent args: " + app.Id);
            }
            else
            {
                Check(app.DisplayCommand == "winget install --id " + app.Id + " -e", "winget command mismatch: " + app.Id);
                string wingetArgs = AppsCatalog.BuildInstallArgs(app, false);
                Check(wingetArgs.Contains("--source winget"), "winget args source: " + app.Id);
                Check(!wingetArgs.Contains("--silent"), "non-silent args: " + app.Id);
            }
            string full = AppsCatalog.BuildInstallArgs(app, true);
            Check(full.Contains("install --id " + app.Id + " -e"), "install args id: " + app.Id);
            Check(full.Contains("--accept-source-agreements") && full.Contains("--accept-package-agreements"), "accept flags: " + app.Id);
        }
        foreach (string[] row in Enumerable.Range(0, expectedApps.GetLength(0)).Select(i => new[] { expectedApps[i, 0], expectedApps[i, 1] }))
        {
            AppDef app = AppsCatalog.Apps.FirstOrDefault(a => a.Id == row[0]);
            if (app == null) { Fail("missing app: " + row[0]); continue; }
            Check(app.Source == row[1], "app source mismatch: " + row[0]);
        }
        Check(AppsCatalog.Apps.Select(a => a.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == AppsCatalog.Apps.Count, "duplicate app ids");
        Check(AppsCatalog.Apps.Select(a => AppsCatalog.IconFileName(a.Id)).Distinct(StringComparer.OrdinalIgnoreCase).Count() == AppsCatalog.Apps.Count, "two apps share one icon file name");
        if (Directory.Exists(iconDir))
        {
            List<string> iconFiles = Directory.GetFiles(iconDir, "*.png").Select(Path.GetFileName).ToList();
            List<string> wanted = AppsCatalog.Apps.Select(a => AppsCatalog.IconFileName(a.Id)).ToList();
            foreach (string extra in iconFiles.Where(f => !wanted.Contains(f, StringComparer.OrdinalIgnoreCase)))
                Fail("icon file has no app: " + extra);
            Check(iconFiles.Count == AppsCatalog.Apps.Count, "icon file count " + iconFiles.Count + " should match app count " + AppsCatalog.Apps.Count);
        }
        Check(AppsCatalog.IconKey("Mozilla.Firefox") == "Mozilla_Firefox", "icon key sanitizing wrong");
        Check(AppsCatalog.IconFileName("Adobe.Acrobat.Reader.64-bit") == "Adobe_Acrobat_Reader_64_bit.png", "icon file name wrong");
        Console.WriteLine("Checked " + AppsCatalog.Apps.Count + " apps, each with its own embedded logo.");

        // ---------- Activation / PowerShell commands ----------
        Check(AppsCatalog.ActivateMethod1 == "irm https://get.activated.win | iex", "method 1 command changed");
        Check(AppsCatalog.ActivateMethod2 == "iex (curl.exe -s --doh-url https://1.1.1.1/dns-query https://get.activated.win | Out-String)", "method 2 command changed");
        Check(AppsCatalog.AllowScriptsCommand == "Set-ExecutionPolicy -Scope CurrentUser -ExecutionPolicy RemoteSigned -Force", "allow-scripts command changed");
        Check(AppsCatalog.WingetSetupCommands.Length == 3, "winget setup should have 3 commands");
        Check(AppsCatalog.WingetSetupCommands[0] == "Install-PackageProvider -Name NuGet -Force", "setup command 1 changed");
        Check(AppsCatalog.WingetSetupCommands[1] == "Install-Module -Name Microsoft.WinGet.Client -Force -Repository PSGallery", "setup command 2 changed");
        Check(AppsCatalog.WingetSetupCommands[2] == "Repair-WinGetPackageManager -AllUsers -Force -Latest", "setup command 3 changed");
        Check(Engine.IsPolicyAllowingScripts("RemoteSigned"), "RemoteSigned should be allowed");
        Check(Engine.IsPolicyAllowingScripts("Unrestricted"), "Unrestricted should be allowed");
        Check(Engine.IsPolicyAllowingScripts("Bypass"), "Bypass should be allowed");
        Check(!Engine.IsPolicyAllowingScripts("Restricted"), "Restricted should be blocked");
        Check(!Engine.IsPolicyAllowingScripts("AllSigned"), "AllSigned should be blocked");
        Check(!Engine.IsPolicyAllowingScripts("Undefined"), "Undefined should be blocked");
        Check(!Engine.IsPolicyAllowingScripts(""), "empty policy should be blocked");
        string launchArgs = Engine.BuildPowerShellArguments(AppsCatalog.ActivateMethod1);
        Check(launchArgs.Contains("-NoExit") && launchArgs.Contains("-ExecutionPolicy Bypass"), "launch args missing flags");
        Check(launchArgs.Contains("-Command \"" + AppsCatalog.ActivateMethod1 + "\""), "launch args missing command");
        string dohArgs = Engine.BuildPowerShellArguments(AppsCatalog.ActivateMethod2);
        Check(dohArgs.Contains("--doh-url https://1.1.1.1/dns-query"), "launch args lost DoH command");
        Check(!Engine.BuildPowerShellArguments(null).Contains("-Command"), "plain PowerShell should have no command");

        // ---------- event-driven guard task XML ----------
        string dir = Path.Combine(Path.GetTempPath(), "gz-test");
        Directory.CreateDirectory(dir);
        foreach (string id in new[] { "defender", "windowsupdate" })
        {
            string scriptPath = Path.Combine(dir, id + "-guard.ps1");
            string xml = Engine.BuildGuardTaskXml(id, scriptPath);
            guardChecks++;
            Check(xml.Contains("<BootTrigger>"), id + " guard: missing boot trigger");
            Check(xml.Contains("<EventTrigger>"), id + " guard: missing event trigger");
            Check(!xml.Contains("Repetition") && !xml.Contains("Interval"), id + " guard: should not use a timer");
            Check(!xml.Contains("Minutes 15") && !xml.Contains("every 15 minutes"), id + " guard: still mentions 15-minute timer");
            Check(xml.Contains("S-1-5-18") && xml.Contains("<Hidden>true</Hidden>"), id + " guard: must run as hidden SYSTEM");
            Check(xml.Contains("<ExecutionTimeLimit>PT10M</ExecutionTimeLimit>"), id + " guard: missing time limit");

            XmlDocument doc = new XmlDocument();
            try { doc.LoadXml(xml); }
            catch (Exception ex) { Fail(id + " guard XML is not valid XML: " + ex.Message); continue; }
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("t", "http://schemas.microsoft.com/windows/2004/02/mit/task");
            XmlNode subNode = doc.SelectSingleNode("//t:EventTrigger/t:Subscription", ns);
            Check(subNode != null, id + " guard: missing subscription");
            if (subNode != null)
            {
                XmlDocument sub = new XmlDocument();
                try { sub.LoadXml(subNode.InnerText); }
                catch (Exception ex) { Fail(id + " guard subscription is not valid XML: " + ex.Message); continue; }
                XmlNode sel = sub.SelectSingleNode("//Select");
                Check(sel != null && sel.InnerText.Contains("Service Control Manager"), id + " guard: subscription missing SCM query");
                Check(sel != null && sel.InnerText.Contains("*[EventData["), id + " guard: EventData predicate must use *[EventData[...]] for Event Log XPath");
                if (id == "defender")
                {
                    Check(sel != null && sel.InnerText.Contains("WinDefend") && sel.InnerText.Contains("SecurityHealthService"), "defender guard subscription missing service names");
                    Check(sub.SelectNodes("//Select").Count == 2, "defender guard should watch System and Defender logs");
                }
                else
                {
                    Check(sel != null && sel.InnerText.Contains("wuauserv") && sel.InnerText.Contains("WaaSMedicSvc"), "update guard subscription missing service names");
                }
                // The query XML inside <Subscription> must be the raw XPath, not double-escaped.
                Check(subNode.InnerText.StartsWith("<QueryList>"), id + " guard: subscription is double-escaped");
            }
            Check(doc.SelectSingleNode("//t:Exec/t:Arguments", ns).InnerText.Contains("-ExecutionPolicy Bypass"), id + " guard: exec args");
        }
        Console.WriteLine("Checked " + guardChecks + " event guard task definitions.");

        // ---------- Safe engine checks ----------
        List<string> logs = new List<string>();
        Engine engine = new Engine(delegate(string l, string m) { logs.Add(l + ":" + m); });

        string wingetVersion = engine.GetWingetVersion();
        Console.WriteLine("winget: " + (wingetVersion.Length > 0 ? wingetVersion : "not found"));
        if (wingetVersion.Length > 0)
        {
            HashSet<string> installedIds = engine.GetInstalledAppIds();
            Console.WriteLine("Installed app ids detected: " + installedIds.Count);
            Check(engine.IsWingetAvailable(), "IsWingetAvailable should be true");
        }

        PowerShellPolicyInfo policy = Engine.GetPowerShellPolicy();
        Console.WriteLine("PowerShell policy: " + policy.Policy + " allowed=" + policy.Allowed + " (" + policy.Message + ")");
        Check(!string.IsNullOrEmpty(policy.Policy), "could not read PowerShell execution policy");

        bool defState = engine.IsDefenderTurnedOffByGroundZero();
        bool wuState = engine.IsWindowsUpdateTurnedOffByGroundZero();
        Console.WriteLine("Detected state: Defender off=" + defState + ", Windows Update off=" + wuState);

        RollbackResult nullRollback = engine.Rollback(null);
        if (nullRollback == null || nullRollback.Errors.Count == 0) Fail("rollback(null) should report an error");

        engine.BeginSession("custom", "Test cancelled", false, null);
        CancellationTokenSource cts = new CancellationTokenSource();
        cts.Cancel();
        RunSummary stopped = engine.ApplyPlan(new List<TweakDef> { new TweakDef { Id = "test.cancel", Title = "Test", Description = "Test tweak", CategoryKey = "apps" } }, cts.Token, null, null);
        if (!stopped.Stopped || stopped.Completed != 0) Fail("cancelled plan should stop before any tweak");

        engine.BeginSession("custom", "Test empty", false, null);
        RunSummary empty = engine.ApplyPlan(new List<TweakDef> { new TweakDef { Id = "test.empty", Title = "Test", Description = "Test tweak", CategoryKey = "apps" } }, CancellationToken.None, null, null);
        if (empty.Stopped || empty.Applied != 1 || empty.Failed != 0) Fail("empty tweak should apply cleanly");

        if (!Engine.IsAdministrator())
        {
            ReenableResult defDenied = engine.ReenableDefender();
            if (defDenied.Errors.Count == 0) Fail("non-admin Defender restore should report an error");
            ReenableResult wuDenied = engine.ReenableWindowsUpdate();
            if (wuDenied.Errors.Count == 0) Fail("non-admin Windows Update restore should report an error");
        }

        if (args != null && args.Contains("--live-task"))
        {
            // Real test: disable a SYSTEM-only task that schtasks denies to administrators.
            MethodInfo mi = typeof(Engine).GetMethod("ChangeTasks", BindingFlags.NonPublic | BindingFlags.Instance);
            object rep = mi.Invoke(engine, new object[] { new List<string> { @"\Microsoft\Windows\SettingSync\BackgroundUploadTask" }, true });
            Type rt = rep.GetType();
            List<string> changed = (List<string>)rt.GetField("Changed").GetValue(rep);
            List<string> failed = (List<string>)rt.GetField("Failed").GetValue(rep);
            Dictionary<string, string> errors = (Dictionary<string, string>)rt.GetField("Errors").GetValue(rep);
            Console.WriteLine("Live protected-task disable: changed=" + changed.Count + " failed=" + failed.Count);
            foreach (KeyValuePair<string, string> kv in errors) Console.WriteLine("  " + kv.Key + ": " + kv.Value);
            if (changed.Count != 1 || failed.Count != 0) Fail("live protected-task disable did not work");
        }

        // ---------- Startup apps engine (read-only checks here; the live test toggles a real entry) ----------
        List<StartupEntry> startup = engine.GetStartupEntries();
        Check(startup != null, "GetStartupEntries returned null");
        Console.WriteLine("Startup entries detected: " + (startup == null ? 0 : startup.Count));
        if (startup != null)
        {
            Check(startup.Select(e => e.Id).Distinct().Count() == startup.Count, "duplicate startup entry ids");
            foreach (StartupEntry e in startup)
            {
                Check(!string.IsNullOrEmpty(e.Name) && !string.IsNullOrEmpty(e.Command) && !string.IsNullOrEmpty(e.Location), "startup entry fields missing: " + e.Id);
                Check(e.Hive == Catalog.CU || e.Hive == Catalog.LM, "bad startup hive: " + e.Id);
                Check(e.ApprovalKey.StartsWith(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved", StringComparison.OrdinalIgnoreCase), "bad startup approval key: " + e.Id);
                Check(e.Kind == "Run" || e.Kind == "Run32" || e.Kind == "StartupFolder", "bad startup kind: " + e.Id);
            }
            for (int i = 1; i < startup.Count; i++)
                if (!startup[i - 1].Enabled && startup[i].Enabled) Fail("startup list should be sorted with enabled entries first");
        }
        string startupError;
        Check(!engine.SetStartupEnabled(null, true, out startupError) && !string.IsNullOrEmpty(startupError), "SetStartupEnabled(null) should report an error");

        // Write guard scripts + task XML so PowerShell can parse the scripts and an elevated test can register the XML.
        foreach (string id in new[] { "defender", "windowsupdate" })
        {
            string script = id == "defender" ? Engine.BuildDefenderGuardScript() : Engine.BuildUpdateGuardScript();
            string scriptPath = Path.Combine(dir, id + "-guard.ps1");
            File.WriteAllText(scriptPath, script);
            File.WriteAllText(Path.Combine(dir, id + "-task.xml"), Engine.BuildGuardTaskXml(id, scriptPath), new System.Text.UnicodeEncoding(false, true));

            // Marker script for the live event-trigger test: records that Task Scheduler fired the task.
            string marker = Path.Combine(dir, id + "-fired.txt");
            string markerScript = Path.Combine(dir, id + "-marker.ps1");
            File.WriteAllText(markerScript, "$ErrorActionPreference='SilentlyContinue'; Add-Content -Path '" + marker.Replace("'", "''") + "' -Value ([DateTime]::Now.ToString('o'))");
            File.WriteAllText(Path.Combine(dir, id + "-test-task.xml"), Engine.BuildGuardTaskXml(id, markerScript), new System.Text.UnicodeEncoding(false, true));
        }
        Console.WriteLine("Guard scripts and task XML written to " + dir);

        Console.WriteLine(failures == 0 ? "ALL CHECKS PASSED" : failures + " CHECK(S) FAILED");
        return failures == 0 ? 0 : 1;
    }
}
