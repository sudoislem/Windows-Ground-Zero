using System;
using System.Collections.Generic;
using System.Linq;

namespace GroundZero
{
    /// <summary>
    /// The complete Ground Zero catalog: every category, tweak, registry value,
    /// service, scheduled task and package removal the app knows about.
    /// </summary>
    public static partial class Catalog
    {
        public const string LM = "HKLM";
        public const string CU = "HKCU";

        // Frequently used registry paths
        private const string CU_ADV = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        private const string CU_CDM = @"SOFTWARE\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        private const string CU_DESK = @"Control Panel\Desktop";
        private const string CU_WINMETRICS = @"Control Panel\Desktop\WindowMetrics";
        private const string LM_POL = @"SOFTWARE\Policies\Microsoft\Windows";
        private const string LM_EDGE_POL = @"SOFTWARE\Policies\Microsoft\Edge";
        private const string CU_EDGE_POL = @"SOFTWARE\Policies\Microsoft\Edge";
        private const string LM_EDGEUPDATE_POL = @"SOFTWARE\Policies\Microsoft\EdgeUpdate";
        private const string LM_CLOUD = @"SOFTWARE\Policies\Microsoft\Windows\CloudContent";

        public static readonly List<CategoryDef> Categories = new List<CategoryDef>();
        public static readonly List<TweakDef> Tweaks = new List<TweakDef>();

        static Catalog()
        {
            BuildCategories();
            BuildTweaks();
            Validate();
        }

        private static void BuildCategories()
        {
            Categories.Add(new CategoryDef("apps", "Apps",
                "Preinstalled apps, Store packages, OneDrive and Edge."));
            Categories.Add(new CategoryDef("telemetry", "Telemetry",
                "Diagnostics, tracking, error reports and background data flows."));
            Categories.Add(new CategoryDef("ads", "Ads & AI",
                "Suggested content, Copilot, widgets, Spotlight and Start recommendations."));
            Categories.Add(new CategoryDef("services", "Services",
                "Background services and scheduled tasks that quietly consume resources."));
            Categories.Add(new CategoryDef("visuals", "Visuals",
                "Transparency, motion, shadows and shell delays."));
            Categories.Add(new CategoryDef("performance", "Resources",
                "Power, memory, hibernation and unnecessary disk writes."));
            Categories.Add(new CategoryDef("defender", "Defender",
                "Completely turn off Microsoft Defender Antivirus, its services and its notifications. Opt-in only."));
            Categories.Add(new CategoryDef("windowsupdate", "Windows Update",
                "Completely stop Windows Update, its services, scheduled tasks and delivery sharing. Opt-in only."));
        }

        // ---------- small DSL helpers ----------
        private static RegMutation D(string hive, string key, string name, int data)
        {
            return new RegMutation { Hive = hive, Key = key, Name = name, Kind = "DWord", Data = data };
        }

        private static RegMutation S(string hive, string key, string name, string data)
        {
            return new RegMutation { Hive = hive, Key = key, Name = name, Kind = "String", Data = data };
        }

        private static void Add(TweakDef t) { Tweaks.Add(t); }

        public static int EssentialCount { get { return Tweaks.Count(t => t.InEssential); } }
        public static int GroundZeroCount { get { return Tweaks.Count(t => t.InGroundZero); } }
        public static int OptInCount { get { return Tweaks.Count(t => !t.InEssential && !t.InGroundZero); } }
        public static int TotalCount { get { return Tweaks.Count; } }

        public static CategoryDef GetCategory(string key)
        {
            return Categories.First(c => c.Key == key);
        }

        public static string RiskLabel(RiskLevel r)
        {
            if (r == RiskLevel.Safe) return "Safe";
            if (r == RiskLevel.Moderate) return "Moderate";
            return "Advanced";
        }

        // ---------- the catalog ----------
        private static void BuildTweaks()
        {
            BuildAppsSplit();
            BuildTelemetry();
            BuildAds();
            BuildServicesSplit();
            BuildVisuals();
            BuildPerformance();
            BuildDefender();
            BuildWindowsUpdate();
            BuildMoreDebloat();
        }

        private static void BuildTelemetry()
        {
            Add(new TweakDef
            {
                Id = "telemetry.policy", CategoryKey = "telemetry",
                Title = "Diagnostic data to minimum (Off)",
                Description = "Forces the lowest diagnostic data level through Group Policy, limits optional diagnostic logs and dump collection, and hides feedback prompts.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0),
                    D(LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "LimitDiagnosticLogCollection", 1),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "LimitDumpCollection", 1),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DoNotShowFeedbackNotifications", 1),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowDeviceNameInDiagnosticData", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.ceip", CategoryKey = "telemetry",
                Title = "Customer Experience Improvement & feedback prompts",
                Description = "Turns off the CEIP program, feedback frequency prompts and the \"Get even more out of Windows\" post-update screen.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, @"SOFTWARE\Microsoft\SQMClient\Windows", "CEIPEnable", 0),
                    D(LM, @"SOFTWARE\Policies\Microsoft\SQMClient\Windows", "CEIPEnable", 0),
                    D(CU, @"SOFTWARE\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0),
                    D(CU, @"SOFTWARE\Microsoft\Siuf\Rules", "PeriodInNed", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.activity", CategoryKey = "telemetry",
                Title = "Activity history & timeline upload",
                Description = "Stops Windows collecting your app and document activity and uploading it to your Microsoft account.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\System", "EnableActivityFeed", 0),
                    D(LM, LM_POL + @"\System", "PublishUserActivities", 0),
                    D(LM, LM_POL + @"\System", "UploadUserActivities", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.adid", CategoryKey = "telemetry",
                Title = "Advertising ID & tailored experiences",
                Description = "Disables the per-user advertising ID and personalised tips based on diagnostic data.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                    D(LM, LM_POL + @"\AdvertisingInfo", "DisabledByGroupPolicy", 1),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.input", CategoryKey = "telemetry",
                Title = "Inking, typing & speech personalization",
                Description = "Stops Windows learning your typing, handwriting and speech patterns or sending samples to Microsoft.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
                    D(CU, @"SOFTWARE\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
                    D(CU, @"SOFTWARE\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0),
                    D(CU, @"SOFTWARE\Microsoft\Input\TIPC", "Enabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0),
                    D(CU, @"SOFTWARE\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0),
                    D(LM, @"SOFTWARE\Policies\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
                    D(LM, @"SOFTWARE\Policies\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.location", CategoryKey = "telemetry",
                Title = "Location tracking & sensor access",
                Description = "Denies location access for Windows and apps. Find My Device and location-aware apps stop working.",
                Risk = RiskLevel.Moderate, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\LocationAndSensors", "DisableLocation", 1),
                    S(LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny"),
                    S(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\location", "Value", "Deny")
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.delivery", CategoryKey = "telemetry",
                Title = "Delivery Optimization peer-to-peer uploads",
                Description = "Stops your PC sharing update chunks with other PCs over the internet. Windows Update keeps working normally.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\DeliveryOptimization", "DODownloadMode", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings", "DownloadMode", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.tasks", CategoryKey = "telemetry",
                Title = "Telemetry, compatibility & CEIP scheduled tasks",
                Description = "Disables 28 background tasks: compatibility appraiser, CEIP uploads, feedback, error queue reporting, feature-config flights, settings sync uploads and more.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Tasks =
                {
                    @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
                    @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
                    @"\Microsoft\Windows\Application Experience\StartupAppTask",
                    @"\Microsoft\Windows\Application Experience\PcaPatchDbTask",
                    @"\Microsoft\Windows\Application Experience\MareBackup",
                    @"\Microsoft\Windows\Application Experience\AitAgent",
                    @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
                    @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
                    @"\Microsoft\Windows\Customer Experience Improvement Program\KernelCeipTask",
                    @"\Microsoft\Windows\Customer Experience Improvement Program\Uploader",
                    @"\Microsoft\Windows\Feedback\Siuf\DmClient",
                    @"\Microsoft\Windows\Feedback\Siuf\DmClientOnScenarioDownload",
                    @"\Microsoft\Windows\Windows Error Reporting\QueueReporting",
                    @"\Microsoft\Windows\Autochk\Proxy",
                    @"\Microsoft\Windows\CloudExperienceHost\CreateObjectTask",
                    @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector",
                    @"\Microsoft\Windows\PI\SqmUploadTask",
                    @"\Microsoft\Windows\SettingSync\BackgroundUploadTask",
                    @"\Microsoft\Windows\SettingSync\NetworkStateManager",
                    @"\Microsoft\Windows\Flighting\OneSettings\RefreshCache",
                    @"\Microsoft\Windows\Flighting\FeatureConfig\ReconcileFeatures",
                    @"\Microsoft\Windows\Flighting\FeatureConfig\ReconcileLanguageResources",
                    @"\Microsoft\Windows\Flighting\FeatureConfig\UsageDataFlushing",
                    @"\Microsoft\Windows\Flighting\FeatureConfig\UsageDataReporting",
                    @"\Microsoft\Windows\Windows Media Sharing\UpdateLibrary",
                    @"\Microsoft\Windows\Speech\SpeechModelDownloadTask",
                    @"\Microsoft\Windows\MapUpdate\MapUpdateTask",
                    @"\Microsoft\Windows\Location\Notifications"
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.appcompat", CategoryKey = "telemetry",
                Title = "App compatibility, inventory & OneSettings collection",
                Description = "Turns off the Application Impact Telemetry agent, application inventory and usage reporting, and the OneSettings configuration downloads Windows uses to refresh feature flags and telemetry settings.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "AITEnable", 0),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableUAR", 1),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\AppCompat", "DisableInventory", 1),
                    D(LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowUpdateComplianceProcessing", 0),
                    D(LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowCommercialDataPipeline", 0),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "DisableOneSettingsDownloads", 1),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowCommercialDataPipeline", 0),
                    D(LM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowUpdateComplianceProcessing", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowUpdateComplianceProcessing", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.sync", CategoryKey = "telemetry",
                Title = "Settings sync, activity hand-off & cloud clipboard",
                Description = "Turns off Microsoft account settings sync, cross-device activity hand-off and cloud clipboard sync, so Windows stops sending your settings and clipboard between devices.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\SettingSync", "DisableSettingSync", 2),
                    D(LM, LM_POL + @"\SettingSync", "DisableSettingSyncUserOverride", 1),
                    D(LM, LM_POL + @"\SettingSync", "DisableApplicationSettingSync", 2),
                    D(LM, LM_POL + @"\SettingSync", "DisableCredentialsSettingSync", 2),
                    D(LM, LM_POL + @"\SettingSync", "DisablePersonalizationSettingSync", 2),
                    D(LM, LM_POL + @"\SettingSync", "DisableStartLayoutSettingSync", 2),
                    D(LM, LM_POL + @"\SettingSync", "DisableWebBrowserSettingSync", 2),
                    D(LM, LM_POL + @"\SettingSync", "DisableWindowsSettingSync", 2),
                    D(LM, LM_POL + @"\System", "AllowCrossDeviceClipboard", 0),
                    D(LM, LM_POL + @"\System", "AllowClipboardHistory", 0),
                    D(CU, @"SOFTWARE\Microsoft\Clipboard", "EnableClipboardHistory", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.tasks2", CategoryKey = "telemetry",
                Title = "Extra SQM, device health & cloud content tasks",
                Description = "Disables additional background tasks for Bluetooth CEIP, device inventory, cloud content evaluation, OneSettings refresh, Windows Update compliance collection and error reporting queues.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Tasks =
                {
                    @"\Microsoft\Windows\Customer Experience Improvement Program\BthSQM",
                    @"\Microsoft\Windows\Application Experience\SdbinstMergeDbTask",
                    @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser Exp",
                    @"\Microsoft\Windows\Device Information\Device",
                    @"\Microsoft\Windows\Device Information\Device User",
                    @"\Microsoft\Windows\CloudExperienceHost\CreateObjectTask",
                    @"\Microsoft\Windows\CloudContent\CloudContentTask",
                    @"\Microsoft\Windows\Flighting\OneSettings\RefreshCache",
                    @"\Microsoft\Windows\UpdateOrchestrator\Compliance",
                    @"\Microsoft\Windows\Windows Error Reporting\QueueReporting",
                    @"\Microsoft\Windows\Diagnosis\Scheduled",
                    @"\Microsoft\Windows\Workplace Join\Automatic-Device-Join"
                }
            });

            // Add Edge telemetry policies to both HKCU and HKLM.
            List<RegMutation> edgePrivacy = new List<RegMutation>();
            string[] edgePolicies = { "MetricsReportingEnabled", "SendSiteInfoToImproveServices", "PersonalizationReportingEnabled",
                "ShowRecommendationsEnabled", "StartupBoostEnabled", "BackgroundModeEnabled", "PromotionalTabsEnabled",
                "EdgeCollectionsEnabled", "WebWidgetAllowed", "UserFeedbackAllowed", "ShowMicrosoftRewards" };
            foreach (string p in edgePolicies)
            {
                edgePrivacy.Add(D(LM, LM_EDGE_POL, p, 0));
                edgePrivacy.Add(D(CU, CU_EDGE_POL, p, 0));
            }
            edgePrivacy.Add(D(LM, LM_EDGE_POL, "HideFirstRunExperience", 1));
            edgePrivacy.Add(D(CU, CU_EDGE_POL, "HideFirstRunExperience", 1));

            TweakDef edgeTelemetry = new TweakDef
            {
                Id = "telemetry.edge", CategoryKey = "telemetry",
                Title = "Edge telemetry, startup boost & background mode",
                Description = "If Edge is still installed, turns off its telemetry, first-run tour, recommendations, rewards, startup boost and background running. SmartScreen stays on.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true
            };
            edgeTelemetry.Registry.AddRange(edgePrivacy);
            Add(edgeTelemetry);

            Add(new TweakDef
            {
                Id = "telemetry.wer", CategoryKey = "telemetry",
                Title = "Windows Error Reporting",
                Description = "Stops crash reports being uploaded and disables the Windows Error Reporting service. Local Event Viewer diagnostics still work.",
                Risk = RiskLevel.Moderate, InEssential = true, InGroundZero = true,
                Services = { "WerSvc" },
                Registry =
                {
                    D(LM, @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1),
                    D(LM, LM_POL + @"\Windows Error Reporting", "Disabled", 1),
                    D(CU, @"SOFTWARE\Microsoft\Windows\Windows Error Reporting", "Disabled", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "telemetry.remoteassist", CategoryKey = "telemetry",
                Title = "Remote Assistance & Remote Desktop host",
                Description = "Blocks inbound Remote Assistance and Remote Desktop connections. Using your own PC locally is unaffected.",
                Risk = RiskLevel.Moderate, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", 1),
                    D(LM, @"SYSTEM\CurrentControlSet\Control\Terminal Server", "fAllowToGetHelp", 0),
                    D(LM, @"SYSTEM\CurrentControlSet\Control\Remote Assistance", "fAllowToGetHelp", 0)
                }
            });
        }

        private static void BuildAds()
        {
            Add(new TweakDef
            {
                Id = "ads.copilot", CategoryKey = "ads",
                Title = "Windows Copilot, Recall & AI policies",
                Description = "Turns off Copilot in Windows and Edge, hides the Copilot key/button, disables Recall snapshots and turns off Copilot consent. The Copilot and AI app packages have their own checkboxes below.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                    D(LM, LM_POL + @"\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                    D(CU, CU_ADV, "ShowCopilotButton", 0),
                    D(CU, CU_ADV, "DisableCopilotKey", 1),
                    D(CU, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                    D(LM, LM_POL + @"\WindowsAI", "DisableAIDataAnalysis", 1),
                    D(LM, LM_POL + @"\WindowsAI", "AllowRecallEnablement", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Search", "CortanaConsent", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.copilot.app", CategoryKey = "ads",
                Title = "Copilot app",
                Description = "Removes the Copilot app (Microsoft.Copilot) for all users and from new accounts. You can install it again from the Microsoft Store later.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Appx = { "Microsoft.Copilot" }
            });

            Add(new TweakDef
            {
                Id = "ads.copilot.provider", CategoryKey = "ads",
                Title = "Copilot AI provider",
                Description = "Removes the Copilot AI provider package (Microsoft.Windows.Ai.Copilot.Provider) for all users and from new accounts. Windows features that use the Copilot provider stop working.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Appx = { "Microsoft.Windows.Ai.Copilot.Provider" }
            });

            Add(new TweakDef
            {
                Id = "ads.copilot.imagecreator", CategoryKey = "ads",
                Title = "Windows AI Image Creator",
                Description = "Removes the Windows AI Image Creator package (Microsoft.Windows.Ai.ImageCreator) for all users and from new accounts. Image creation in Paint and other apps stops working.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Appx = { "Microsoft.Windows.Ai.ImageCreator" }
            });

            Add(new TweakDef
            {
                Id = "ads.widgets", CategoryKey = "ads",
                Title = "Widgets, news feed & taskbar widgets button",
                Description = "Disables the Widgets news and interests policy, hides the taskbar button and removes the Windows Web Experience package that powers the feed.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Appx = { "MicrosoftWindows.Client.WebExperience" },
                Registry =
                {
                    D(LM, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0),
                    D(CU, CU_ADV, "TaskbarDa", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.consumer", CategoryKey = "ads",
                Title = "Suggested apps & Windows consumer features",
                Description = "Stops Windows silently installing promoted apps, turns off suggestion cards in Start and Settings, and disables consumer-experience cloud content.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_CLOUD, "DisableWindowsConsumerFeatures", 1),
                    D(LM, LM_CLOUD, "DisableSoftLanding", 1),
                    D(LM, LM_CLOUD, "DisableCloudOptimizedContent", 1),
                    D(LM, LM_CLOUD, "DisableConsumerAccountStateContent", 1),
                    D(LM, LM_CLOUD, "DisableThirdPartySuggestions", 1),
                    D(CU, CU_CDM, "SilentInstalledAppsEnabled", 0),
                    D(CU, CU_CDM, "PreInstalledAppsEnabled", 0),
                    D(CU, CU_CDM, "OemPreInstalledAppsEnabled", 0),
                    D(CU, CU_CDM, "SystemPaneSuggestionsEnabled", 0),
                    D(CU, CU_CDM, "SoftLandingEnabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-338388Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-338389Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-338393Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-353694Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-353696Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-353698Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-338386Enabled", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.lockscreen", CategoryKey = "ads",
                Title = "Lock screen Spotlight tips & welcome screen",
                Description = "Turns off Windows Spotlight suggestions, fun facts, lock-screen tips and the post-sign-in welcome experience. Uses your normal lock-screen picture.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_CLOUD, "DisableWindowsSpotlightFeatures", 1),
                    D(LM, LM_CLOUD, "DisableWindowsSpotlightOnActionCenter", 1),
                    D(LM, LM_CLOUD, "DisableWindowsSpotlightOnSettings", 1),
                    D(LM, LM_CLOUD, "DisableWindowsSpotlightWindowsWelcomeExperience", 1),
                    D(CU, CU_CDM, "RotatingLockScreenEnabled", 0),
                    D(CU, CU_CDM, "RotatingLockScreenOverlayEnabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-338387Enabled", 0),
                    D(CU, CU_CDM, "SubscribedContent-310093Enabled", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.search", CategoryKey = "ads",
                Title = "Start menu web search, Bing & search highlights",
                Description = "Makes Start and taskbar search local-only: no Bing results, no cloud search, no location-based search, no Cortana and no Search Highlights.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Search", "BingSearchEnabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Search", "CortanaConsent", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Search", "EnableDynamicContentInWSB", 0),
                    D(LM, LM_POL + @"\Windows Search", "DisableWebSearch", 1),
                    D(LM, LM_POL + @"\Windows Search", "ConnectedSearchUseWeb", 0),
                    D(LM, LM_POL + @"\Windows Search", "AllowCloudSearch", 0),
                    D(LM, LM_POL + @"\Windows Search", "AllowSearchToUseLocation", 0),
                    D(LM, LM_POL + @"\Windows Search", "AllowCortana", 0),
                    D(LM, LM_POL + @"\Windows Search", "EnableDynamicContentInWSB", 0),
                    D(LM, LM_POL + @"\Windows Search", "DisableSearchBoxSuggestions", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.start", CategoryKey = "ads",
                Title = "Start menu recommendations & account prompts",
                Description = "Hides the Recommended section in Start, stops Start tracking recent documents and turns off account and phone-link prompts.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\Explorer", "HideRecommendedSection", 1),
                    D(CU, CU_ADV, "Start_IrisRecommendations", 0),
                    D(CU, CU_ADV, "Start_AccountNotifications", 0),
                    D(CU, CU_ADV, "Start_TrackDocs", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.ai_extras", CategoryKey = "ads",
                Title = "Click to Do, Recall & AI feature extras",
                Description = "Disables Click to Do and other Windows 11 AI helpers for the current user and all users, blocks AI data analysis, and turns off Copilot suggestions in File Explorer and Settings.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_POL + @"\WindowsAI", "DisableClickToDo", 1),
                    D(LM, LM_POL + @"\WindowsAI", "DisableAIDataAnalysis", 1),
                    D(LM, LM_POL + @"\WindowsAI", "AllowRecallEnablement", 0),
                    D(LM, LM_POL + @"\WindowsAI", "AllowCopilotRuntime", 0),
                    D(CU, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableClickToDo", 1),
                    D(CU, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1),
                    D(CU, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0),
                    D(CU, @"SOFTWARE\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowCopilotButton", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.edge_extras", CategoryKey = "ads",
                Title = "Edge shopping, news feed & sidebar extras",
                Description = "Turns off Edge shopping price comparison and coupon hints, new-tab news content, default sponsored top sites, sidebar widgets and the Rewards flyout for both all users and the current user.",
                Risk = RiskLevel.Safe, InEssential = false, InGroundZero = true,
                Registry =
                {
                    D(LM, LM_EDGE_POL, "EdgeShoppingAssistantEnabled", 0),
                    D(CU, CU_EDGE_POL, "EdgeShoppingAssistantEnabled", 0),
                    D(LM, LM_EDGE_POL, "NewTabPageContentEnabled", 0),
                    D(CU, CU_EDGE_POL, "NewTabPageContentEnabled", 0),
                    D(LM, LM_EDGE_POL, "NewTabPageHideDefaultTopSites", 1),
                    D(CU, CU_EDGE_POL, "NewTabPageHideDefaultTopSites", 1),
                    D(LM, LM_EDGE_POL, "WebWidgetAllowed", 0),
                    D(CU, CU_EDGE_POL, "WebWidgetAllowed", 0),
                    D(LM, LM_EDGE_POL, "ShowMicrosoftRewards", 0),
                    D(CU, CU_EDGE_POL, "ShowMicrosoftRewards", 0),
                    D(LM, LM_EDGE_POL, "ConfigureDoNotTrack", 1),
                    D(CU, CU_EDGE_POL, "ConfigureDoNotTrack", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "ads.explorer", CategoryKey = "ads",
                Title = "File Explorer sync-provider ads",
                Description = "Stops File Explorer showing \"turn on OneDrive\"-style sync provider notifications and promotional banners in the navigation pane.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, CU_ADV, "ShowSyncProviderNotifications", 0)
                }
            });
        }

        private static void BuildVisuals()
        {
            Add(new TweakDef
            {
                Id = "fx.transparency", CategoryKey = "visuals",
                Title = "Transparency & acrylic blur",
                Description = "Turns off window transparency, acrylic and mica blur effects. Especially helpful on integrated graphics and 60 Hz displays.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry = { D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0) }
            });

            Add(new TweakDef
            {
                Id = "fx.animations", CategoryKey = "visuals",
                Title = "Window, taskbar, list & drag animations",
                Description = "Disables minimize/maximize animation, taskbar animations, list view fade/selection effects, list shadows and full-window drag redraw.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    S(CU, CU_WINMETRICS, "MinAnimate", "0"),
                    S(CU, CU_DESK, "DragFullWindows", "0"),
                    D(CU, CU_ADV, "TaskbarAnimations", 0),
                    D(CU, CU_ADV, "ListviewAlphaSelect", 0),
                    D(CU, CU_ADV, "ListviewShadow", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3)
                }
            });

            Add(new TweakDef
            {
                Id = "fx.menus", CategoryKey = "visuals",
                Title = "Menu delays & hover reveal",
                Description = "Removes the default 400 ms menu fade-in delay so right-click and top menus appear instantly.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry = { S(CU, CU_DESK, "MenuShowDelay", "0") }
            });

            Add(new TweakDef
            {
                Id = "fx.startupdelay", CategoryKey = "visuals",
                Title = "Explorer startup & desktop-switch delays",
                Description = "Removes the artificial delay Windows adds before launching startup apps and showing the desktop after sign-in.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0),
                    D(LM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "DelayedDesktopSwitchTimeout", 0)
                }
            });
        }

        private static void BuildPerformance()
        {
            Add(new TweakDef
            {
                Id = "perf.gamedvr", CategoryKey = "performance",
                Title = "Xbox Game DVR background recording",
                Description = "Stops Game Bar recording gameplay in the background. Frees GPU, CPU and disk time during games even if you keep the Xbox apps.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"System\GameConfigStore", "GameDVR_Enabled", 0),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0),
                    D(LM, LM_POL + @"\GameDVR", "AllowGameDVR", 0)
                }
            });

            Add(new TweakDef
            {
                Id = "perf.bgapps", CategoryKey = "performance",
                Title = "Background apps & UWP background activity",
                Description = "Prevents Store apps from running in the background and using RAM, CPU and network. Apps you open still work normally while in the foreground.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry =
                {
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
                    D(CU, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0),
                    D(LM, LM_POL + @"\AppPrivacy", "LetAppsRunInBackground", 2)
                }
            });

            Add(new TweakDef
            {
                Id = "perf.lastaccess", CategoryKey = "performance",
                Title = "NTFS last-access timestamp updates",
                Description = "Stops NTFS writing a timestamp every time a file is read, reducing small background disk writes.",
                Risk = RiskLevel.Safe, InEssential = true, InGroundZero = true,
                Registry = { D(LM, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate", 1) }
            });

            Add(new TweakDef
            {
                Id = "perf.power", CategoryKey = "performance",
                Title = "Ultimate Performance power plan",
                Description = "Switches to the Ultimate Performance power plan (falls back to High Performance if unavailable). Fastest response and highest sustained clocks; more power draw and heat, especially on laptops.",
                Risk = RiskLevel.Moderate, InEssential = false, InGroundZero = true,
                Special = SpecialAction.PowerPlan
            });

            Add(new TweakDef
            {
                Id = "perf.hibernate", CategoryKey = "performance",
                Title = "Disable hibernation & Fast Startup",
                Description = "Deletes hiberfil.sys and frees gigabytes of disk space. Hibernate and Fast Startup are turned off; normal Sleep still works.",
                Risk = RiskLevel.Moderate, InEssential = false, InGroundZero = true,
                Special = SpecialAction.Hibernate
            });

            Add(new TweakDef
            {
                Id = "perf.reserved", CategoryKey = "performance",
                Title = "Disable Reserved Storage",
                Description = "Stops Windows reserving several gigabytes of disk space for updates. Frees space immediately where supported; Windows may re-enable it after a major update.",
                Risk = RiskLevel.Moderate, InEssential = false, InGroundZero = true,
                Special = SpecialAction.ReservedStorage
            });

            Add(new TweakDef
            {
                Id = "perf.crashdumps", CategoryKey = "performance",
                Title = "Kernel crash dump collection (opt-in)",
                Description = "Stops Windows writing kernel memory dumps after a blue screen, saving disk writes. Makes diagnosing crashes much harder. Not included in either preset.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Registry = { D(LM, @"SYSTEM\CurrentControlSet\Control\CrashControl", "CrashDumpEnabled", 0) }
            });
        }

        // Opt-in only: nothing in this category is part of Essential or Ground Zero.
        private static void BuildDefender()
        {
            const string DefPol = @"SOFTWARE\Policies\Microsoft\Windows Defender";
            const string DefRtp = DefPol + @"\Real-Time Protection";
            const string DefSpynet = DefPol + @"\SpyNet";
            const string DefUx = DefPol + @"\UX Configuration";
            const string DefCenter = @"SOFTWARE\Policies\Microsoft\Windows Defender Security Center";

            Add(new TweakDef
            {
                Id = "def.policy", CategoryKey = "defender",
                Title = "Disable Microsoft Defender Antivirus by policy",
                Description = "Turns off Defender antivirus through Group Policy: real-time protection, behavior monitoring, script and archive scanning, network inspection, cloud protection and sample submission. Windows may ignore these keys while Tamper Protection is on — turn Tamper Protection off in Windows Security first.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Registry =
                {
                    D(LM, DefPol, "DisableAntiSpyware", 1),
                    D(LM, DefPol, "DisableAntiVirus", 1),
                    D(LM, DefPol, "AllowFastServiceStartup", 0),
                    D(LM, DefPol, "ServiceKeepAlive", 0),
                    D(LM, DefRtp, "DisableRealtimeMonitoring", 1),
                    D(LM, DefRtp, "DisableBehaviorMonitoring", 1),
                    D(LM, DefRtp, "DisableIOAVProtection", 1),
                    D(LM, DefRtp, "DisableScriptScanning", 1),
                    D(LM, DefRtp, "DisableArchiveScanning", 1),
                    D(LM, DefRtp, "DisableIntrusionPreventionSystem", 1),
                    D(LM, DefRtp, "DisableRemovableDriveScanning", 1),
                    D(LM, DefRtp, "DisableScanningNetworkFiles", 1),
                    D(LM, DefRtp, "DisableCatchupFullScan", 1),
                    D(LM, DefRtp, "DisableCatchupQuickScan", 1),
                    D(LM, DefSpynet, "SpynetReporting", 0),
                    D(LM, DefSpynet, "SubmitSamplesConsent", 2)
                }
            });

            Add(new TweakDef
            {
                Id = "def.services", CategoryKey = "defender",
                Title = "Disable Defender services",
                Description = "Stops and disables WinDefend, WdNisSvc, Sense, SecurityHealthService, Web Threat Defense and the Security Center user service. The service start type is also written directly to the registry. Several are protected by Windows and may refuse to change while Tamper Protection is on — turn Tamper Protection off in Windows Security first.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Services = { "WinDefend", "WdNisSvc", "Sense", "SecurityHealthService", "webthreatdefsvc", "webthreatdefusersvc" },
                Registry =
                {
                    D(LM, @"SYSTEM\CurrentControlSet\Services\WinDefend", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\WdNisSvc", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\Sense", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\SecurityHealthService", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\webthreatdefsvc", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\webthreatdefusersvc", "Start", 4)
                }
            });

            Add(new TweakDef
            {
                Id = "def.persist", CategoryKey = "defender",
                Title = "Keep Defender off permanently (event guard)",
                Description = "Creates a hidden SYSTEM guard task with no timer. It runs at startup and when Windows starts, changes or installs a protected Defender service, or logs a Defender configuration change, then re-applies the Defender-off policies and service start values. Remove it with “Turn Windows Defender back on” on the Restore page.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Special = SpecialAction.DefenderGuard
            });

            Add(new TweakDef
            {
                Id = "def.tasks", CategoryKey = "defender",
                Title = "Disable Defender scheduled tasks",
                Description = "Disables the background scan, cache maintenance, cleanup and verification tasks that Windows Defender runs on a schedule.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Tasks =
                {
                    @"\Microsoft\Windows\Windows Defender\Windows Defender Scheduled Scan",
                    @"\Microsoft\Windows\Windows Defender\Windows Defender Cache Maintenance",
                    @"\Microsoft\Windows\Windows Defender\Windows Defender Cleanup",
                    @"\Microsoft\Windows\Windows Defender\Windows Defender Verification"
                }
            });

            Add(new TweakDef
            {
                Id = "def.notifications", CategoryKey = "defender",
                Title = "Silence Defender & Security Center notifications",
                Description = "Stops Windows Security and Defender from showing notifications, enhanced alerts and suppressed-notification warnings about your PC's security state, so the tray stays quiet once Defender is off.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Registry =
                {
                    D(LM, DefCenter + @"\Notifications", "DisableNotifications", 1),
                    D(LM, DefCenter + @"\Notifications", "DisableEnhancedNotifications", 1),
                    D(LM, DefUx, "Notification_Suppress", 1)
                }
            });

            // The permanent event guard is the first option in the Defender list.
            MoveFirst("defender", "def.persist");
        }

        // Opt-in only: nothing in this category is part of Essential or Ground Zero.
        private static void BuildWindowsUpdate()
        {
            const string WU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
            const string WUAU = WU + @"\AU";
            const string DO = @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization";
            const string DOConfig = @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Config";
            const string DOSettings = @"SOFTWARE\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings";

            Add(new TweakDef
            {
                Id = "wu.policy", CategoryKey = "windowsupdate",
                Title = "Block updates with policy",
                Description = "Tells Windows Update not to download or install updates automatically, hides update access in Settings, blocks driver updates and disables automatic reboot prompts. Security patches stop arriving until this is rolled back.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Registry =
                {
                    D(LM, WUAU, "NoAutoUpdate", 1),
                    D(LM, WUAU, "AUOptions", 1),
                    D(LM, WUAU, "NoAutoRebootWithLoggedOnUsers", 1),
                    D(LM, WUAU, "AutoInstallMinorUpdates", 0),
                    D(LM, WU, "DisableWindowsUpdateAccess", 1),
                    D(LM, WU, "SetDisableUXWUAccess", 1),
                    D(LM, WU, "ExcludeWUDriversInQualityUpdate", 1),
                    D(LM, WU, "DoNotConnectToWindowsUpdateInternetLocations", 1),
                    D(LM, WU, "DeferFeatureUpdates", 1)
                }
            });

            Add(new TweakDef
            {
                Id = "wu.services", CategoryKey = "windowsupdate",
                Title = "Stop Windows Update services",
                Description = "Stops and disables Windows Update, Update Orchestrator, Delivery Optimization, BITS and the Windows Update Medic service. The service start type is also written directly to the registry so Windows repairs do not re-enable them.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Services = { "wuauserv", "UsoSvc", "DoSvc", "BITS", "WaaSMedicSvc" },
                Registry =
                {
                    D(LM, @"SYSTEM\CurrentControlSet\Services\wuauserv", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\UsoSvc", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\DoSvc", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\BITS", "Start", 4),
                    D(LM, @"SYSTEM\CurrentControlSet\Services\WaaSMedicSvc", "Start", 4)
                }
            });

            Add(new TweakDef
            {
                Id = "wu.persist", CategoryKey = "windowsupdate",
                Title = "Keep Windows Update off permanently (event guard)",
                Description = "Creates a hidden SYSTEM guard task with no timer. It runs at startup and when Windows starts, changes or installs a protected update service or changes its start type, then re-applies the update-block policies, disabled update services and disabled update tasks. Remove it with “Turn Windows Update back on” on the Restore page.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Special = SpecialAction.UpdateGuard
            });

            Add(new TweakDef
            {
                Id = "wu.tasks", CategoryKey = "windowsupdate",
                Title = "Disable update scheduled tasks",
                Description = "Disables the Update Orchestrator, Windows Update, WaaSMedic and InstallService tasks that scan for, download and install updates in the background. A few are protected by Windows and may report a note in the log.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Tasks =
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
                }
            });

            Add(new TweakDef
            {
                Id = "wu.delivery", CategoryKey = "windowsupdate",
                Title = "Turn off Delivery Optimization peering",
                Description = "Stops Windows sharing update content with other PCs and blocks peer-to-peer update delivery, so update downloads stay off your network.",
                Risk = RiskLevel.Advanced, InEssential = false, InGroundZero = false,
                Registry =
                {
                    D(LM, DO, "DODownloadMode", 0),
                    D(LM, DOConfig, "DODownloadMode", 0),
                    D(LM, DOSettings, "DownloadMode", 0)
                }
            });

            // The permanent event guard is the first option in the Windows Update list.
            MoveFirst("windowsupdate", "wu.persist");
        }

        private static void Validate()
        {
            HashSet<string> ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> cats = new HashSet<string>(Categories.Select(c => c.Key));
            foreach (TweakDef t in Tweaks)
            {
                if (!ids.Add(t.Id)) throw new InvalidOperationException("Duplicate tweak id: " + t.Id);
                if (!cats.Contains(t.CategoryKey)) throw new InvalidOperationException("Unknown category for tweak: " + t.Id);
                foreach (RegMutation m in t.Registry)
                {
                    if (m.Hive != LM && m.Hive != CU) throw new InvalidOperationException("Unsupported hive in " + t.Id);
                }
            }
        }
    }
}
