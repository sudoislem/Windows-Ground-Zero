using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace GroundZero
{
    public enum RiskLevel { Safe = 0, Moderate = 1, Advanced = 2 }

    public enum SpecialAction { None, OneDrive, Edge, PowerPlan, Hibernate, ReservedStorage, DefenderGuard, UpdateGuard }

    /// <summary>A single registry value Ground Zero wants to write or delete.</summary>
    public class RegMutation
    {
        public string Hive { get; set; }      // HKLM or HKCU
        public string Key { get; set; }
        public string Name { get; set; }
        public string Kind { get; set; }      // DWord, String, ExpandString, QWord, Binary
        public object Data { get; set; }
        public bool Delete { get; set; }
    }

    public class CategoryDef
    {
        public string Key { get; set; }
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public CategoryDef(string key, string title, string subtitle)
        { Key = key; Title = title; Subtitle = subtitle; }
    }

    /// <summary>Declarative definition of one customizable tweak.</summary>
    public class TweakDef
    {
        public string Id { get; set; }
        public string CategoryKey { get; set; }
        public string Title { get; set; }
        public string Description { get; set; }
        public RiskLevel Risk { get; set; }
        public bool InEssential { get; set; }
        public bool InGroundZero { get; set; }
        /// <summary>True for tweaks that only exist on Windows 11 (hidden on Windows 10).</summary>
        public bool Windows11Only { get; set; }
        public SpecialAction Special { get; set; }
        public List<RegMutation> Registry { get; private set; }
        public List<string> Services { get; private set; }
        public List<string> Tasks { get; private set; }
        public List<string> Appx { get; private set; }

        public TweakDef()
        {
            Registry = new List<RegMutation>();
            Services = new List<string>();
            Tasks = new List<string>();
            Appx = new List<string>();
            Special = SpecialAction.None;
        }

        /// <summary>True when the tweak uninstalls software or otherwise cannot be rolled back by the app.</summary>
        public bool IsIrreversible
        {
            get { return Appx.Count > 0 || Special == SpecialAction.OneDrive || Special == SpecialAction.Edge; }
        }
    }

    // ---------- Backup DTOs (serialized with JavaScriptSerializer) ----------

    public class RegBackup
    {
        public string Hive { get; set; }
        public string Key { get; set; }
        public string Name { get; set; }
        public bool Existed { get; set; }
        public string Kind { get; set; }
        public string Value { get; set; }
    }

    public class ServiceBackup
    {
        public string Name { get; set; }
        public int Start { get; set; }
    }

    public class SessionBackup
    {
        public string Id { get; set; }
        public string Timestamp { get; set; }
        public string Preset { get; set; }
        public string PlanTitle { get; set; }
        public int TweakCount { get; set; }
        public bool RestorePointCreated { get; set; }
        public string RestorePointDescription { get; set; }
        public bool RolledBack { get; set; }
        public List<RegBackup> Registry { get; set; }
        public List<ServiceBackup> Services { get; set; }
        public List<string> DisabledTasks { get; set; }
        public List<string> TweakIds { get; set; }
        public string PreviousPowerPlanGuid { get; set; }
        public string PreviousPowerPlanName { get; set; }
        public bool HibernationDisabled { get; set; }
        public bool ReservedStorageDisabled { get; set; }

        public SessionBackup()
        {
            Registry = new List<RegBackup>();
            Services = new List<ServiceBackup>();
            DisabledTasks = new List<string>();
            TweakIds = new List<string>();
        }

        public bool HasRollbackData
        {
            get
            {
                return Registry.Count > 0 || Services.Count > 0 || DisabledTasks.Count > 0
                    || !string.IsNullOrEmpty(PreviousPowerPlanGuid) || HibernationDisabled || ReservedStorageDisabled;
            }
        }
    }

    public class RestorePointResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
    }

    public class ReenableResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public List<string> Errors { get; private set; }
        public ReenableResult() { Errors = new List<string>(); }
    }
}
