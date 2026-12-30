using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Microsoft.Win32;

namespace GroundZero
{
    public class MainViewModel : ObservableObject
    {
        public const string AppVersion = "1.4.0";

        private readonly Dispatcher _dispatcher;
        private readonly Engine _actionEngine;
        private Engine _sessionEngine;
        private CancellationTokenSource _cts;
        private bool _bulkSelection;

        private List<TweakDef> _allTweaks = new List<TweakDef>();
        private bool _bulkApps;

        // ---------- shell ----------
        private NavItem _selectedNav;
        private UserControl _currentPage;
        private object _dialogConfirm;
        private object _dialogCancel;
        private bool _isDialogOpen;
        private bool _dialogCancelVisible;
        private bool _dialogDanger;
        private bool _isBusy;

        // ---------- debloat page ----------
        private CategoryGroup _selectedCategory;
        private string _presetMode = "essential";
        private bool _createRestorePoint = true;

        // ---------- appearance ----------
        private bool _isDarkTheme;

        // ---------- security restore (Defender / Windows Update) ----------
        private string _defenderStatusText;
        private string _updateStatusText;
        private bool _defenderNeedsRestore;
        private bool _updateNeedsRestore;
        private bool _securityBusy;

        // ---------- apps page ----------
        private bool _appsReady;
        private bool _wingetBusy;
        private bool _appsInstalling;
        private string _wingetStatusText = "Checking for winget...";
        private string _wingetVersion = "";
        private string _appsFooterText = "";
        private string _appsInstallLabel = "Install selected apps";
        private string _appsInstallProgress = "";

        // ---------- activate page ----------
        private bool _scriptsAllowed;
        private bool _policyBusy;
        private string _powerShellPolicyText = "Checking PowerShell script policy...";

        // ---------- startup page ----------
        private string _startupCountLabel = "";

        // ---------- run state ----------
        private bool _isRunning;
        private bool _isCompleted;
        private bool _stopRequested;
        private int _appliedCount;
        private int _issuesCount;
        private int _warningCount;
        private int _failCount;
        private int _sessionCompleted;
        private int _sessionTotal;
        private double _progressValue;
        private Visibility _stopVisibility = Visibility.Collapsed;

        public MainViewModel()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            Logs = new ObservableCollection<LogEntry>();
            Backups = new ObservableCollection<BackupItem>();
            _actionEngine = new Engine(delegate(string l, string m) { });
            _isDarkTheme = ThemeManager.IsDark;

            BuildSystemInfo();
            BuildNav();

            // Only show tweaks that apply to this Windows build (Windows 11 options stay hidden on Windows 10).
            _allTweaks = Catalog.SupportedTweaks(WindowsSupport.GetBuildNumber());

            Categories = new ObservableCollection<CategoryGroup>();
            foreach (CategoryDef def in Catalog.Categories)
            {
                Categories.Add(new CategoryGroup(def, _allTweaks.Where(t => t.CategoryKey == def.Key), OnSelectionChanged));
            }
            _selectedCategory = Categories[0];

            // Grouped app list: category tabs first (Browsers first), each app with its own logo and checkbox.
            AppCategories = new ObservableCollection<AppCategoryGroup>();
            AppItems = new ObservableCollection<AppItem>();
            foreach (AppCategoryDef catDef in AppsCatalog.Categories)
            {
                AppCategoryGroup group = new AppCategoryGroup(catDef, AppsCatalog.Apps.Where(a => a.Category == catDef.Key), OnAppSelectionChanged);
                AppCategories.Add(group);
                foreach (AppItem item in group.Apps) AppItems.Add(item);
            }
            SelectedAppCategory = AppCategories.Count > 0 ? AppCategories[0] : null;
            StartupItems = new ObservableCollection<StartupItem>();

            // Commands
            SelectPresetCommand = new RelayCommand(p => ApplyPreset(Convert.ToString(p)));
            SelectCategoryCommand = new RelayCommand(p => { CategoryGroup c = p as CategoryGroup; if (c != null) c.SetAll(true); });
            ClearCategoryCommand = new RelayCommand(p => { CategoryGroup c = p as CategoryGroup; if (c != null) c.SetAll(false); });
            SelectAllCommand = new RelayCommand(p => BulkSetAll(true));
            ClearAllCommand = new RelayCommand(p => BulkSetAll(false));
            PrimaryActionCommand = new RelayCommand(p => OnPrimaryAction());
            DialogConfirmCommand = new RelayCommand(p => ConfirmDialog());
            DialogCancelCommand = new RelayCommand(p => CancelDialog());
            StopCommand = new RelayCommand(p => RequestStop());
            ExportLogCommand = new RelayCommand(p => ExportLog());
            CreateRestorePointNowCommand = new RelayCommand(p => CreateRestorePointNow());
            EnableSystemProtectionCommand = new RelayCommand(p => EnableSystemProtectionNow());
            RollbackCommand = new RelayCommand(p => OnRollbackRequested(p));
            OpenBackupFolderCommand = new RelayCommand(p => OpenBackupFolder());
            ReenableDefenderCommand = new RelayCommand(p => OnReenableDefender());
            ReenableUpdateCommand = new RelayCommand(p => OnReenableUpdate());
            SetupWingetCommand = new RelayCommand(p => OnSetupWinget());
            RefreshAppsCommand = new RelayCommand(p => RefreshAppsState());
            InstallAppsCommand = new RelayCommand(p => OnInstallApps());
            SelectAllAppsCommand = new RelayCommand(p => BulkSetApps(true));
            ClearAppsCommand = new RelayCommand(p => BulkSetApps(false));
            SelectAppCategoryCommand = new RelayCommand(p => { AppCategoryGroup c = p as AppCategoryGroup; if (c != null) c.SetAll(true); });
            ClearAppCategoryCommand = new RelayCommand(p => { AppCategoryGroup c = p as AppCategoryGroup; if (c != null) c.SetAll(false); });
            RefreshStartupCommand = new RelayCommand(p => RefreshStartup());
            AllowScriptsCommand = new RelayCommand(p => OnAllowScripts());
            ActivateMethod1Command = new RelayCommand(p => OnActivate(AppsCatalog.ActivateMethod1));
            ActivateMethod2Command = new RelayCommand(p => OnActivate(AppsCatalog.ActivateMethod2));
            OpenPowerShellCommand = new RelayCommand(p => OnOpenPowerShell(p));

            // Default state
            StatusText = "Idle";
            StatusDetail = "No active session. Pick a preset and run Ground Zero.";
            StatusTone = "idle";
            CurrentStep = "Nothing has been run yet.";
            ProgressText = "0 / 0";
            ProgressPercentLabel = "0%";
            LastRestorePointText = "No checkpoint created yet.";
            EmptyLogVisibility = Visibility.Visible;
            EmptyBackupsVisibility = Visibility.Visible;
            BackupsListVisibility = Visibility.Collapsed;
            LogCountLabel = "No entries";

            ReloadBackups();
            RefreshSecurityState();
            RefreshStartup();
            ApplyPreset("essential");
            SelectedNav = NavItems[0];
        }

        // =================== shell / system info ===================
        public ObservableCollection<NavItem> NavItems { get; private set; }
        public string WindowsName { get; private set; }
        public string WindowsBuild { get; private set; }
        public string DataRootLabel { get { return _actionEngine.DataRoot; } }

        public NavItem SelectedNav
        {
            get { return _selectedNav; }
            set
            {
                if (value == null || _selectedNav == value) return;
                _selectedNav = value;
                Raise("SelectedNav");
                Navigate(value.Key);
            }
        }

        public UserControl CurrentPage
        {
            get { return _currentPage; }
            private set { if (Set(ref _currentPage, value, "CurrentPage")) Raise("CurrentPageVisibility"); }
        }

        private void BuildNav()
        {
            NavItems = new ObservableCollection<NavItem>();
            NavItems.Add(new NavItem { Key = "configure", Label = "Debloat" });
            NavItems.Add(new NavItem { Key = "apps", Label = "Apps" });
            NavItems.Add(new NavItem { Key = "activate", Label = "Activate" });
            NavItems.Add(new NavItem { Key = "startup", Label = "Startup" });
            NavItems.Add(new NavItem { Key = "restore", Label = "Restore" });
            NavItems.Add(new NavItem { Key = "activity", Label = "Activity" });
            NavItems.Add(new NavItem { Key = "about", Label = "About" });
        }

        private void Navigate(string key)
        {
            if (key == "restore") { ReloadBackups(); RefreshSecurityState(); }
            if (key == "configure") CurrentPage = PageFactory.LoadPage("ConfigurePage");
            else if (key == "apps") { CurrentPage = PageFactory.LoadPage("AppsPage"); RefreshAppsState(); }
            else if (key == "activate") { CurrentPage = PageFactory.LoadPage("ActivatePage"); RefreshPowerShellPolicy(); }
            else if (key == "startup") { CurrentPage = PageFactory.LoadPage("StartupPage"); RefreshStartup(); }
            else if (key == "restore") CurrentPage = PageFactory.LoadPage("RestorePage");
            else if (key == "activity") CurrentPage = PageFactory.LoadPage("ActivityPage");
            else CurrentPage = PageFactory.LoadPage("AboutPage");
        }

        private void BuildSystemInfo()
        {
            string product = "Windows";
            string display = "";
            string build = "";
            string ubr = "";
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion", false))
                {
                    if (k != null)
                    {
                        product = Convert.ToString(k.GetValue("ProductName", "Windows"));
                        display = Convert.ToString(k.GetValue("DisplayVersion", k.GetValue("ReleaseId", "")));
                        build = Convert.ToString(k.GetValue("CurrentBuildNumber", k.GetValue("CurrentBuild", "")));
                        object u = k.GetValue("UBR", null);
                        if (u != null) ubr = Convert.ToString(u);
                    }
                }
            }
            catch { }
            int buildNum = 0;
            int.TryParse(build, out buildNum);
            if (buildNum >= 22000 && product.StartsWith("Windows 10", StringComparison.OrdinalIgnoreCase))
                product = "Windows 11" + product.Substring(10);
            WindowsName = product;
            WindowsBuild = (display.Length > 0 ? "Version " + display + "  ·  " : "") + "Build " + build + (ubr.Length > 0 ? "." + ubr : "");
        }

        // =================== appearance ===================
        public bool IsDarkTheme
        {
            get { return _isDarkTheme; }
            set
            {
                if (_isDarkTheme == value) return;
                _isDarkTheme = value;
                ThemeManager.Apply(value);
                ThemeManager.Save();
                Raise("IsDarkTheme");
            }
        }

        // =================== debloat page data ===================
        public ObservableCollection<CategoryGroup> Categories { get; private set; }
        public int TotalCount { get { return _allTweaks.Count; } }
        public int EssentialCount { get { return _allTweaks.Count(t => t.InEssential); } }
        public int GroundZeroCount { get { return _allTweaks.Count(t => t.InGroundZero); } }
        public int OptInCount { get { return _allTweaks.Count(t => !t.InEssential && !t.InGroundZero); } }
        public string CatalogBreakdown
        {
            get
            {
                List<string> parts = new List<string>();
                foreach (CategoryDef c in Catalog.Categories)
                    parts.Add(c.Title + " " + _allTweaks.Count(t => t.CategoryKey == c.Key));
                return string.Join("  ·  ", parts.ToArray());
            }
        }

        public CategoryGroup SelectedCategory
        {
            get { return _selectedCategory; }
            set { if (value != null) Set(ref _selectedCategory, value, "SelectedCategory"); }
        }

        public string PresetMode { get { return _presetMode; } }

        // Two-way flags let the preset radio buttons drive and reflect the current selection.
        public bool IsEssentialPreset
        {
            get { return _presetMode == "essential"; }
            set { if (value && _presetMode != "essential") ApplyPreset("essential"); }
        }
        public bool IsGroundZeroPreset
        {
            get { return _presetMode == "groundzero"; }
            set { if (value && _presetMode != "groundzero") ApplyPreset("groundzero"); }
        }
        public bool IsCustomPreset
        {
            get { return _presetMode == "custom"; }
            set { if (value && _presetMode != "custom") ApplyPreset("custom"); }
        }

        public string PlanTitle
        {
            get
            {
                if (_presetMode == "essential") return "Essential cleanup";
                if (_presetMode == "groundzero") return "Ground Zero";
                return "Custom plan";
            }
        }

        public int SelectedCount { get; private set; }
        public int IrreversibleCount { get; private set; }
        public string SelectionLabel { get; private set; }
        public string RunButtonLabel { get; private set; }
        public bool PrimaryEnabled { get { return !IsRunning && SelectedCount > 0; } }

        public bool CreateRestorePoint
        {
            get { return _createRestorePoint; }
            set { Set(ref _createRestorePoint, value, "CreateRestorePoint"); }
        }

        public void ApplyPreset(string preset)
        {
            if (preset != "groundzero" && preset != "custom") preset = "essential";
            _bulkSelection = true;
            foreach (TweakItem item in EnumerableTweaks())
            {
                bool select = false;
                if (preset == "groundzero") select = item.Def.InGroundZero;
                else if (preset == "essential") select = item.Def.InEssential;
                item.SetSilent(select);
            }
            _bulkSelection = false;
            _presetMode = preset;
            RecomputeDerived(true);
        }

        private void BulkSetAll(bool selected)
        {
            _bulkSelection = true;
            foreach (CategoryGroup c in Categories) c.SetAll(selected);
            // CategoryGroup.SetAll notifies, but we are inside a bulk update, so recompute once at the end.
            _bulkSelection = false;
            RecomputeDerived(false);
        }

        private void OnSelectionChanged()
        {
            if (_bulkSelection) return;
            RecomputeDerived(false);
        }

        private void RecomputeDerived(bool keepMode)
        {
            if (!keepMode)
            {
                bool matchEssential = true, matchGroundZero = true;
                foreach (TweakItem item in EnumerableTweaks())
                {
                    if (item.IsSelected != item.Def.InEssential) matchEssential = false;
                    if (item.IsSelected != item.Def.InGroundZero) matchGroundZero = false;
                }
                if (matchEssential) _presetMode = "essential";
                else if (matchGroundZero) _presetMode = "groundzero";
                else _presetMode = "custom";
            }

            int selected = 0, irreversible = 0;
            foreach (TweakItem item in EnumerableTweaks())
            {
                if (!item.IsSelected) continue;
                selected++;
                if (item.Def.IsIrreversible) irreversible++;
            }
            SelectedCount = selected;
            IrreversibleCount = irreversible;
            RunButtonLabel = selected == 0 ? "Select tweaks to run" : "Run " + selected + (selected == 1 ? " tweak" : " tweaks");
            SelectionLabel = selected + " of " + TotalCount + " selected";

            Raise("PresetMode"); Raise("PlanTitle");
            Raise("IsEssentialPreset"); Raise("IsGroundZeroPreset"); Raise("IsCustomPreset");
            Raise("SelectedCount"); Raise("IrreversibleCount"); Raise("RunButtonLabel");
            Raise("SelectionLabel"); Raise("PrimaryEnabled");
        }

        private IEnumerable<TweakItem> EnumerableTweaks()
        {
            foreach (CategoryGroup c in Categories)
                foreach (TweakItem item in c.Tweaks)
                    yield return item;
        }

        // =================== activity page data ===================
        public ObservableCollection<LogEntry> Logs { get; private set; }
        public ObservableCollection<BackupItem> Backups { get; private set; }

        public string StatusText { get; private set; }
        public string StatusDetail { get; private set; }
        public string StatusTone { get; private set; }
        public string CurrentStep { get; private set; }
        public double ProgressValue { get; private set; }
        public string ProgressText { get; private set; }
        public string ProgressPercentLabel { get; private set; }
        public int AppliedCount { get { return _appliedCount; } }
        public int IssuesCount { get { return _issuesCount; } }
        public int WarningCount { get { return _warningCount; } }
        public int FailCount { get { return _failCount; } }
        public string LogCountLabel { get; private set; }
        public Visibility EmptyLogVisibility { get; private set; }
        public Visibility StopVisibility { get { return _stopVisibility; } }
        public Visibility CancelVisibility { get { return _isRunning ? Visibility.Visible : Visibility.Collapsed; } }
        public bool IsRunning { get { return _isRunning; } }
        public bool HasActiveWork { get { return _isRunning || _wingetBusy || _appsInstalling || _policyBusy; } }
        public bool IsCompleted { get { return _isCompleted; } }
        public bool StopEnabled { get { return _isRunning && !_stopRequested; } }

        // =================== restore page data ===================
        public Visibility EmptyBackupsVisibility { get; private set; }
        public Visibility BackupsListVisibility { get; private set; }
        public string BackupCountLabel { get; private set; }
        public string LastRestorePointText { get; private set; }

        // =================== dialog / busy ===================
        public Visibility DialogVisibility { get { return _isDialogOpen ? Visibility.Visible : Visibility.Collapsed; } }
        public string DialogTitle { get; private set; }
        public string DialogMessage { get; private set; }
        public string DialogConfirmText { get; private set; }
        public string DialogCancelText { get; private set; }
        public Visibility DialogCancelVisibility { get { return _dialogCancelVisible ? Visibility.Visible : Visibility.Collapsed; } }
        public Visibility DialogConfirmVisibility { get { return _dialogDanger ? Visibility.Collapsed : Visibility.Visible; } }
        public Visibility DialogDangerVisibility { get { return _dialogDanger ? Visibility.Visible : Visibility.Collapsed; } }
        public bool IsDialogOpen { get { return _isDialogOpen; } }
        public Visibility BusyVisibility { get { return _isBusy ? Visibility.Visible : Visibility.Collapsed; } }
        public string BusyMessage { get; private set; }

        // =================== commands ===================
        public RelayCommand SelectPresetCommand { get; private set; }
        public RelayCommand SelectCategoryCommand { get; private set; }
        public RelayCommand ClearCategoryCommand { get; private set; }
        public RelayCommand SelectAllCommand { get; private set; }
        public RelayCommand ClearAllCommand { get; private set; }
        public RelayCommand PrimaryActionCommand { get; private set; }
        public RelayCommand DialogConfirmCommand { get; private set; }
        public RelayCommand DialogCancelCommand { get; private set; }
        public RelayCommand StopCommand { get; private set; }
        public RelayCommand ExportLogCommand { get; private set; }
        public RelayCommand CreateRestorePointNowCommand { get; private set; }
        public RelayCommand EnableSystemProtectionCommand { get; private set; }
        public RelayCommand RollbackCommand { get; private set; }
        public RelayCommand OpenBackupFolderCommand { get; private set; }
        public RelayCommand ReenableDefenderCommand { get; private set; }
        public RelayCommand ReenableUpdateCommand { get; private set; }
        public RelayCommand SetupWingetCommand { get; private set; }
        public RelayCommand RefreshAppsCommand { get; private set; }
        public RelayCommand InstallAppsCommand { get; private set; }
        public RelayCommand SelectAllAppsCommand { get; private set; }
        public RelayCommand ClearAppsCommand { get; private set; }
        public RelayCommand SelectAppCategoryCommand { get; private set; }
        public RelayCommand ClearAppCategoryCommand { get; private set; }
        public RelayCommand RefreshStartupCommand { get; private set; }
        public RelayCommand AllowScriptsCommand { get; private set; }
        public RelayCommand ActivateMethod1Command { get; private set; }
        public RelayCommand ActivateMethod2Command { get; private set; }
        public RelayCommand OpenPowerShellCommand { get; private set; }

        // =================== Defender / Windows Update restore ===================
        public string DefenderStatusText { get { return _defenderStatusText; } }
        public string UpdateStatusText { get { return _updateStatusText; } }
        public bool DefenderNeedsRestore { get { return _defenderNeedsRestore && !_securityBusy; } }
        public bool UpdateNeedsRestore { get { return _updateNeedsRestore && !_securityBusy; } }

        private void RefreshSecurityState()
        {
            bool def = _actionEngine.IsDefenderTurnedOffByGroundZero();
            bool wu = _actionEngine.IsWindowsUpdateTurnedOffByGroundZero();
            _defenderNeedsRestore = def;
            _updateNeedsRestore = wu;
            _defenderStatusText = def
                ? "Turned off by Ground Zero. Policies, services, tasks and the event guard task are active."
                : "Not turned off by Ground Zero. Microsoft Defender is under its normal Windows control.";
            _updateStatusText = wu
                ? "Turned off by Ground Zero. Policies, services, tasks and the event guard task are active."
                : "Not turned off by Ground Zero. Windows Update is under its normal Windows control.";
            Raise("DefenderStatusText"); Raise("UpdateStatusText");
            Raise("DefenderNeedsRestore"); Raise("UpdateNeedsRestore");
        }

        private void OnReenableDefender()
        {
            if (_isRunning || _securityBusy) return;
            ShowDialog("Turn Windows Defender back on?",
                "Ground Zero will remove the Defender-off policies and notification silencer, delete the guard scheduled task, set Defender services back to their default start types, re-enable Defender scheduled tasks and try to start WinDefend.\n\nWindows may need a restart before Windows Security shows Defender as active again.",
                "Turn Defender back on", delegate { ReenableDefenderAsync(); }, false, true, null);
        }

        private void OnReenableUpdate()
        {
            if (_isRunning || _securityBusy) return;
            ShowDialog("Turn Windows Update back on?",
                "Ground Zero will remove the update-block and Delivery Optimization policies, delete the guard scheduled task, set update services back to their default start types, re-enable update scheduled tasks and try to start Windows Update.\n\nWindows may need a restart before updates work again.",
                "Turn Windows Update back on", delegate { ReenableUpdateAsync(); }, false, true, null);
        }

        private async void ReenableDefenderAsync()
        {
            _securityBusy = true;
            RefreshSecurityState();
            SetBusy(true, "Turning Windows Defender back on…");
            ReenableResult res;
            try { res = await Task.Run(() => _actionEngine.ReenableDefender()); }
            catch (Exception ex) { res = new ReenableResult(); res.Errors.Add(ex.Message); }
            SetBusy(false, "");
            _securityBusy = false;
            AppendLog(res.Success ? "OK" : "WARN", "Windows Defender re-enable: " + res.Message);
            if (!res.Success)
            {
                foreach (string e in res.Errors.Take(4)) AppendLog("WARN", e);
            }
            RefreshSecurityState();
            ShowDialog(res.Success ? "Windows Defender turned back on" : "Defender restore finished with notes",
                res.Message, "Done", null, !res.Success, false, null);
        }

        private async void ReenableUpdateAsync()
        {
            _securityBusy = true;
            RefreshSecurityState();
            SetBusy(true, "Turning Windows Update back on…");
            ReenableResult res;
            try { res = await Task.Run(() => _actionEngine.ReenableWindowsUpdate()); }
            catch (Exception ex) { res = new ReenableResult(); res.Errors.Add(ex.Message); }
            SetBusy(false, "");
            _securityBusy = false;
            AppendLog(res.Success ? "OK" : "WARN", "Windows Update re-enable: " + res.Message);
            if (!res.Success)
            {
                foreach (string e in res.Errors.Take(4)) AppendLog("WARN", e);
            }
            RefreshSecurityState();
            ShowDialog(res.Success ? "Windows Update turned back on" : "Update restore finished with notes",
                res.Message, "Done", null, !res.Success, false, null);
        }

        // =================== apps page ===================
        public ObservableCollection<AppCategoryGroup> AppCategories { get; private set; }
        private AppCategoryGroup _selectedAppCategory;
        public AppCategoryGroup SelectedAppCategory
        {
            get { return _selectedAppCategory; }
            set { if (value != null) Set(ref _selectedAppCategory, value, "SelectedAppCategory"); }
        }
        public ObservableCollection<AppItem> AppItems { get; private set; }
        public string WingetSetupCommandsText { get { return string.Join("\n", AppsCatalog.WingetSetupCommands); } }
        public string WingetStatusText { get { return _wingetStatusText; } }
        public string WingetVersion { get { return _wingetVersion; } }
        public string WingetButtonLabel
        {
            get
            {
                if (_wingetBusy) return "Working…";
                return _appsReady ? "Repair winget" : "Install winget";
            }
        }
        public bool WingetSetupEnabled { get { return !_wingetBusy && !_appsInstalling; } }
        public bool AppsReady { get { return _appsReady; } }
        public Visibility AppsListVisibility { get { return _appsReady ? Visibility.Visible : Visibility.Collapsed; } }
        public Visibility AppsMissingVisibility { get { return _appsReady ? Visibility.Collapsed : Visibility.Visible; } }
        public Visibility AppsProgressVisibility { get { return _appsInstalling || _wingetBusy ? Visibility.Visible : Visibility.Collapsed; } }
        public string AppsFooterText { get { return _appsFooterText; } }
        public string AppsInstallLabel { get { return _appsInstallLabel; } }
        public bool AppsInstallEnabled { get { return _appsReady && !_appsInstalling && !_wingetBusy && SelectedAppCount > 0; } }
        public int SelectedAppCount { get; private set; }

        private void OnAppSelectionChanged()
        {
            if (_bulkApps) return;
            RecomputeAppsDerived();
        }

        private void BulkSetApps(bool selected)
        {
            _bulkApps = true;
            foreach (AppCategoryGroup c in AppCategories) c.SetAll(selected);
            _bulkApps = false;
            RecomputeAppsDerived();
        }

        private void RecomputeAppsDerived()
        {
            int selected = 0;
            foreach (AppItem a in AppItems)
                if (a.IsSelected) selected++;
            SelectedAppCount = selected;

            if (!_appsReady)
                _appsFooterText = "Install winget first to unlock the app list.";
            else if (_appsInstalling && _appsInstallProgress.Length > 0)
                _appsFooterText = _appsInstallProgress;
            else
                _appsFooterText = selected + " of " + AppsCatalog.Apps.Count + " apps selected";

            if (_appsInstalling) _appsInstallLabel = "Installing…";
            else if (selected > 0) _appsInstallLabel = "Install " + selected + (selected == 1 ? " app" : " apps");
            else _appsInstallLabel = "Install selected apps";

            Raise("SelectedAppCount"); Raise("AppsFooterText"); Raise("AppsInstallLabel"); Raise("AppsInstallEnabled"); Raise("AppsProgressVisibility");
        }

        private void RaiseWingetProps()
        {
            Raise("WingetStatusText"); Raise("WingetVersion"); Raise("WingetButtonLabel"); Raise("WingetSetupEnabled");
            Raise("AppsReady"); Raise("AppsListVisibility"); Raise("AppsMissingVisibility"); Raise("AppsProgressVisibility");
        }

        private async void RefreshAppsState()
        {
            await RefreshAppsStateAsync();
        }

        private async Task RefreshAppsStateAsync()
        {
            if (_wingetBusy || _appsInstalling) return;
            _wingetBusy = true;
            _wingetStatusText = "Checking winget and installed apps…";
            RaiseWingetProps(); RecomputeAppsDerived();

            string version = "";
            HashSet<string> installed = null;
            try
            {
                version = await Task.Run(() => _actionEngine.GetWingetVersion());
                if (version.Length > 0) installed = await Task.Run(() => _actionEngine.GetInstalledAppIds());
            }
            catch { }

            _wingetBusy = false;
            _wingetVersion = version ?? "";
            _appsReady = _wingetVersion.Length > 0;
            _wingetStatusText = _appsReady
                ? "winget " + _wingetVersion + " is ready. Pick apps below and install them."
                : "winget is not installed yet. Click Install winget to run the setup commands above.";
            if (_appsReady && installed != null) ApplyInstalledState(installed);
            RaiseWingetProps(); RecomputeAppsDerived();
        }

        private void ApplyInstalledState(HashSet<string> installed)
        {
            foreach (AppItem a in AppItems)
            {
                if (installed.Contains(a.Def.Id) && string.IsNullOrEmpty(a.Status)) a.Status = "Installed";
            }
        }

        private void OnSetupWinget()
        {
            if (_wingetBusy || _appsInstalling) return;
            SetupWingetAsync();
        }

        private async void SetupWingetAsync()
        {
            _wingetBusy = true;
            _wingetStatusText = "Setting up winget… This can take a few minutes.";
            AppendLog("INFO", "winget setup started: NuGet provider, Microsoft.WinGet.Client module, Repair-WinGetPackageManager.");
            RaiseWingetProps(); RecomputeAppsDerived();

            AppsResult res;
            try { res = await Task.Run(() => _actionEngine.SetupWinget()); }
            catch (Exception ex) { res = new AppsResult(); res.Message = "winget setup failed: " + ex.Message; res.Errors.Add(ex.Message); }

            _wingetBusy = false;
            AppendLog(res.Success ? "OK" : "WARN", "winget setup: " + res.Message);
            foreach (string e in res.Errors.Take(4)) AppendLog("WARN", e);
            await RefreshAppsStateAsync();

            ShowDialog(res.Success ? "winget is ready" : "winget setup finished with notes",
                res.Message + (res.Success
                    ? "\n\nThe app list is unlocked. Pick the apps you want and click Install."
                    : "\n\nThe Activity log has the PowerShell messages. You can also run the three commands yourself in an administrator PowerShell window."),
                "Done", null, !res.Success, false, null);
        }

        private void OnInstallApps()
        {
            if (_appsInstalling || _wingetBusy || !_appsReady) return;
            List<AppItem> selected = new List<AppItem>();
            foreach (AppItem a in AppItems)
                if (a.IsSelected) selected.Add(a);
            if (selected.Count == 0) return;

            ShowDialog(selected.Count == 1 ? "Install 1 app?" : "Install " + selected.Count + " apps?",
                "Ground Zero will run winget for each selected app, one at a time. It accepts the winget source and package agreements for you. Some installers open their own window. Keep Ground Zero open until it finishes.",
                "Install apps", delegate { InstallAppsAsync(selected); }, false, true, null);
        }

        private async void InstallAppsAsync(List<AppItem> selected)
        {
            _appsInstalling = true;
            _appsInstallProgress = "Installing 0 of " + selected.Count + "…";
            AppendLog("INFO", "App installation started: " + selected.Count + " app(s).");
            RaiseAppsBusy();

            int done = 0, okCount = 0, failCount = 0;
            foreach (AppItem item in selected)
            {
                _appsInstallProgress = "Installing " + (done + 1) + " of " + selected.Count + " · " + item.Name;
                item.Status = "Installing…";
                RaiseAppsBusy();
                AppendLog("STEP", "winget " + item.Def.DisplayCommand);

                AppsResult res;
                try { res = await Task.Run(() => _actionEngine.InstallApp(item.Def, true)); }
                catch (Exception ex) { res = new AppsResult(); res.Message = "install failed: " + ex.Message; res.Errors.Add(ex.Message); }

                done++;
                if (res.Success)
                {
                    okCount++;
                    item.Status = res.Message == "Already installed" ? "Already installed" : "Installed";
                    _actionEngine.MarkAppInstalled(item.Def.Id);
                    AppendLog("OK", item.Name + ": " + res.Message);
                }
                else
                {
                    failCount++;
                    item.Status = "Failed";
                    AppendLog("FAIL", item.Name + ": " + res.Message);
                    foreach (string e in res.Errors.Take(3)) AppendLog("WARN", item.Name + ": " + e);
                }
                RaiseAppsBusy();
            }

            _appsInstalling = false;
            _appsInstallProgress = "";
            RaiseAppsBusy();

            StringBuilder sb = new StringBuilder();
            sb.Append(okCount).Append(" of ").Append(selected.Count).Append(selected.Count == 1 ? " app installed." : " apps installed.");
            if (failCount > 0) sb.Append("\n\n").Append(failCount).Append(failCount == 1 ? " app" : " apps").Append(" failed. The Activity log has the winget messages.");
            sb.Append("\n\nRestart or sign out if a new command-line tool (Python, Node.js, Go, Rust) is not found in other apps yet.");
            ShowDialog(failCount == 0 ? "Apps installed" : "App installation finished with issues", sb.ToString(), "Done", null, failCount > 0, false, null);
        }

        private void RaiseAppsBusy()
        {
            RecomputeAppsDerived();
            RaiseWingetProps();
        }

        // =================== activate page ===================
        public string ActivateMethod1Text { get { return AppsCatalog.ActivateMethod1; } }
        public string ActivateMethod2Text { get { return AppsCatalog.ActivateMethod2; } }
        public string AllowScriptsCommandText { get { return AppsCatalog.AllowScriptsCommand; } }
        public string PowerShellPolicyText { get { return _powerShellPolicyText; } }
        public bool ScriptsAllowed { get { return _scriptsAllowed; } }
        public string AllowScriptsLabel { get { return _scriptsAllowed ? "Scripts allowed" : "Allow scripts"; } }
        public bool AllowScriptsEnabled { get { return !_scriptsAllowed && !_policyBusy; } }

        private void RaisePolicyProps()
        {
            Raise("PowerShellPolicyText"); Raise("ScriptsAllowed"); Raise("AllowScriptsLabel"); Raise("AllowScriptsEnabled");
        }

        private async void RefreshPowerShellPolicy()
        {
            if (_policyBusy) return;
            _policyBusy = true;
            _powerShellPolicyText = "Checking PowerShell script policy…";
            RaisePolicyProps();

            PowerShellPolicyInfo info;
            try { info = await Task.Run(() => Engine.GetPowerShellPolicy()); }
            catch (Exception ex) { info = new PowerShellPolicyInfo { Allowed = false, Message = ex.Message }; }

            _policyBusy = false;
            _scriptsAllowed = info.Allowed;
            _powerShellPolicyText = info.Message;
            RaisePolicyProps();
        }

        private async void OnAllowScripts()
        {
            if (_policyBusy) return;
            _policyBusy = true;
            _powerShellPolicyText = "Allowing PowerShell scripts…";
            RaisePolicyProps();

            PowerShellPolicyInfo info;
            try { info = await Task.Run(() => Engine.AllowPowerShellScripts()); }
            catch (Exception ex) { info = new PowerShellPolicyInfo { Allowed = false, Message = ex.Message }; }

            _policyBusy = false;
            _scriptsAllowed = info.Allowed;
            _powerShellPolicyText = info.Message;
            RaisePolicyProps();
            AppendLog(info.Allowed ? "OK" : "WARN", "PowerShell script policy: " + info.Message);

            if (!info.Allowed)
            {
                ShowDialog("PowerShell scripts are still blocked",
                    info.Message + "\n\nOpen PowerShell as administrator and run this command yourself:\n" + AppsCatalog.AllowScriptsCommand,
                    "OK", null, true, false, null);
            }
        }

        private async void OnActivate(string command)
        {
            if (_policyBusy) return;
            _policyBusy = true;
            _powerShellPolicyText = "Checking PowerShell script policy…";
            RaisePolicyProps();

            PowerShellPolicyInfo info;
            try { info = await Task.Run(() => Engine.AllowPowerShellScripts()); }
            catch (Exception ex) { info = new PowerShellPolicyInfo { Allowed = false, Message = ex.Message }; }

            _policyBusy = false;
            _scriptsAllowed = info.Allowed;
            _powerShellPolicyText = info.Message;
            RaisePolicyProps();
            AppendLog(info.Allowed ? "OK" : "WARN", "PowerShell script policy: " + info.Message);

            string error;
            if (!Engine.OpenPowerShellWithCommand(command, out error))
            {
                ShowDialog("Could not open PowerShell",
                    "Ground Zero could not start Windows PowerShell.\n\n" + error + "\n\nOpen PowerShell as administrator and run:\n" + command,
                    "OK", null, true, false, null);
                return;
            }
            AppendLog("INFO", "Opened PowerShell with: " + command);
        }

        private void OnOpenPowerShell(object parameter)
        {
            string command = parameter as string;
            string error;
            if (!Engine.OpenPowerShellWithCommand(command, out error))
            {
                ShowDialog("Could not open PowerShell", "Ground Zero could not start Windows PowerShell.\n\n" + error, "OK", null, true, false, null);
                return;
            }
            AppendLog("INFO", "Opened a PowerShell window.");
        }

        // =================== startup page ===================
        public ObservableCollection<StartupItem> StartupItems { get; private set; }
        public string StartupCountLabel { get { return _startupCountLabel; } }
        public Visibility StartupListVisibility { get; private set; }
        public Visibility EmptyStartupVisibility { get; private set; }

        private void RefreshStartup()
        {
            List<StartupEntry> list;
            try { list = _actionEngine.GetStartupEntries(); }
            catch { list = new List<StartupEntry>(); }
            StartupItems.Clear();
            foreach (StartupEntry e in list) StartupItems.Add(new StartupItem(e, OnStartupToggle));
            StartupListVisibility = list.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            EmptyStartupVisibility = list.Count > 0 ? Visibility.Collapsed : Visibility.Visible;
            UpdateStartupCount();
            Raise("StartupListVisibility"); Raise("EmptyStartupVisibility");
        }

        private void UpdateStartupCount()
        {
            int total = StartupItems.Count, disabled = StartupItems.Count(i => !i.Entry.Enabled);
            _startupCountLabel = total == 0
                ? "No startup entries"
                : total + (total == 1 ? " startup entry" : " startup entries") + " · " + (total - disabled) + " enabled · " + disabled + " disabled";
            Raise("StartupCountLabel");
        }

        private bool OnStartupToggle(StartupItem item, bool enabled)
        {
            string error;
            if (!_actionEngine.SetStartupEnabled(item.Entry, enabled, out error))
            {
                AppendLog("WARN", "Startup app " + item.Name + ": " + error);
                ShowDialog("Could not change startup app",
                    "Ground Zero could not " + (enabled ? "enable" : "disable") + " " + item.Name + " at sign-in.\n\n" + error,
                    "OK", null, true, false, null);
                return false;
            }
            AppendLog("OK", "Startup app " + item.Name + ": " + (enabled ? "enabled" : "disabled") + " at sign-in.");
            _dispatcher.BeginInvoke(new Action(UpdateStartupCount));
            return true;
        }

        // =================== dialogs ===================
        private void ShowDialog(string title, string message, string confirmText, Action confirmAction)
        {
            ShowDialog(title, message, confirmText, confirmAction, false, true, null);
        }

        private void ShowDialog(string title, string message, string confirmText, Action confirmAction,
            bool danger, bool showCancel, Action cancelAction)
        {
            _dialogConfirm = confirmAction;
            _dialogCancel = cancelAction;
            DialogTitle = title;
            DialogMessage = message;
            DialogConfirmText = confirmText;
            DialogCancelText = "Cancel";
            _dialogCancelVisible = showCancel;
            _dialogDanger = danger;
            _isDialogOpen = true;

            Raise("DialogVisibility"); Raise("DialogTitle"); Raise("DialogMessage"); Raise("DialogConfirmText");
            Raise("DialogCancelText"); Raise("DialogCancelVisibility");
            Raise("DialogConfirmVisibility"); Raise("DialogDangerVisibility");
        }

        public void ShowRunningWarning()
        {
            ShowDialog("Work in progress",
                "Ground Zero is still working. Closing the window now could leave a tweak or an app install half-finished.\n\nWait for the current step to finish, then close the app.",
                "Keep working", null, false, false, null);
        }

        public void ConfirmDialog()
        {
            if (!_isDialogOpen) return;
            _isDialogOpen = false;
            Raise("DialogVisibility");
            Action a = _dialogConfirm as Action;
            _dialogConfirm = null; _dialogCancel = null;
            if (a != null) a();
        }

        public void CancelDialog()
        {
            if (!_isDialogOpen) return;
            if (!_dialogCancelVisible)
            {
                ConfirmDialog();
                return;
            }
            _isDialogOpen = false;
            Raise("DialogVisibility");
            Action a = _dialogCancel as Action;
            _dialogConfirm = null; _dialogCancel = null;
            if (a != null) a();
        }

        private void SetBusy(bool busy, string message)
        {
            _isBusy = busy;
            BusyMessage = message;
            Raise("BusyVisibility"); Raise("BusyMessage");
        }

        // =================== primary action / run flow ===================
        private void OnPrimaryAction()
        {
            if (IsRunning || SelectedCount == 0) return;

            string mode = _presetMode;
            string title, confirmText;
            if (mode == "groundzero") { title = "Go Absolute Ground Zero?"; confirmText = "Go Ground Zero"; }
            else if (mode == "essential") { title = "Run Essential cleanup?"; confirmText = "Run Essential cleanup"; }
            else { title = "Run your custom plan?"; confirmText = "Run custom plan"; }

            bool advanced = false, security = false;
            foreach (TweakItem item in EnumerableTweaks())
            {
                if (!item.IsSelected) continue;
                if (item.Def.Risk == RiskLevel.Advanced) advanced = true;
                if (item.Def.CategoryKey == "defender" || item.Def.CategoryKey == "windowsupdate") security = true;
            }

            StringBuilder sb = new StringBuilder();
            sb.Append(SelectedCount == 1 ? "1 tweak is selected" : SelectedCount + " tweaks are selected");
            if (IrreversibleCount == 1) sb.Append(", including 1 that permanently removes apps or services");
            else if (IrreversibleCount > 1) sb.Append(", including ").Append(IrreversibleCount).Append(" that permanently remove apps or services");
            sb.Append(".");
            if (security)
                sb.Append("\n\nDefender or Windows Update tweaks are included. Your PC can be left without antivirus protection or security updates until you roll them back.");
            if (mode == "groundzero" || advanced)
                sb.Append("\n\nHigh-impact changes: removed apps, Store, Edge and OneDrive cannot be restored from inside Ground Zero. A Windows System Restore point is your safety net.");
            sb.Append("\n\n");
            if (_createRestorePoint) sb.Append("A System Restore checkpoint will be created before the first change.");
            else sb.Append("No restore point is enabled. Only continue if you already have your own backup or checkpoint.");
            sb.Append("\n\nClose other apps and keep Ground Zero open until the session finishes.");

            bool danger = mode == "groundzero" || advanced || security;
            ShowDialog(title, sb.ToString(), confirmText, delegate { RunPlanAsync(); }, danger, true, null);
        }

        private async void RunPlanAsync()
        {
            if (IsRunning) return;
            List<TweakDef> plan = _allTweaks.Where(t => IsTweakSelected(t.Id)).ToList();
            if (plan.Count == 0) return;
            string mode = _presetMode;
            string title = PlanTitle;
            string dateStamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            string description = title == "Ground Zero" ? "Ground Zero — " + dateStamp : "Ground Zero — " + title + " — " + dateStamp;

            _sessionEngine = new Engine(delegate(string level, string msg)
            {
                _dispatcher.BeginInvoke(new Action(delegate { AppendLog(level, msg); }));
            });
            _cts = new CancellationTokenSource();

            Logs.Clear();
            _appliedCount = 0; _issuesCount = 0; _warningCount = 0; _failCount = 0;
            _sessionCompleted = 0; _sessionTotal = plan.Count;
            UpdateProgress();
            Raise("AppliedCount"); Raise("IssuesCount"); Raise("WarningCount"); Raise("FailCount");
            LogCountLabel = "No entries"; EmptyLogVisibility = Visibility.Collapsed;
            _stopRequested = false;
            _isRunning = true; _isCompleted = false; _stopVisibility = Visibility.Visible;
            CurrentStep = "Preparing session...";
            SetStatus("Running", "Ground Zero is applying your plan. Keep this window open.", "run");
            RaiseRunProperties();
            var navActivity = NavItems.FirstOrDefault(n => n.Key == "activity");
            if (navActivity != null) SelectedNav = navActivity;

            _sessionEngine.BeginLog(mode);
            _sessionEngine.Log("INFO", "Plan: " + title + " (" + plan.Count + " tweaks). Restore point requested: " + _createRestorePoint + ".");

            bool rpOk = false;
            if (_createRestorePoint)
            {
                CurrentStep = "Creating a System Restore checkpoint...";
                Raise("CurrentStep");
                _sessionEngine.Log("INFO", "Requesting System Restore checkpoint: " + description);
                RestorePointResult rr;
                try { rr = await Task.Run(() => _sessionEngine.CreateRestorePoint(description)); }
                catch (Exception ex) { rr = new RestorePointResult { Success = false, Message = ex.Message }; }

                if (!rr.Success)
                {
                    _sessionEngine.Log("WARN", "Restore point failed: " + rr.Message);
                    CurrentStep = "Waiting for your decision...";
                    Raise("CurrentStep");
                    ShowDialog("Restore point failed",
                        "Windows could not create a restore point:\n\n" + rr.Message +
                        "\n\nWithout a checkpoint, removed apps and services cannot be undone from inside Ground Zero. You can enable System Protection from the Restore page, or continue without a safety net.",
                        "Continue without restore point",
                        delegate { ContinueRunBody(plan, mode, title, false, description); },
                        true, true,
                        delegate { AbortRun("Session cancelled: no restore point was created."); });
                    return;
                }
                rpOk = true;
                _sessionEngine.Log("OK", rr.Message);
                LastRestorePointText = "Last checkpoint · " + DateTime.Now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
                Raise("LastRestorePointText");
            }

            await RunBodyAsync(plan, mode, title, rpOk, description);
        }

        private bool IsTweakSelected(string id)
        {
            foreach (TweakItem item in EnumerableTweaks())
                if (item.Def.Id == id) return item.IsSelected;
            return false;
        }

        private async void ContinueRunBody(List<TweakDef> plan, string mode, string title, bool rpOk, string description)
        {
            await RunBodyAsync(plan, mode, title, rpOk, description);
        }

        private void AbortRun(string reason)
        {
            if (_sessionEngine != null)
            {
                _sessionEngine.Log("WARN", reason);
                _sessionEngine.Log("INFO", "Session ended before any system change was made.");
                _sessionEngine.EndLog();
                _sessionEngine = null;
            }
            if (_cts != null) { _cts.Dispose(); _cts = null; }
            _isRunning = false; _isCompleted = true; _stopVisibility = Visibility.Collapsed; _stopRequested = false;
            SetStatus("Stopped", "The session was cancelled before any system change.", "warn");
            CurrentStep = "Session stopped before making changes.";
            Raise("CurrentStep"); RaiseRunProperties();
        }

        private async Task RunBodyAsync(List<TweakDef> plan, string mode, string title, bool rpOk, string description)
        {
            if (_sessionEngine == null) return;
            try
            {
                _sessionEngine.BeginSession(mode, title, rpOk, rpOk ? description : null);
                _sessionEngine.Log("INFO", plan.Count + " tweaks queued. Applying changes now — this can take a few minutes.");

                CancellationToken token = _cts.Token;
                Action<int, TweakDef> starting = delegate(int index, TweakDef tweak)
                {
                    _dispatcher.BeginInvoke(new Action(delegate
                    {
                        CurrentStep = "Applying · " + tweak.Title;
                        Raise("CurrentStep");
                    }));
                };
                Action<int, TweakDef, StepOutcome> finished = delegate(int index, TweakDef tweak, StepOutcome outcome)
                {
                    _dispatcher.BeginInvoke(new Action(delegate
                    {
                        if (outcome.Failed) _failCount++;
                        else _appliedCount++;
                        _warningCount += outcome.Warnings;
                        _issuesCount = _warningCount + _failCount;
                        _sessionCompleted = index + 1;
                        UpdateProgress();
                        Raise("AppliedCount"); Raise("IssuesCount"); Raise("WarningCount"); Raise("FailCount");
                    }));
                };

                RunSummary summary = await Task.Run(() => _sessionEngine.ApplyPlan(plan, token, starting, finished));

                _appliedCount = summary.Applied; _failCount = summary.Failed; _warningCount = summary.Warnings;
                _issuesCount = summary.Warnings + summary.Failed;
                _sessionCompleted = summary.Completed; _sessionTotal = summary.Total;
                UpdateProgress();
                Raise("AppliedCount"); Raise("IssuesCount"); Raise("WarningCount"); Raise("FailCount");

                _isRunning = false; _isCompleted = true; _stopVisibility = Visibility.Collapsed; _stopRequested = false;
                if (summary.Stopped)
                {
                    SetStatus("Stopped", "Session stopped early. Applied changes were kept and backed up.", "warn");
                    CurrentStep = "Stopped after " + summary.Completed + " of " + summary.Total + " tweaks.";
                }
                else if (summary.Failed > 0)
                {
                    SetStatus("Needs review", "Session finished with failed tweaks. Check the log.", "fail");
                    CurrentStep = "Session finished with " + summary.Failed + " failed tweak" + (summary.Failed == 1 ? "." : "s.");
                }
                else if (summary.Warnings > 0)
                {
                    SetStatus("Completed", "Finished cleanly with " + summary.Warnings + " note" + (summary.Warnings == 1 ? "." : "s.") + " See the log.", "ok");
                    CurrentStep = "Session complete — " + summary.Applied + " tweaks applied with " + summary.Warnings + " warning" + (summary.Warnings == 1 ? "." : "s.");
                }
                else
                {
                    SetStatus("Completed", "All selected tweaks were applied without issues.", "ok");
                    CurrentStep = "Session complete — all " + summary.Applied + " tweaks applied cleanly.";
                }
                Raise("CurrentStep"); RaiseRunProperties();

                _sessionEngine.Log("INFO", "Summary: " + summary.Applied + " applied, " + summary.Warnings + " warnings, " + summary.Failed + " failed, " + summary.Completed + " of " + summary.Total + " attempted.");
                ReloadBackups();
                RefreshSecurityState();

                bool hasBackup = !string.IsNullOrEmpty(summary.BackupFile);
                string dialogTitle = summary.Stopped ? "Session stopped" : (summary.Failed > 0 ? "Session finished with issues" : (summary.Warnings > 0 ? "Finished with notes" : "Ground Zero finished"));
                StringBuilder msg = new StringBuilder();
                if (summary.Stopped)
                    msg.Append("Stopped after ").Append(summary.Completed).Append(" of ").Append(summary.Total).Append(" tweaks.\n\n");
                msg.Append(summary.Applied).Append(" of ").Append(summary.Total).Append(" tweaks applied · ")
                   .Append(summary.Warnings).Append(summary.Warnings == 1 ? " warning" : " warnings").Append(" · ")
                   .Append(summary.Failed).Append(summary.Failed == 1 ? " failure" : " failures").Append(".\n\n");
                if (hasBackup) msg.Append("Reversible changes were saved to Restore, so you can roll them back at any time.\n");
                else msg.Append("This plan contained only permanent removals, so there is nothing to roll back.\n");
                if (rpOk) msg.Append("System Restore checkpoint: ").Append(description).Append(".");
                else msg.Append("No restore point was created for this session.");

                bool problem = summary.Failed > 0 || summary.Stopped;
                ShowDialog(dialogTitle, msg.ToString(), "Done",
                    delegate
                    {
                        var nav = NavItems.FirstOrDefault(n => n.Key == "configure");
                        if (nav != null) SelectedNav = nav;
                    },
                    problem, false, null);
            }
            catch (Exception ex)
            {
                if (_sessionEngine != null) _sessionEngine.Log("FAIL", "Session aborted by an unexpected error: " + ex.Message);
                _isRunning = false; _isCompleted = true; _stopVisibility = Visibility.Collapsed; _stopRequested = false;
                SetStatus("Failed", "The session stopped unexpectedly. Review the log.", "fail");
                CurrentStep = "Session failed unexpectedly.";
                Raise("CurrentStep"); RaiseRunProperties();
                ShowDialog("Session failed", "Ground Zero hit an unexpected error:\n\n" + ex.Message + "\n\nReview the activity log, then try the remaining tweaks individually.", "OK", null, true, false, null);
            }
            finally
            {
                if (_cts != null) { try { _cts.Dispose(); } catch { } _cts = null; }
                if (_sessionEngine != null) { try { _sessionEngine.EndLog(); } catch { } _sessionEngine = null; }
            }
        }

        private void RequestStop()
        {
            if (!_isRunning || _cts == null || _stopRequested) return;
            _stopRequested = true;
            CurrentStep = "Stopping after the current tweak...";
            Raise("CurrentStep"); Raise("StopEnabled");
            if (_sessionEngine != null) _sessionEngine.Log("WARN", "Stop requested. Ground Zero will finish the current tweak, then halt.");
            try { _cts.Cancel(); } catch { }
        }

        private void SetStatus(string text, string detail, string tone)
        {
            StatusText = text; StatusDetail = detail; StatusTone = tone;
            Raise("StatusText"); Raise("StatusDetail"); Raise("StatusTone");
        }

        private void RaiseRunProperties()
        {
            Raise("IsRunning"); Raise("IsCompleted"); Raise("StopVisibility"); Raise("CancelVisibility"); Raise("StopEnabled");
            Raise("PrimaryEnabled"); Raise("RunButtonLabel");
        }

        private void UpdateProgress()
        {
            _progressValue = _sessionTotal > 0 ? (_sessionCompleted * 100.0 / _sessionTotal) : 0;
            ProgressText = _sessionCompleted + " / " + _sessionTotal;
            ProgressPercentLabel = ((int)Math.Round(_progressValue)) + "%";
            Raise("ProgressValue"); Raise("ProgressText"); Raise("ProgressPercentLabel");
        }

        private void AppendLog(string level, string message)
        {
            Logs.Add(LogEntry.Create(level, message));
            LogCountLabel = Logs.Count + (Logs.Count == 1 ? " entry" : " entries");
            EmptyLogVisibility = Visibility.Collapsed;
            Raise("LogCountLabel"); Raise("EmptyLogVisibility");
        }

        private void ExportLog()
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "Export Ground Zero log";
            dlg.Filter = "Text log (*.txt)|*.txt|Log file (*.log)|*.log";
            dlg.FileName = "groundzero-log-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt";
            if (dlg.ShowDialog() != true) return;
            try
            {
                List<string> lines = new List<string>();
                lines.Add("Ground Zero " + AppVersion + " — session log");
                lines.Add("Computer: " + Environment.MachineName + " · " + WindowsName + " · " + WindowsBuild);
                lines.Add("Status: " + StatusText + " · " + ProgressText + " tweaks · " + IssuesCount + " issues");
                lines.Add(new string('-', 72));
                if (Logs.Count == 0) lines.Add("(no activity recorded in this session)");
                foreach (LogEntry e in Logs) lines.Add("[" + e.Time + "] [" + e.Level + "] " + e.Message);
                File.WriteAllLines(dlg.FileName, lines.ToArray(), new UTF8Encoding(false));
                ShowDialog("Log exported", "The activity log was saved to:\n" + dlg.FileName, "Done", null, false, false, null);
            }
            catch (Exception ex)
            {
                ShowDialog("Export failed", ex.Message, "OK", null, true, false, null);
            }
        }

        // =================== restore / rollback ===================
        private void ReloadBackups()
        {
            List<BackupItem> items = _actionEngine.LoadBackups().Select(b => new BackupItem(b)).ToList();
            Backups.Clear();
            foreach (BackupItem b in items) Backups.Add(b);
            EmptyBackupsVisibility = items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            BackupsListVisibility = items.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            BackupCountLabel = items.Count == 0 ? "No sessions yet" : items.Count + (items.Count == 1 ? " session" : " sessions");
            Raise("EmptyBackupsVisibility"); Raise("BackupsListVisibility"); Raise("BackupCountLabel");
        }

        private void CreateRestorePointNow()
        {
            CreateRestorePointQuickAsync();
        }

        private async void CreateRestorePointQuickAsync()
        {
            SetBusy(true, "Creating a System Restore checkpoint…");
            Engine eng = new Engine(delegate(string l, string m) { });
            RestorePointResult res;
            try { res = await Task.Run(() => eng.CreateRestorePoint("Ground Zero manual checkpoint")); }
            catch (Exception ex) { res = new RestorePointResult { Success = false, Message = ex.Message }; }
            SetBusy(false, "");
            if (res.Success)
            {
                LastRestorePointText = "Last checkpoint · " + DateTime.Now.ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
                Raise("LastRestorePointText");
                ShowDialog("Restore point created", res.Message + "\n\nYou can now run any Ground Zero plan with a safety net.", "Done", null, false, false, null);
            }
            else
            {
                ShowDialog("Restore point failed", res.Message + "\n\nSystem Protection may be disabled. Use “Enable System Protection” on the Restore page, then try again.", "OK", null, true, false, null);
            }
        }

        private void EnableSystemProtectionNow()
        {
            EnableSystemProtectionQuickAsync();
        }

        private async void EnableSystemProtectionQuickAsync()
        {
            SetBusy(true, "Enabling System Protection…");
            Engine eng = new Engine(delegate(string l, string m) { });
            RestorePointResult res;
            try { res = await Task.Run(() => eng.EnableSystemProtection()); }
            catch (Exception ex) { res = new RestorePointResult { Success = false, Message = ex.Message }; }
            SetBusy(false, "");
            if (res.Success)
                ShowDialog("System Protection enabled", res.Message + "\n\nCreate a restore point before your first debloat run, or leave the restore-point toggle on in Debloat.", "Done", null, false, false, null);
            else
                ShowDialog("Could not enable System Protection", res.Message + "\n\nYou can also enable it from Control Panel → System → System protection.", "OK", null, true, false, null);
        }

        private void OnRollbackRequested(object parameter)
        {
            BackupItem item = parameter as BackupItem;
            if (item == null || !item.CanRollback) return;
            ShowDialog("Roll back this session?",
                "Ground Zero will restore " + item.DetailLine + " from " + item.DateLabel + " at " + item.TimeLabel + ".\n\nRemoved apps, Store, Edge and OneDrive are not reinstalled — use Windows System Restore for those. Restored services keep their original start type but may need a restart to run again.",
                "Roll back", delegate { RollbackNowAsync(item); }, true, true, null);
        }

        private async void RollbackNowAsync(BackupItem item)
        {
            SetBusy(true, "Rolling back reversible changes…");
            RollbackResult res;
            try { res = await Task.Run(() => _actionEngine.Rollback(item.Backup)); }
            catch (Exception ex) { res = new RollbackResult(); res.Errors.Add(ex.Message); }
            if (res.Success) _actionEngine.MarkBackupRolledBack(item.Backup);
            SetBusy(false, "");
            ReloadBackups();
            if (res.Success)
            {
                ShowDialog("Rollback complete",
                    "Restored " + res.RegistryRestored + " registry value" + (res.RegistryRestored == 1 ? "" : "s") + ", " +
                    res.ServicesRestored + " service" + (res.ServicesRestored == 1 ? "" : "s") + " and " +
                    res.TasksEnabled + " scheduled task" + (res.TasksEnabled == 1 ? "" : "s") + ".\n\nRestart your PC so restored services and visual settings take effect everywhere.",
                    "Done", null, false, false, null);
            }
            else
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("Some items could not be restored. You can try again, or use Windows System Restore for a full rollback.\n");
                foreach (string e in res.Errors.Take(4)) sb.Append("\n• ").Append(e);
                if (res.Errors.Count > 4) sb.Append("\n…and ").Append(res.Errors.Count - 4).Append(" more.");
                ShowDialog("Rollback finished with issues", sb.ToString(), "OK", null, true, false, null);
            }
        }

        private void OpenBackupFolder()
        {
            try
            {
                Directory.CreateDirectory(_actionEngine.BackupsDir);
                Process.Start("explorer.exe", "\"" + _actionEngine.BackupsDir + "\"");
            }
            catch { }
        }
    }
}
