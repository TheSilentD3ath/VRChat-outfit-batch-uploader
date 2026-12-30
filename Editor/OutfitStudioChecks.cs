// ============================================================
//  VRC Outfit Batch Uploader — checking outfits in the new view
//  (partial class — lives alongside OutfitStudioHost.cs)
//
//  The SDK can only check what is active in the scene, so a check
//  switches the scene to the outfit exactly like an upload would.
//  Its report is kept until something relevant is edited. Whether
//  that happened is learned from Unity's change events, imported
//  assets and the number of parts of the avatar. When in doubt a
//  report counts as out of date: a needless recheck costs seconds,
//  a wrong "Ready" an upload.
//
//  This tool's own checks cost little. They follow edits by
//  themselves, a few outfits at a time.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace ShiroTools
{
    public partial class OutfitBatchUploader
    {
        [NonSerialized] private readonly CheckBook _checks = new CheckBook();
        [NonSerialized] private CancellationTokenSource _checksWanted;   // null = no check is running
        [NonSerialized] private string _checking = "";
        [NonSerialized] private int _checkNumber, _checkTotal;

        private bool IsChecking => _checksWanted != null;

        // ============================================================
        //  The SDK's checks
        // ============================================================
        void IStudioActions.Check(List<string> outfits)
        {
            if (!IsBusy && _avatarRoot != null && outfits.Count > 0) Begin(CheckAsync(outfits));
        }

        void IStudioActions.Show(CheckResult result)
        {
            try { result.Select?.Invoke(); }
            catch (Exception ex) { Debug.LogException(ex); }   // the SDK's code, and the object may be gone by now
        }

        void IStudioActions.Fix(string outfit, CheckResult result)
        {
            if (!IsBusy && _avatarRoot != null && result.Fix != null) Begin(FixAsync(outfit, result));
        }

        /// <summary>One outfit stays active afterwards, so what the checks point to is in view. After several,
        /// the scene goes back to the outfit it showed before.</summary>
        private async Task CheckAsync(List<string> outfits)
        {
            var avatar = _avatarRoot;
            string before = ActiveOutfitName();
            string idBefore = AvatarPipeline()?.blueprintId ?? "";
            Undo.IncrementCurrentGroup();
            int undoBefore = Undo.GetCurrentGroup();
            SaveBlendshapeSnapshot();

            _checkTotal = outfits.Count;
            _checksWanted = new CancellationTokenSource();
            try
            {
                using (SdkCompat.HoldPanel())
                    for (int i = 0; i < outfits.Count && !_checksWanted.IsCancellationRequested; i++)
                    {
                        _checkNumber = i + 1;
                        await CheckOneAsync(outfits[i], avatar);
                    }
                if (!IsStillSelected(avatar)) return;

                var previous = outfits.Count > 1 || outfits[0] == before ? Entry(before) : null;
                var last = Entry(outfits[outfits.Count - 1]);
                if (previous != null)
                {
                    // Exactly as it was: also values and an ID that are in the scene but not saved with the outfit.
                    if (outfits.Count > 1) SwitchSceneTo(previous);
                    SetAvatarId(idBefore);
                    RestoreBlendshapeSnapshot();
                }
                else if (last != null && idBefore.Length > 0 && string.IsNullOrEmpty(AvatarPipeline()?.blueprintId))
                    ReportRemovedBlueprintId(last, idBefore);
                Undo.CollapseUndoOperations(undoBefore);
                await UntilUnityReportedOwnChangesAsync();
            }
            finally { EndChecking(); }
        }

        /// <summary>Lets the SDK correct what it found and checks again. Whether it helped is only known then.</summary>
        private async Task FixAsync(string outfit, CheckResult result)
        {
            var avatar = _avatarRoot;
            _checkNumber = _checkTotal = 1;
            _checksWanted = new CancellationTokenSource();
            try
            {
                using (SdkCompat.HoldPanel())
                {
                    if (!await ShowCheckingAsync(outfit, avatar)) return;
                    var entry = Entry(outfit);
                    string removedId = SwitchSceneTo(entry), error = null;
                    try { result.Fix(); }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex);
                        error = ex.Message;
                    }
                    _checks.MarkEdited();   // it can reach further than this outfit
                    OwnChecksDue();
                    await UntilUnityReportedOwnChangesAsync();

                    var report = await CheckOneAsync(outfit, avatar);
                    if (error != null)                                         Notify(_texts.FixFailed(error), Tone.Error);
                    else if (report == null || !report.Known)                  Notify(_texts.FixUnchecked, Tone.Warning);
                    else if (report.Results.Any(r => r.Key == result.Key))     Notify(_texts.FixWithoutEffect, Tone.Warning);
                    else                                                       Notify(_texts.FixDone, Tone.Success);
                    if (removedId != null) ReportRemovedBlueprintId(entry, removedId);
                }
            }
            finally { EndChecking(); }
        }

        /// <summary>Null when it was cancelled, or the outfit or avatar is gone.</summary>
        private async Task<CheckReport> CheckOneAsync(string outfit, GameObject avatar)
        {
            if (!await ShowCheckingAsync(outfit, avatar)) return null;
            SwitchSceneTo(Entry(outfit));

            var report = SdkCompat.RunAvatarChecks(avatar);
            report.Outfit = outfit;
            report.Platform = GetCurrentPlatform();

            await UntilUnityReportedOwnChangesAsync();
            if (!IsStillSelected(avatar)) return null;
            _checks.Store(report);
            _parts = CountParts();
            Repaint();
            return report;
        }

        /// <summary>Says which outfit it is about, long enough to be drawn: the check itself stops the editor.</summary>
        private async Task<bool> ShowCheckingAsync(string outfit, GameObject avatar)
        {
            _checking = outfit;
            RefreshStudio();
            await Task.Delay(60);
            return IsStillSelected(avatar) && !_checksWanted.IsCancellationRequested && Entry(outfit) != null;
        }

        private bool IsStillSelected(GameObject avatar) => this != null && avatar != null && _avatarRoot == avatar;

        private void EndChecking()
        {
            _checksWanted = null;
            _checking = "";
            if (this != null) Repaint();
        }

        // ============================================================
        //  Noticing edits
        // ============================================================
        /// <summary>Editor updates during which changes count as this tool's own. Unity reports a change only at
        /// the end of the update in which it happened.</summary>
        [NonSerialized] private int _ownChanges;
        [NonSerialized] private double _editedAt;   // 0 = the own checks know about every edit
        [NonSerialized] private int _parts;

        private void WatchForEdits(bool on)
        {
            ObjectChangeEvents.changesPublished -= OnChangesPublished;
            Undo.undoRedoPerformed -= OnEdited;
            ImportedAssets.Changed -= OnEdited;
            EditorApplication.update -= CountDownOwnChanges;
            if (!on) return;
            ObjectChangeEvents.changesPublished += OnChangesPublished;
            Undo.undoRedoPerformed += OnEdited;
            ImportedAssets.Changed += OnEdited;
            EditorApplication.update += CountDownOwnChanges;
        }

        private void CountDownOwnChanges()
        {
            if (_ownChanges > 0) _ownChanges--;
        }

        private async Task UntilUnityReportedOwnChangesAsync()
        {
            while (_ownChanges > 0 && this != null && _studioOpen) await Task.Delay(10);
        }

        private void OnChangesPublished(ref ObjectChangeEventStream stream)
        {
            if (_ownChanges > 0 || _avatarRoot == null) return;
            for (int i = 0; i < stream.length; i++)
                if (ConcernsAvatar(ref stream, i))
                {
                    OnEdited();
                    return;
                }
        }

        private bool ConcernsAvatar(ref ObjectChangeEventStream stream, int i)
        {
            switch (stream.GetEventType(i))
            {
                case ObjectChangeKind.CreateGameObjectHierarchy:
                    stream.GetCreateGameObjectHierarchyEvent(i, out var created);
                    return IsPartOfAvatar(created.instanceId);
                case ObjectChangeKind.DestroyGameObjectHierarchy:
                    stream.GetDestroyGameObjectHierarchyEvent(i, out var destroyed);
                    return IsPartOfAvatar(destroyed.instanceId) || IsPartOfAvatar(destroyed.parentInstanceId);
                case ObjectChangeKind.ChangeGameObjectStructureHierarchy:
                    stream.GetChangeGameObjectStructureHierarchyEvent(i, out var hierarchy);
                    return IsPartOfAvatar(hierarchy.instanceId);
                case ObjectChangeKind.ChangeGameObjectStructure:
                    stream.GetChangeGameObjectStructureEvent(i, out var structure);
                    return IsPartOfAvatar(structure.instanceId);
                case ObjectChangeKind.ChangeGameObjectParent:
                    stream.GetChangeGameObjectParentEvent(i, out var moved);
                    return IsPartOfAvatar(moved.instanceId) || IsPartOfAvatar(moved.previousParentInstanceId) || IsPartOfAvatar(moved.newParentInstanceId);
                case ObjectChangeKind.ChangeGameObjectOrComponentProperties:
                    stream.GetChangeGameObjectOrComponentPropertiesEvent(i, out var properties);
                    return IsPartOfAvatar(properties.instanceId);
                case ObjectChangeKind.ChangeChildrenOrder:
                    return false;
                default:
                    return true;   // assets, prefabs and "something in the scene": they may belong to the avatar
            }
        }

        private bool IsPartOfAvatar(int id)
        {
            var changed = EditorUtility.InstanceIDToObject(id);
            var transform = changed is GameObject go ? go.transform : changed is Component component ? component.transform : null;
            return transform != null && transform.IsChildOf(_avatarRoot.transform);
        }

        private void OnEdited()
        {
            _editedAt = EditorApplication.timeSinceStartup;
            if (_checks.MarkEdited()) Repaint();
        }

        /// <summary>Catches what was added or removed by scripts that tell Unity nothing.</summary>
        private void NoticeOtherParts()
        {
            int parts = CountParts();
            if (parts == _parts) return;
            _parts = parts;
            OnEdited();
        }

        private int CountParts() => _avatarRoot == null ? 0 : _avatarRoot.GetComponentsInChildren<Component>(true).Length;

        /// <summary>Changed files, except scenes: saving one changes nothing about the avatar in it.</summary>
        private sealed class ImportedAssets : AssetPostprocessor
        {
            public static event Action Changed;

            private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
            {
                if (Changed != null && imported.Concat(deleted).Any(path => !path.EndsWith(".unity", StringComparison.OrdinalIgnoreCase)))
                    Changed();
            }
        }

        // ============================================================
        //  This tool's own checks
        // ============================================================
        [NonSerialized] private readonly Dictionary<string, List<CheckResult>> _ownResults = new Dictionary<string, List<CheckResult>>();
        [NonSerialized] private List<CheckResult> _ownAvatarResults = new List<CheckResult>();
        [NonSerialized] private readonly HashSet<string> _ownDue = new HashSet<string>();
        [NonSerialized] private bool _allOwnDue = true;

        /// <summary>For every outfit. Which ones there are is looked up when the checks run: this is also called
        /// while the list is being rebuilt.</summary>
        private void OwnChecksDue()
        {
            _allOwnDue = true;
            MarkBudgetsDirty();
            _studioStale = true;
        }

        /// <summary>Not while someone is still dragging a slider: they walk through the whole avatar.</summary>
        private void RecheckAfterEdits()
        {
            if (_editedAt == 0 || EditorApplication.timeSinceStartup - _editedAt < 0.4) return;
            _editedAt = 0;
            OwnChecksDue();
        }

        /// <summary>First the outfit that is looked at, then those without a result, then the others until the time
        /// is up. The rest follows with the next refresh and shows its last result until then.</summary>
        private void RunOwnChecks()
        {
            if (_allOwnDue)
            {
                _allOwnDue = false;
                _ownDue.Clear();
                _ownDue.UnionWith(_outfits.Where(o => o.Go != null).Select(o => o.Name));
                RecomputeBudgetsNow();
                _ownAvatarResults = CheckAvatar(_texts);
            }

            double until = EditorApplication.timeSinceStartup + 0.015;
            foreach (var o in _outfits.OrderBy(o => o.Name == _studioUi.selected ? 0 : _ownResults.ContainsKey(o.Name) ? 2 : 1).ToList())
            {
                if (!_ownDue.Contains(o.Name) || o.Go == null) continue;
                if (_ownResults.ContainsKey(o.Name) && EditorApplication.timeSinceStartup > until)
                {
                    _studioStale = true;
                    return;
                }
                _ownResults[o.Name] = CheckOutfit(o, _texts);
                _ownDue.Remove(o.Name);
            }
        }
    }
}
