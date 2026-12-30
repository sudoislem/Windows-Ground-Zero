using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GroundZero
{
    public abstract class ObservableObject : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler PropertyChanged;

        protected void Raise(string name)
        {
            PropertyChangedEventHandler h = PropertyChanged;
            if (h != null) h(this, new PropertyChangedEventArgs(name));
        }

        protected bool Set<T>(ref T field, T value, string name)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            Raise(name);
            return true;
        }
    }

    public class RelayCommand : ICommand
    {
        private readonly Action<object> _execute;
        private readonly Func<object, bool> _canExecute;

        public RelayCommand(Action<object> execute) : this(execute, null) { }
        public RelayCommand(Action<object> execute, Func<object, bool> canExecute)
        {
            _execute = execute;
            _canExecute = canExecute;
        }

        public bool CanExecute(object parameter) { return _canExecute == null || _canExecute(parameter); }
        public void Execute(object parameter) { if (_execute != null) _execute(parameter); }
        public event EventHandler CanExecuteChanged
        {
            add { CommandManager.RequerySuggested += value; }
            remove { CommandManager.RequerySuggested -= value; }
        }
    }

    public class NavItem
    {
        public string Key { get; set; }
        public string Label { get; set; }
        public override string ToString() { return Label; }
    }

    public class TweakItem : ObservableObject
    {
        private bool _isSelected;
        private readonly CategoryGroup _category;
        private readonly Action _onChanged;

        public TweakDef Def { get; private set; }
        public string Title { get { return Def.Title; } }
        public string Description { get { return Def.Description; } }

        public TweakItem(TweakDef def, CategoryGroup category, Action onChanged)
        {
            Def = def; _category = category; _onChanged = onChanged;
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                Raise("IsSelected");
                _category.ItemChanged();
                if (_onChanged != null) _onChanged();
            }
        }

        public void SetSilent(bool value)
        {
            if (_isSelected == value) return;
            _isSelected = value;
            Raise("IsSelected");
        }
    }

    /// <summary>One category tab and the tweaks listed under it.</summary>
    public class CategoryGroup
    {
        private bool _bulk;
        private readonly Action _onChanged;

        public string Key { get; private set; }
        public string Title { get; private set; }
        public string Subtitle { get; private set; }
        public ObservableCollection<TweakItem> Tweaks { get; private set; }

        public CategoryGroup(CategoryDef def, IEnumerable<TweakDef> tweaks, Action onChanged)
        {
            Key = def.Key; Title = def.Title; Subtitle = def.Subtitle;
            _onChanged = onChanged;
            Tweaks = new ObservableCollection<TweakItem>();
            foreach (TweakDef t in tweaks)
            {
                Tweaks.Add(new TweakItem(t, this, null));
            }
        }

        public void ItemChanged()
        {
            if (_bulk) return;
            if (_onChanged != null) _onChanged();
        }

        public void SetAll(bool selected)
        {
            _bulk = true;
            foreach (TweakItem t in Tweaks) t.SetSilent(selected);
            _bulk = false;
            if (_onChanged != null) _onChanged();
        }

        public override string ToString() { return Title; }
    }

    /// <summary>One category tab for apps with the listed apps under it.</summary>
    public class AppCategoryGroup
    {
        private bool _bulk;
        private readonly Action _onChanged;

        public string Key { get; private set; }
        public string Title { get; private set; }
        public ObservableCollection<AppItem> Apps { get; private set; }

        public AppCategoryGroup(AppCategoryDef def, IEnumerable<AppDef> apps, Action onChanged)
        {
            Key = def.Key; Title = def.Title;
            _onChanged = onChanged;
            Apps = new ObservableCollection<AppItem>();
            foreach (AppDef a in apps)
            {
                Apps.Add(new AppItem(a, this, null));
            }
        }

        public void ItemChanged()
        {
            if (_bulk) return;
            if (_onChanged != null) _onChanged();
        }

        public void SetAll(bool selected)
        {
            _bulk = true;
            foreach (AppItem a in Apps) a.SetSilent(selected);
            _bulk = false;
            if (_onChanged != null) _onChanged();
        }

        public override string ToString() { return Title; }
    }

    /// <summary>One app on the flat Apps page: logo, name, command and its own checkbox.</summary>
    public class AppItem : ObservableObject
    {
        private bool _isSelected;
        private string _status = "";
        private readonly Action _onChanged;
        private readonly AppCategoryGroup _category;

        public AppDef Def { get; private set; }
        public string Name { get { return Def.Name; } }
        public System.Windows.Media.ImageSource Icon { get; private set; }

        public AppItem(AppDef def, AppCategoryGroup category, Action onChanged)
        {
            Def = def; _category = category; _onChanged = onChanged;
            Icon = AppIcons.Load(def.Id);
        }

        public bool IsSelected
        {
            get { return _isSelected; }
            set
            {
                if (_isSelected == value) return;
                _isSelected = value;
                Raise("IsSelected");
                if (_category != null) _category.ItemChanged();
                if (_onChanged != null) _onChanged();
            }
        }

        public void SetSilent(bool value)
        {
            if (_isSelected == value) return;
            _isSelected = value;
            Raise("IsSelected");
        }

        public string Status
        {
            get { return _status; }
            set { if (Set(ref _status, value ?? "", "Status")) Raise("StatusVisibility"); }
        }

        public Visibility StatusVisibility { get { return _status.Length > 0 ? Visibility.Visible : Visibility.Collapsed; } }

        public override string ToString() { return Name; }
    }

    /// <summary>One entry on the Startup apps page, with a checkbox that turns it on or off at sign-in.</summary>
    public class StartupItem : ObservableObject
    {
        private bool _isEnabled;
        private readonly Func<StartupItem, bool, bool> _onToggle;

        public StartupEntry Entry { get; private set; }
        public string Name { get { return Entry.Name; } }
        public string Command { get { return Entry.Command; } }
        public string Location { get { return Entry.Location; } }

        public StartupItem(StartupEntry entry, Func<StartupItem, bool, bool> onToggle)
        {
            Entry = entry; _isEnabled = entry.Enabled; _onToggle = onToggle;
        }

        public bool IsEnabled
        {
            get { return _isEnabled; }
            set
            {
                if (_isEnabled == value) return;
                bool ok = _onToggle != null && _onToggle(this, value);
                _isEnabled = ok ? value : Entry.Enabled;
                Raise("IsEnabled");
                Raise("StatusText");
            }
        }

        public string StatusText { get { return _isEnabled ? "Enabled at sign-in" : "Disabled"; } }
    }

    public class LogEntry
    {
        public string Time { get; set; }
        public string Level { get; set; }
        public string Badge { get; set; }
        public string Message { get; set; }

        public static LogEntry Create(string level, string message)
        {
            LogEntry e = new LogEntry();
            e.Time = DateTime.Now.ToString("HH:mm:ss");
            e.Level = level;
            e.Message = message;
            if (level == "OK") e.Badge = "DONE";
            else if (level == "STEP") e.Badge = "STEP";
            else if (level == "WARN") e.Badge = "WARN";
            else if (level == "FAIL") e.Badge = "FAIL";
            else e.Badge = "INFO";
            return e;
        }
    }

    public class BackupItem
    {
        public SessionBackup Backup { get; private set; }
        public string TimeLabel { get; private set; }
        public string DateLabel { get; private set; }
        public string PlanTitle { get; private set; }
        public string PresetLabel { get; private set; }
        public string DetailLine { get; private set; }
        public string RestorePointLine { get; private set; }
        public Visibility RollbackVisibility { get; private set; }
        public Visibility RolledBackVisibility { get; private set; }
        public Visibility NoRollbackVisibility { get; private set; }
        public bool CanRollback { get { return !Backup.RolledBack && Backup.HasRollbackData; } }
        public bool IsRolledBack { get { return Backup.RolledBack; } }

        public BackupItem(SessionBackup b)
        {
            Backup = b;
            DateTimeOffset dto;
            if (DateTimeOffset.TryParse(b.Timestamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out dto))
            {
                DateTime local = dto.LocalDateTime;
                TimeLabel = local.ToString("HH:mm");
                DateLabel = local.ToString("ddd, dd MMM yyyy", CultureInfo.InvariantCulture);
            }
            else { TimeLabel = "--:--"; DateLabel = b.Timestamp ?? "Unknown time"; }

            PlanTitle = string.IsNullOrEmpty(b.PlanTitle) ? "Debloat session" : b.PlanTitle;
            if (b.Preset == "essential") PresetLabel = "ESSENTIAL";
            else if (b.Preset == "groundzero") PresetLabel = "GROUND ZERO";
            else PresetLabel = "CUSTOM";

            List<string> parts = new List<string>();
            if (b.Registry.Count > 0) parts.Add(b.Registry.Count + (b.Registry.Count == 1 ? " registry value" : " registry values"));
            if (b.Services.Count > 0) parts.Add(b.Services.Count + (b.Services.Count == 1 ? " service" : " services"));
            if (b.DisabledTasks.Count > 0) parts.Add(b.DisabledTasks.Count + (b.DisabledTasks.Count == 1 ? " task" : " tasks"));
            if (!string.IsNullOrEmpty(b.PreviousPowerPlanGuid)) parts.Add("power plan");
            if (b.HibernationDisabled) parts.Add("hibernation");
            if (b.ReservedStorageDisabled) parts.Add("reserved storage");
            DetailLine = parts.Count > 0 ? string.Join(" · ", parts.ToArray()) : "No reversible changes recorded";
            RestorePointLine = b.RestorePointCreated ? "Restore point created" : "No restore point";

            bool canRoll = CanRollback;
            RollbackVisibility = canRoll ? Visibility.Visible : Visibility.Collapsed;
            RolledBackVisibility = b.RolledBack ? Visibility.Visible : Visibility.Collapsed;
            NoRollbackVisibility = (!b.RolledBack && !b.HasRollbackData) ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}