// ============================================================
//  VRC Outfit Batch Uploader — results of avatar checks
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  Two kinds of checks end up here and stay distinguishable: the
//  VRChat SDK's own and this tool's. A result belongs to exactly
//  one outfit on one platform and is only current until something
//  is edited. What is not known is reported as not known, never
//  as fine.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace ShiroTools
{
    internal enum CheckSource { Sdk, Tool }

    /// <summary>In rising order of importance.</summary>
    internal enum CheckSeverity { Ok, Info, Warning, Blocking }

    internal sealed class CheckResult
    {
        /// <summary>Title of the SDK's texts about performance ranks. The figures say the same in numbers.</summary>
        public const string PERFORMANCE = "performance";

        public CheckSource Source;
        public CheckSeverity Severity;
        public string Title = "";        // short name of the check; empty for the SDK, which only has a text
        public string Text = "";
        public string ObjectName = "";   // what it is about, if a single object

        /// <summary>Shows the object in the editor. Null when there is nothing to show.</summary>
        public Action Select;

        /// <summary>Corrects the problem. Null when the check offers no correction.</summary>
        public Action Fix;

        /// <summary>The SDK's corrections do not say what they change; this tool's do.</summary>
        public string FixScope = "";

        /// <summary>Same check on the same object — used to find an entry again after a recheck.</summary>
        public string Key => Source + "|" + Title + "|" + Text + "|" + ObjectName;
    }

    /// <summary>What kept the SDK from answering.</summary>
    internal enum CheckObstacle { None, NoDescriptor, UnityIsBuilding, NoBuilder, OutOfReach, NotFinished, SdkError }

    /// <summary>The SDK's answer for one outfit on one platform.</summary>
    internal sealed class CheckReport
    {
        public string Outfit = "";
        public UploadPlatform Platform;
        public DateTime CheckedAt;

        /// <summary>False when the SDK's checks could not run. Then the lists say nothing about the avatar.</summary>
        public bool Known;
        public CheckObstacle Obstacle;

        public List<CheckResult> Results = new List<CheckResult>();

        /// <summary>Measured in the same go. Null when the SDK gave no figures.</summary>
        public PerformanceReport Performance;

        /// <summary>The SDK's own words, when it stopped with an error.</summary>
        public string Error = "";

        internal int EditCount;

        public int Count(CheckSeverity severity) => Results.Count(r => r.Severity == severity);
        public int Blocking => Count(CheckSeverity.Blocking);
        public int Warnings => Count(CheckSeverity.Warning);
    }

    internal enum Freshness
    {
        Missing,   // never checked, or for another platform
        Stale,     // something was edited since
        Fresh
    }

    /// <summary>The reports of this session. Not saved: after a script reload everything counts as
    /// unchecked, because edits made meanwhile would go unnoticed.</summary>
    internal sealed class CheckBook
    {
        private readonly Dictionary<(string outfit, UploadPlatform platform), CheckReport> _reports =
            new Dictionary<(string, UploadPlatform), CheckReport>();
        private int _edits;

        /// <summary>Something relevant was edited: every report is out of date. Returns true when one of them
        /// was current until now.</summary>
        public bool MarkEdited()
        {
            bool any = _reports.Values.Any(r => r.EditCount == _edits);
            _edits++;
            return any;
        }

        /// <summary>Something that only concerns one outfit was edited (its items, its Blueprint ID).</summary>
        public void MarkEdited(string outfit)
        {
            foreach (var report in _reports.Values)
                if (report.Outfit == outfit) report.EditCount = -1;
        }

        public void Store(CheckReport report)
        {
            report.EditCount = _edits;
            _reports[(report.Outfit, report.Platform)] = report;
        }

        public CheckReport Find(string outfit, UploadPlatform platform) =>
            outfit != null && _reports.TryGetValue((outfit, platform), out var report) ? report : null;

        public Freshness FreshnessOf(string outfit, UploadPlatform platform)
        {
            var report = Find(outfit, platform);
            if (report == null) return Freshness.Missing;
            return report.EditCount == _edits ? Freshness.Fresh : Freshness.Stale;
        }

        public void Forget(string outfit)
        {
            foreach (var key in _reports.Keys.Where(k => k.outfit == outfit).ToList()) _reports.Remove(key);
        }

        public void Clear() => _reports.Clear();
    }
}
