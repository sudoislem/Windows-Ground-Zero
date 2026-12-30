using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundZero
{
    public static partial class Catalog
    {
        /// <summary>Tweaks that apply to this Windows build. Windows 11 tweaks stay hidden on Windows 10.</summary>
        public static List<TweakDef> SupportedTweaks(int build)
        {
            bool win11 = WindowsSupport.IsWindows11Build(build);
            return Tweaks.Where(t => !t.Windows11Only || win11).ToList();
        }

        private static void MoveFirst(string categoryKey, string id)
        {
            TweakDef first = Tweaks.FirstOrDefault(t => t.Id == id);
            if (first == null) return;
            Tweaks.Remove(first);
            int index = Tweaks.FindIndex(t => t.CategoryKey == categoryKey);
            if (index < 0) Tweaks.Add(first);
            else Tweaks.Insert(index, first);
        }

        // ---------- one checkbox per preinstalled app (no bundles) ----------
        private static void AddAppx(string id, string title, string package, RiskLevel risk, bool essential, bool gz, bool win11 = false)
        {
            Add(new TweakDef
            {
                Id = id, CategoryKey = "apps",
                Title = title,
                Description = "Removes the " + title + " app (" + package + ") for all users and from new accounts. " +
                    (risk == RiskLevel.Advanced
                        ? "This removal cannot be undone from inside Ground Zero; a System Restore point can bring it back."
                        : "You can install it again from the Microsoft Store later if you need it."),
                Risk = risk, InEssential = essential, InGroundZero = gz, Windows11Only = win11,
                Appx = { package }
            });
        }

        private static void AddPartnerApp(string id, string title, string pattern)
        {
            Add(new TweakDef
            {
                Id = id, CategoryKey = "apps",
                Title = title,
                Description = "Removes installed Store apps that match " + pattern + " (" + title + "). Only packages that are installed are touched. Not included in either preset; you can install the app again from the Store later.",
                Risk = RiskLevel.Moderate, InEssential = false, InGroundZero = false,
                Appx = { pattern }
            });
        }

        private static void BuildAppsSplit()
        {
            // Bing apps
            AddAppx("apps.bing.news", "Bing News", "Microsoft.BingNews", RiskLevel.Safe, true, true);
            AddAppx("apps.bing.weather", "Bing Weather", "Microsoft.BingWeather", RiskLevel.Safe, true, true);
            AddAppx("apps.bing.finance", "Bing Finance", "Microsoft.BingFinance", RiskLevel.Safe, true, true);
            AddAppx("apps.bing.sports", "Bing Sports", "Microsoft.BingSports", RiskLevel.Safe, true, true);

            // Promoted and low-value Store apps
            AddAppx("apps.promo.gethelp", "Get Help", "Microsoft.GetHelp", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.tips", "Tips (Get Started)", "Microsoft.Getstarted", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.feedback", "Feedback Hub", "Microsoft.WindowsFeedbackHub", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.mixedreality", "Mixed Reality Portal", "Microsoft.MixedReality.Portal", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.officehub", "Microsoft 365 (Office) Hub", "Microsoft.MicrosoftOfficeHub", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.oneconnect", "OneConnect", "Microsoft.OneConnect", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.sway", "Sway", "Microsoft.Sway", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.wallet", "Wallet", "Microsoft.Wallet", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.3dviewer", "3D Viewer", "Microsoft.Microsoft3DViewer", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.print3d", "Print 3D", "Microsoft.Print3D", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.3dbuilder", "3D Builder", "Microsoft.3DBuilder", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.skype", "Skype", "Microsoft.SkypeApp", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.yourphone", "Phone Link (Your Phone)", "Microsoft.YourPhone", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.people", "People", "Microsoft.People", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.maps", "Maps", "Microsoft.WindowsMaps", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.solitaire", "Solitaire Collection", "Microsoft.MicrosoftSolitaireCollection", RiskLevel.Safe, true, true);
            AddAppx("apps.promo.swayoffice", "Sway (Office)", "Microsoft.Office.Sway", RiskLevel.Safe, true, true);

            // Xbox apps and tasks
            AddAppx("apps.xbox.console", "Xbox Console Companion", "Microsoft.XboxApp", RiskLevel.Moderate, true, true);
            AddAppx("apps.xbox.gamebar", "Xbox Game Bar", "Microsoft.XboxGamingOverlay", RiskLevel.Moderate, true, true);
            AddAppx("apps.xbox.overlay", "Xbox Game Bar Overlay", "Microsoft.XboxGameOverlay", RiskLevel.Moderate, true, true);
            AddAppx("apps.xbox.identity", "Xbox Identity Provider", "Microsoft.XboxIdentityProvider", RiskLevel.Moderate, true, true);
            AddAppx("apps.xbox.speech", "Xbox Speech-to-Text Overlay", "Microsoft.XboxSpeechToTextOverlay", RiskLevel.Moderate, true, true);
            AddAppx("apps.xbox.app", "Xbox App / Game Pass", "Microsoft.GamingApp", RiskLevel.Moderate, true, true);
            AddAppx("apps.xbox.tcui", "Xbox TCUI", "Microsoft.Xbox.TCUI", RiskLevel.Moderate, true, true);
            Add(new TweakDef
            {
                Id = "apps.xbox.tasks", CategoryKey = "apps",
                Title = "Xbox Game Save scheduled tasks",
                Description = "Disables the two Xbox Live Game Save logon tasks. Uncheck if you play Xbox titles or use Game Pass cloud saves.",
                Risk = RiskLevel.Moderate, InEssential = true, InGroundZero = true,
                Tasks = { @"\Microsoft\XblGameSave\XblGameSaveTask", @"\Microsoft\XblGameSave\XblGameSaveTaskLogon" }
            });

            // Store
            AddAppx("apps.store", "Microsoft Store", "Microsoft.WindowsStore", RiskLevel.Advanced, false, true);
            AddAppx("apps.store.purchase", "Store Purchase App", "Microsoft.StorePurchaseApp", RiskLevel.Advanced, false, true);

            // Every other built-in consumer app
            AddAppx("apps.builtin.calculator", "Calculator", "Microsoft.WindowsCalculator", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.camera", "Camera", "Microsoft.WindowsCamera", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.clock", "Clock (Alarms)", "Microsoft.WindowsAlarms", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.soundrecorder", "Sound Recorder", "Microsoft.WindowsSoundRecorder", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.stickynotes", "Sticky Notes", "Microsoft.MicrosoftStickyNotes", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.paint", "Paint", "Microsoft.Paint", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.photos", "Photos", "Microsoft.Windows.Photos", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.snippingtool", "Snipping Tool", "Microsoft.ScreenSketch", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.notepad", "Notepad", "Microsoft.WindowsNotepad", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.mediaplayer", "Media Player (Zune Music)", "Microsoft.ZuneMusic", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.movies", "Movies & TV (Zune Video)", "Microsoft.ZuneVideo", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.mail", "Mail & Calendar", "microsoft.windowscommunicationsapps", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.outlook", "Outlook (new)", "Microsoft.OutlookForWindows", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.todo", "Microsoft To Do", "Microsoft.Todos", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.journal", "Journal", "Microsoft.MicrosoftJournal", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.powerautomate", "Power Automate", "Microsoft.PowerAutomateDesktop", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.quickassist", "Quick Assist", "MicrosoftCorporationII.QuickAssist", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.cortana", "Cortana", "Microsoft.549981C3F5F10", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.onenote", "OneNote", "Microsoft.Office.OneNote", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.teams", "Microsoft Teams (work or school)", "MSTeams", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.teamsconsumer", "Microsoft Teams (personal)", "MicrosoftTeams", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.terminal", "Windows Terminal", "Microsoft.WindowsTerminal", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.devhome", "Dev Home", "Microsoft.Windows.DevHome", RiskLevel.Advanced, false, true);
            AddAppx("apps.builtin.people", "People (Windows 11)", "Microsoft.Windows.People", RiskLevel.Advanced, false, true);

            // Preinstalled partner and promoted apps (opt-in, one checkbox per vendor)
            AddPartnerApp("apps.partner.mcafee", "McAfee apps", "*McAfee*");
            AddPartnerApp("apps.partner.spotify", "Spotify (Store app)", "*Spotify*");
            AddPartnerApp("apps.partner.tiktok", "TikTok", "*TikTok*");
            AddPartnerApp("apps.partner.candycrush", "Candy Crush", "*CandyCrush*");
            AddPartnerApp("apps.partner.disney", "Disney apps", "*Disney*");
            AddPartnerApp("apps.partner.netflix", "Netflix", "*Netflix*");
            AddPartnerApp("apps.partner.amazon", "Amazon apps", "*Amazon*");
            AddPartnerApp("apps.partner.dropbox", "Dropbox (Store app)", "*Dropbox*");
            AddPartnerApp("apps.partner.roblox", "Roblox", "*Roblox*");
            AddPartnerApp("apps.partner.linkedin", "LinkedIn", "*LinkedIn*");
            AddPartnerApp("apps.partner.facebook", "Facebook", "*Facebook*");
            AddPartnerApp("apps.partner.twitter", "Twitter / X", "*Twitter*");
            AddPartnerApp("apps.partner.instagram", "Instagram", "*Instagram*");
            AddPartnerApp("apps.partner.hulu", "Hulu", "*Hulu*");
            AddPartnerApp("apps.partner.duolingo", "Duolingo", "*Duolingo*");
            AddPartnerApp("apps.partner.adobe", "Adobe trials", "*Adobe*");

            // Kept from before
            Add(new TweakDef
            {
                Id = "apps.onedrive", CategoryKey = "apps",
                Title = "Microsoft OneDrive",
                Description = "Uninstalls OneDrive, removes its startup entry and clears its application data. Your synced cloud files in the OneDrive folder are never touched.",
                Risk = RiskLevel.Moderate, InEssential = true, InGroundZero = true,
                Special = SpecialAction.OneDrive
            });

            Add(new TweakDef
            {
                Id = "apps.edge", CategoryKey = "apps",
                Title = "Microsoft Edge & Edge Update",
                Description = "Force-uninstalls Edge, removes its update tasks and shortcuts, and blocks automatic reinstall through EdgeUpdate policy. WebView2 runtime is explicitly allowed to stay and update. Major Windows feature updates may still restore Edge.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = true,
                Special = SpecialAction.Edge,
                Registry =
                {
                    D(LM, LM_EDGEUPDATE_POL, "InstallDefault", 0),
                    D(LM, LM_EDGEUPDATE_POL, "UpdateDefault", 0),
                    D(LM, LM_EDGEUPDATE_POL, "Install{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}", 0),
                    D(LM, LM_EDGEUPDATE_POL, "Update{56EB18F8-B008-4CBD-B6D2-8C97FE7E9062}", 0),
                    D(LM, LM_EDGEUPDATE_POL, "Install{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", 1),
                    D(LM, LM_EDGEUPDATE_POL, "Update{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", 1),
                    D(LM, LM_EDGE_POL, "BackgroundModeEnabled", 0),
                    D(LM, LM_EDGE_POL, "StartupBoostEnabled", 0)
                }
            });
        }

        // ---------- one checkbox per service (no bundles) ----------
        private static void AddSvc(string name, string title, RiskLevel risk, bool essential, bool gz, string impact, bool win11 = false)
        {
            Add(new TweakDef
            {
                Id = "svc." + name.ToLowerInvariant(),
                CategoryKey = "services",
                Title = title,
                Description = "Stops and disables " + title + " (" + name + "). " + impact,
                Risk = risk, InEssential = essential, InGroundZero = gz, Windows11Only = win11,
                Services = { name }
            });
        }

        private static void BuildServicesSplit()
        {
            // Telemetry pipeline
            AddSvc("DiagTrack", "Connected User Experiences and Telemetry", RiskLevel.Safe, true, true,
                "Windows stops sending diagnostic and usage data through this service.");
            AddSvc("dmwappushservice", "WAP Push Message Routing Service", RiskLevel.Safe, true, true,
                "Stops device management push messages; not needed on a personal PC without mobile device management.");
            AddSvc("diagnosticshub.standardcollector.service", "Diagnostics Hub Standard Collector", RiskLevel.Safe, true, true,
                "Stops the Visual Studio diagnostics collector; normal app use is unaffected.");

            // Xbox
            AddSvc("XblAuthManager", "Xbox Live Auth Manager", RiskLevel.Moderate, true, true,
                "Xbox and Game Pass sign-in stop working.");
            AddSvc("XblGameSave", "Xbox Live Game Save", RiskLevel.Moderate, true, true,
                "Xbox cloud saves stop working.");
            AddSvc("XboxGipSvc", "Xbox Accessory Management", RiskLevel.Moderate, true, true,
                "Xbox controllers and accessories lose their special features.");
            AddSvc("XboxNetApiSvc", "Xbox Live Networking Service", RiskLevel.Moderate, true, true,
                "Xbox network helpers stop working.");

            // Maps, demo and media sharing
            AddSvc("MapsBroker", "Downloaded Maps Manager", RiskLevel.Safe, true, true,
                "Offline maps stop loading; online map apps still work.");
            AddSvc("RetailDemo", "Retail Demo Service", RiskLevel.Safe, true, true,
                "Stops the in-store demo mode service; not used on a home PC.");
            AddSvc("AJRouter", "AllJoyn Router Service", RiskLevel.Safe, true, true,
                "Stops AllJoyn device discovery; normal Wi-Fi is unaffected.");
            AddSvc("WMPNetworkSvc", "Windows Media Player Network Sharing Service", RiskLevel.Safe, true, true,
                "Stops media library sharing over the network; local media still plays.");

            AddSvc("SysMain", "SysMain (Superfetch)", RiskLevel.Safe, true, true,
                "Stops background app prefetching. Usually fine on SSDs; leave it on for old hard drives.");

            // Insider, payments and device helpers
            AddSvc("wisvc", "Windows Insider Service", RiskLevel.Safe, true, true,
                "Stops Insider Preview enrollment and settings.");
            AddSvc("SEMgrSvc", "Payments and NFC/SE Manager", RiskLevel.Safe, true, true,
                "NFC payments and secure element access stop working.");
            AddSvc("WalletService", "Wallet Service", RiskLevel.Safe, true, true,
                "Stops the old Wallet service; most modern payments do not use it.");
            AddSvc("QWAVE", "Quality Windows Audio Video Experience", RiskLevel.Safe, true, true,
                "Stops network quality helpers for audio and video streaming.");
            AddSvc("WPDBusEnum", "Portable Device Enumerator Service", RiskLevel.Safe, true, true,
                "Some portable media players are no longer detected as media devices; USB drives still work.");

            AddSvc("WSearch", "Windows Search (WSearch)", RiskLevel.Moderate, false, true,
                "Stops content indexing. Start menu search still finds apps and settings, but file-content search is slower.");

            // Diagnostics
            AddSvc("DPS", "Diagnostic Policy Service", RiskLevel.Moderate, false, true,
                "Windows troubleshooters and automatic diagnostics stop working.");
            AddSvc("WdiServiceHost", "Diagnostic Service Host", RiskLevel.Moderate, false, true,
                "Some troubleshooting and diagnostic tools stop working.");
            AddSvc("WdiSystemHost", "Diagnostic System Host", RiskLevel.Moderate, false, true,
                "Some troubleshooting and diagnostic tools stop working.");
            AddSvc("PcaSvc", "Program Compatibility Assistant", RiskLevel.Moderate, false, true,
                "Windows stops watching programs for compatibility problems and applying automatic fixes.");
            AddSvc("diagsvc", "Diagnostic Execution Service", RiskLevel.Moderate, false, true,
                "Standard diagnostic collectors stop running.");

            AddSvc("Spooler", "Print Spooler", RiskLevel.Advanced, false, true,
                "Printing, Print to PDF and XPS export stop working until you turn it back on.");

            // Remote access
            AddSvc("TermService", "Remote Desktop Services", RiskLevel.Moderate, false, true,
                "This PC can no longer host Remote Desktop sessions.");
            AddSvc("SessionEnv", "Remote Desktop Configuration", RiskLevel.Moderate, false, true,
                "Remote Desktop configuration stops working; your local display is unaffected.");
            AddSvc("UmRdpService", "Remote Desktop Services UserMode Port Redirector", RiskLevel.Moderate, false, true,
                "Remote Desktop drive, printer and port redirection stops working.");
            AddSvc("RemoteRegistry", "Remote Registry", RiskLevel.Moderate, false, true,
                "Remote computers can no longer read this PC's registry.");
            AddSvc("RemoteAccess", "Routing and Remote Access", RiskLevel.Moderate, false, true,
                "Stops the built-in remote access routing service; normal networking is unaffected.");

            AddSvc("lfsvc", "Geolocation Service", RiskLevel.Moderate, true, true,
                "Location-aware apps, Find My Device and automatic time zone detection stop working.");

            // Hotspot and network discovery
            AddSvc("icssvc", "Windows Mobile Hotspot Service", RiskLevel.Moderate, false, true,
                "The Mobile Hotspot feature stops working; normal Wi-Fi is unaffected.");
            AddSvc("SharedAccess", "Internet Connection Sharing (ICS)", RiskLevel.Moderate, false, true,
                "Internet connection sharing between network adapters stops working.");
            AddSvc("SSDPSRV", "SSDP Discovery", RiskLevel.Moderate, false, true,
                "DLNA media sharing and some LAN device discovery stop working.");
            AddSvc("upnphost", "UPnP Device Host", RiskLevel.Moderate, false, true,
                "UPnP devices and automatic port mappings stop working.");
            AddSvc("fdPHost", "Function Discovery Provider Host", RiskLevel.Moderate, false, true,
                "Network device discovery helpers stop working.");
            AddSvc("FDResPub", "Function Discovery Resource Publication", RiskLevel.Moderate, false, true,
                "This PC stops publishing itself to other devices on the network.");
            AddSvc("NcdAutoSetup", "Network Connected Devices Auto-Setup", RiskLevel.Moderate, false, true,
                "Windows stops automatically setting up new network devices.");
            AddSvc("PeerDistSvc", "BranchCache", RiskLevel.Safe, false, true,
                "Stops BranchCache content caching; normal networking is unaffected.");
            AddSvc("TrkWks", "Distributed Link Tracking Client", RiskLevel.Moderate, false, true,
                "Stops tracking shortcuts and links across drives and network folders; local files are unaffected.");

            // Family and legacy helpers
            AddSvc("WpcMonSvc", "Parental Controls", RiskLevel.Moderate, false, true,
                "Microsoft Family Safety monitoring stops working.");
            AddSvc("AssignedAccessManagerSvc", "Assigned Access Manager Service", RiskLevel.Moderate, false, true,
                "Kiosk mode (Assigned Access) stops working.");
            AddSvc("workfolderssvc", "Work Folders", RiskLevel.Moderate, false, true,
                "Work Folders sync stops working.");
            AddSvc("Fax", "Fax", RiskLevel.Moderate, false, true,
                "Sending and receiving faxes stops working.");
            AddSvc("TapiSrv", "Telephony", RiskLevel.Moderate, false, true,
                "Apps that use telephony, such as some dialers and conferencing tools, stop working.");
            AddSvc("DmEnrollmentSvc", "Device Management Enrollment Service", RiskLevel.Moderate, false, true,
                "Stops work or school device enrollment helpers; personal PCs rarely need it.");
            AddSvc("tzautoupdate", "Auto Time Zone Updater", RiskLevel.Moderate, false, true,
                "Windows stops updating the time zone automatically when you travel.");
            AddSvc("PrintNotify", "Printer Extensions and Notifications", RiskLevel.Moderate, false, true,
                "Printer-specific extension apps and notifications stop working.");

            // Opt-in cloud and device setup helpers
            AddSvc("CDPSvc", "Connected Devices Platform Service", RiskLevel.Moderate, false, false,
                "Phone Link, nearby sharing and cross-device features stop working. Not included in either preset.");
            AddSvc("DsmSvc", "Device Setup Manager", RiskLevel.Moderate, false, false,
                "Automatic setup of new devices and apps stops working. Not included in either preset.");

            // Bluetooth (opt-in, breaks Bluetooth)
            AddSvc("bthserv", "Bluetooth Support Service", RiskLevel.Advanced, false, false,
                "Bluetooth stops working completely. Not included in either preset.");
            AddSvc("BTAGService", "Bluetooth Audio Gateway Service", RiskLevel.Advanced, false, false,
                "Bluetooth audio devices such as headsets stop working. Not included in either preset.");
            AddSvc("BthAvctpSvc", "Bluetooth Audio Gateway AVCTP", RiskLevel.Advanced, false, false,
                "Bluetooth audio control stops working. Not included in either preset.");

            // Windows Hello and biometrics (opt-in)
            AddSvc("WbioSrvc", "Windows Biometric Service", RiskLevel.Advanced, false, false,
                "Fingerprint and face sign-in stop working; use a password or PIN. Not included in either preset.");
            AddSvc("NgcSvc", "Windows Hello NGC Credential Container", RiskLevel.Advanced, false, false,
                "Windows Hello sign-in stops working; use a password. Not included in either preset.");
            AddSvc("NgcCtnrSvc", "Windows Hello NGC Key Credential Manager", RiskLevel.Advanced, false, false,
                "Windows Hello credential storage stops working. Not included in either preset.");

            // Hyper-V, VMs and containers (opt-in)
            AddSvc("HvHost", "HV Host Service", RiskLevel.Advanced, false, false,
                "Hyper-V, WSL2, Windows Sandbox and Virtualization-Based Security stop working. Not included in either preset.");
            AddSvc("vmickvpexchange", "Hyper-V Data Exchange Service", RiskLevel.Advanced, false, false,
                "Virtual machines lose heartbeat and data exchange with the host. Not included in either preset.");
            AddSvc("vmicguestinterface", "Hyper-V Guest Service Interface", RiskLevel.Advanced, false, false,
                "Virtual machines lose guest file copy services. Not included in either preset.");
            AddSvc("vmicshutdown", "Hyper-V Guest Shutdown Service", RiskLevel.Advanced, false, false,
                "The host can no longer shut down virtual machines cleanly. Not included in either preset.");
            AddSvc("vmictimesync", "Hyper-V Time Synchronization Service", RiskLevel.Advanced, false, false,
                "Virtual machines stop syncing their clock with the host. Not included in either preset.");
            AddSvc("vmicvmsession", "Hyper-V PowerShell Direct Service", RiskLevel.Advanced, false, false,
                "PowerShell Direct to virtual machines stops working. Not included in either preset.");
            AddSvc("vmicvss", "Hyper-V Volume Shadow Copy Requestor", RiskLevel.Advanced, false, false,
                "Virtual machine backups using VSS stop working. Not included in either preset.");
            AddSvc("vmcompute", "Hyper-V Host Compute Service", RiskLevel.Advanced, false, false,
                "Containers, WSL2 and the Host Compute Service stop working. Not included in either preset.");
            AddSvc("vmms", "Hyper-V Virtual Machine Management", RiskLevel.Advanced, false, false,
                "Hyper-V virtual machines can no longer start or be managed. Not included in either preset.");

            // Opt-in input, sensors and smart cards
            AddSvc("SCardSvr", "Smart Card", RiskLevel.Moderate, false, false,
                "Smart card readers and smart card sign-in stop working. Not included in either preset.");
            AddSvc("ScDeviceEnum", "Smart Card Device Enumeration Service", RiskLevel.Moderate, false, false,
                "Smart card readers are not enumerated for Store apps. Not included in either preset.");
            AddSvc("SensrSvc", "Sensor Monitoring Service", RiskLevel.Moderate, false, false,
                "Tablet rotation, ambient light and some sensor features stop working. Not included in either preset.");
            AddSvc("SensorService", "Sensor Service", RiskLevel.Moderate, false, false,
                "Apps on tablets and laptops stop getting sensor data. Not included in either preset.");
            AddSvc("SensorDataService", "Sensor Data Service", RiskLevel.Moderate, false, false,
                "Stops the shared sensor data broker used by some apps. Not included in either preset.");
            AddSvc("WpnService", "Windows Push Notifications System Service", RiskLevel.Advanced, false, false,
                "All Windows push notifications, including app and toast notifications, stop working. Not included in either preset.");
            AddSvc("TabletInputService", "Touch Keyboard and Handwriting Panel Service", RiskLevel.Advanced, false, false,
                "The touch keyboard, handwriting panel and emoji panel stop working. Not included in either preset.");

            // Windows 11 only
            AddSvc("WidgetService", "Widgets Service (Windows 11)", RiskLevel.Moderate, false, true,
                "Stops the Windows 11 Widgets service; the widgets board stops loading.", true);
        }

        // ---------- extra general debloat and Windows 11 options ----------
        private static void BuildMoreDebloat()
        {
            // Windows 11 apps (shown only on Windows 11)
            AddAppx("apps.win11.clipchamp", "Clipchamp", "Clipchamp.Clipchamp", RiskLevel.Moderate, false, true, true);
            AddAppx("apps.win11.crossdevice", "Cross Device (Phone Link companion)", "MicrosoftWindows.CrossDevice", RiskLevel.Moderate, false, true, true);
            AddAppx("apps.win11.widgetsruntime", "Widgets Platform Runtime (Windows 11)", "Microsoft.WidgetsPlatformRuntime", RiskLevel.Safe, false, true, true);

            // Ads & AI: general additions
            Add(new TweakDef
            {
                Id = "ads.newsfeeds", CategoryKey = "ads",
                Title = "News and interests taskbar feed",
                Description = "Turns off the News and interests taskbar feed and hides its button. The taskbar weather and news feed stop loading.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\Windows Feeds", "EnableFeeds", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Feeds", "ShellFeedsTaskbarViewMode", 2)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.taskbarbuttons", CategoryKey = "ads",
                Title = "Taskbar People and Meet Now buttons",
                Description = "Hides the People button and the Meet Now button from the taskbar. The People and Chat apps still open from the Start menu.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(CU, CU_ADV, "PeopleBand", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "HideSCAMeetNow", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.suggesttoasts", CategoryKey = "ads",
                Title = "Windows suggestion notifications",
                Description = "Stops Windows showing suggestion and tip toast notifications about features, apps and services.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Notifications\Settings\Windows.SystemToast.Suggestions", "Enabled", 0)
                }
            });

            // Ads & AI: Windows 11 only
            Add(new TweakDef
            {
                Id = "ads.win11.start", CategoryKey = "ads",
                Title = "Windows 11 Start: recent apps & suggestions",
                Description = "Stops the Windows 11 Start menu tracking recent apps, showing new app suggestions and account prompts. Windows 11 only.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true, Windows11Only = true,
                Registry =
                {
                    D(CU, CU_ADV, "Start_TrackProgs", 0),
                    D(CU, CU_ADV, "Start_NotifyNewApps", 0),
                    D(CU, CU_ADV, "Start_IrisRecommendations", 0),
                    D(CU, CU_ADV, "Start_AccountNotifications", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.win11.chat", CategoryKey = "ads",
                Title = "Windows 11 taskbar Chat button",
                Description = "Hides the Chat (Microsoft Teams) button from the Windows 11 taskbar. Windows 11 only.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true, Windows11Only = true,
                Registry =
                {
                    D(CU, CU_ADV, "TaskbarMn", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.win11.search", CategoryKey = "ads",
                Title = "Windows 11 search highlights & cloud search",
                Description = "Turns off search highlights, work or school cloud search, Microsoft account cloud search and search history on the Windows 11 search panel. Windows 11 only.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true, Windows11Only = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDynamicSearchBoxEnabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", "IsAADCloudSearchEnabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", "IsMSACloudSearchEnabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\SearchSettings", "IsDeviceSearchHistoryEnabled", 0)
                }
            });

            // Telemetry additions
            Add(new TweakDef
            {
                Id = "telemetry.recent", CategoryKey = "telemetry",
                Title = "Recent documents & jump list history",
                Description = "Stops Windows keeping a list of recent documents in File Explorer and clears the list when you sign out.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "NoRecentDocsHistory", 1),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\Explorer", "ClearRecentDocsOnExit", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.office", CategoryKey = "telemetry",
                Title = "Microsoft Office telemetry",
                Description = "Turns off Microsoft Office diagnostic and usage telemetry for all users and the current user. Office stays fully usable; only Office versions 2016 and newer read these policies.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, @"SOFTWARE\Policies\Microsoft\Office\16.0\Common\ClientTelemetry", "DisableTelemetry", 1),
                    D(CU, @"SOFTWARE\Policies\Microsoft\Office\16.0\Common\ClientTelemetry", "DisableTelemetry", 1)
                }
            });

            // Resources additions
            Add(new TweakDef
            {
                Id = "perf.gamemode", CategoryKey = "performance",
                Title = "Game Mode & Game Bar startup tips",
                Description = "Turns off Windows Game Mode and stops the Game Bar startup panel and tips from appearing. Game DVR recording is handled by its own tweak.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\GameBar", "AutoGameModeEnabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\GameBar", "ShowStartupPanel", 0),
                    D(CU, @"SOFTWARE\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "perf.a11y", CategoryKey = "performance",
                Title = "Accessibility shortcut prompts (Sticky Keys, Filter Keys, Toggle Keys)",
                Description = "Stops the Sticky Keys, Filter Keys and Toggle Keys shortcut prompts from appearing when you hold Shift or press keys for 5 seconds. The accessibility features still work from Settings.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    S(CU, @"Control Panel\Accessibility\StickyKeys", "Flags", "506"),
                    S(CU, @"Control Panel\Accessibility\ToggleKeys", "Flags", "58"),
                    S(CU, @"Control Panel\Accessibility\FilterKeys", "Flags", "122")
                }
            });
        }
    }
}
