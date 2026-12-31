// ============================================================
//  VRC Outfit Batch Uploader — running a batch
//  (partial class — lives alongside OutfitBatchUploader.cs)
//
//  Connects the upload rules in Core/UploadRunner.cs to Unity and
//  the VRChat SDK. The run itself (what is queued, how far it is,
//  how it ended) is one object, _run. It is saved in SessionState
//  after every step, so a platform switch or a script reload can
//  pick it up again.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VRC.Core;
using VRC.SDKBase.Editor.Api;   // VRCApi, VRCAvatar

namespace ShiroTools
{
    public partial class OutfitBatchUploader
    {
        private const string SESSION_RUN = "Shiro_UploadRun";

        // [NonSerialized]: Unity carries even private fields over a script reload. None of these may
        // survive one, because the code they describe does not.
        /// <summary>The batch at hand, or the last one with its results.</summary>
        [NonSerialized] private UploadRun _run;
        [NonSerialized] private CancellationTokenSource _cts;
        [NonSerialized] private IDisposable _panelHold;
        [NonSerialized] private bool _workingOnRun;       // inside the runner right now
        [NonSerialized] private bool _isConnecting;       // waiting for the SDK
        [NonSerialized] private bool _needsSignIn;        // the last attempt ended for lack of a login
        [NonSerialized] private float _sendProgress = -1; // 0…1 while the SDK sends a file, -1 = not known
        [NonSerialized] private double _nextResumeTry;

        private bool IsBatchRunning => _run != null && _run.active;

        /// <summary>Something is under way that a second action would disturb.</summary>
        private bool IsBusy => IsBatchRunning || _isExpressBusy || _isConnecting || IsChecking;

        // ============================================================
        //  Starting
        // ============================================================
        /// <param name="note">Something from before the batch that belongs into its summary.</param>
        private async Task StartBatchAsync(List<OutfitEntry> targets, string note = "")
        {
            if (targets.Count == 0 || IsBusy || _avatarRoot == null) return;

            var badIds = targets.Where(o => !IsValidBlueprintId(o.BlueprintId)).Select(o => o.Name).ToList();
            if (badIds.Count > 0)
            {
                SetStatus("Invalid Blueprint ID on: " + string.Join(", ", badIds) +
                          " — expected format avtr_<GUID>. Fix before uploading.", MessageType.Error);
                return;
            }

            await StartRunAsync(UploadPlanner.Plan(targets.Select(Planned), GetCurrentPlatform()), note);
        }

        private static PlannedOutfit Planned(OutfitEntry o) => new PlannedOutfit
        {
            Name = o.Name, BlueprintId = o.BlueprintId, Windows = o.BuildWindows, Android = o.BuildAndroid, IOS = o.BuildIOS
        };

        /// <summary>Uploads that did not go through, again. The Blueprint ID is read anew: correcting it may be
        /// the reason for the second attempt.</summary>
        private async Task UploadAgainAsync(List<UploadItem> items)
        {
            var again = new List<UploadItem>();
            foreach (var item in items)
            {
                var outfit = _outfits.FirstOrDefault(o => o != null && o.Go != null && o.Name == item.outfit);
                if (outfit != null && IsValidBlueprintId(outfit.BlueprintId))
                    again.Add(new UploadItem { outfit = outfit.Name, blueprintId = outfit.BlueprintId, platform = item.platform });
            }
            if (again.Count == 0)
            {
                SetStatus("None of these outfits can be uploaded: they are no longer in the scene or have no valid Blueprint ID.",
                    MessageType.Warning);
                return;
            }
            await StartRunAsync(again);
        }

        private async Task StartRunAsync(List<UploadItem> items, string note = "")
        {
            if (items.Count == 0 || IsBusy || _avatarRoot == null) return;

            var hold = SdkCompat.HoldPanel();
            if (await ConnectAsync() != SdkCompat.Readiness.Ready || this == null || _avatarRoot == null || IsBatchRunning)
            {
                hold.Dispose();
                return;
            }
            _panelHold = hold;

            SaveBlendshapeSnapshot();
            ClearBatchTiming();   // timing sums start from zero with every batch
            _run = UploadRun.Start(items, _avatarRoot.name, _avatarRoot.GetInstanceID(), GetCurrentPlatform(), _avatarVersion);
            _run.activeBefore = ActiveOutfitName();
            _run.note = note;
            SaveRun();
            LogUpload($"Batch started — {_run.Total} upload(s): " +
                      string.Join(", ", _run.items.Select(i => $"{i.outfit} ({i.platform})")));

            await WorkThroughRunAsync();
        }

        /// <summary>Gets the SDK ready. Its panel may stay closed; only signing in for the first time needs it.
        /// Call while holding the panel.</summary>
        private async Task<SdkCompat.Readiness> ConnectAsync()
        {
            _isConnecting = true;
            _needsSignIn = false;
            SetStatus("Connecting to the VRChat SDK…", MessageType.Info);
            Repaint();
            try
            {
                var readiness = await SdkCompat.GetReadyAsync();
                switch (readiness)
                {
                    case SdkCompat.Readiness.Ready:
                        SetStatus("", MessageType.None);
                        break;
                    case SdkCompat.Readiness.NotSignedIn:
                        _needsSignIn = true;
                        SetStatus("You are not signed in to VRChat. Open the VRChat SDK panel and sign in; after that it can stay closed.",
                            MessageType.Error);
                        break;
                    case SdkCompat.Readiness.NoAnswer when IsBatchRunning:
                        SetStatus("VRChat does not answer. It is asked again every minute, and the batch goes on as soon as an answer comes.",
                            MessageType.Warning);
                        break;
                    case SdkCompat.Readiness.NoAnswer:
                        SetStatus("VRChat does not answer. Check your internet connection and try again.", MessageType.Error);
                        break;
                    default:
                        SetStatus("The VRChat SDK's builder is not available. Look for compile errors in the Console.", MessageType.Error);
                        break;
                }
                return readiness;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                SetStatus("Could not connect to the VRChat SDK: " + Truncate(ex.Message, 140), MessageType.Error);
                return SdkCompat.Readiness.NoBuilder;
            }
            finally
            {
                _isConnecting = false;
                Repaint();
            }
        }

        // ============================================================
        //  Running, resuming, ending
        // ============================================================
        private async Task WorkThroughRunAsync()
        {
            if (!IsBatchRunning || _workingOnRun) return;
            _workingOnRun = true;
            _panelHold = _panelHold ?? SdkCompat.HoldPanel();
            _cts?.Dispose();
            _cts = new CancellationTokenSource();

            RunEnd end;
            try
            {
                end = await new UploadRunner(_run, new SdkUploadBackend(this), OnRunChanged).RunAsync(_cts.Token);
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                _run.CancelRemaining();
                end = RunEnd.Cancelled;
            }
            finally { _workingOnRun = false; }

            // The switch normally ends in a script reload, and OnEnable takes over. If it does not, go on here.
            if (end == RunEnd.WaitingForPlatform) ResumeRunWhenReady();
            else                                  EndRun();
        }

        private void OnRunChanged()
        {
            SaveRun();
            var item = _run.InProgress;
            if (item != null)
                SetStatus(StageText(item), item.stage == UploadStage.Waiting ? MessageType.Warning : MessageType.Info, alsoInStudio: false);
            if (item == null || item.stage != UploadStage.Uploading) _sendProgress = -1;
            if (this != null) Repaint();
        }

        private string StageText(UploadItem item)
        {
            string which = $"[{_run.CurrentNumber}/{_run.Total}] {item.outfit} ({item.platform})";
            switch (item.stage)
            {
                case UploadStage.Preparing:  return which + ": switching the scene to this outfit…";
                case UploadStage.Confirming: return which + ": the VRChat SDK is checking the upload rights. " +
                                                    "Its question is about this outfit.";
                case UploadStage.Building:   return which + ": building…";
                case UploadStage.Uploading:  return which + ": uploading…";
                case UploadStage.Checking:   return which + ": checking that the new version arrived…";
                case UploadStage.Waiting:    return which + ": VRChat does not answer. It is asked again every minute " +
                                                    $"({item.waits} of {UploadRunner.MAX_WAITS})…";
                default:                     return item.platform != GetCurrentPlatform()
                                                 ? $"Switching Unity to {item.platform} for {item.outfit}…" : which + ": next…";
            }
        }

        /// <summary>From OnEnable: picks up a run that a script reload interrupted, or shows the result of one
        /// that finished just before.</summary>
        private void PickUpRunAfterReload()
        {
            // OnEnable also fires when the window is docked. Then nothing was interrupted.
            if (_workingOnRun || IsBatchRunning && _run.simulated) return;
            _run = LoadRun();
            if (_run == null) return;

            if (_run.simulated)
            {
                // Its code is gone, and only the new view knows what to do with its result.
                if (_run.active || !_studioOpen) { _run = null; SaveRun(); }
                return;
            }
            if (_run.active)
            {
                _run.RecoverAfterReload();
                SaveRun();
                ResumeRunWhenReady();
            }
            else if (!_run.announced) EditorApplication.update += AnnounceRunWhenReady;
        }

        private void ResumeRunWhenReady()
        {
            _nextResumeTry = 0;
            EditorApplication.update -= ResumeRunTick;   // never registered twice
            EditorApplication.update += ResumeRunTick;
        }

        private void ResumeRunTick()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating || _isConnecting) return;
            if (EditorApplication.timeSinceStartup < _nextResumeTry) return;
            _nextResumeTry = EditorApplication.timeSinceStartup + 2.0;
            if (_needsSignIn && !SdkCompat.IsSignedIn) return;   // someone has to sign in; do not keep asking VRChat
            Begin(ResumeRunAsync());
        }

        private async Task ResumeRunAsync()
        {
            _panelHold = _panelHold ?? SdkCompat.HoldPanel();
            var readiness = await ConnectAsync();
            if (readiness == SdkCompat.Readiness.NoAnswer)
                _nextResumeTry = EditorApplication.timeSinceStartup + UploadRunner.WAIT_SECONDS;
            if (readiness != SdkCompat.Readiness.Ready) return;   // tried again until it works or is cancelled
            EditorApplication.update -= ResumeRunTick;
            await WorkThroughRunAsync();
        }

        private void CancelRun()
        {
            if (!IsBatchRunning) return;
            if (_run.simulated) _simulation?.Cancel();
            else if (_workingOnRun)
            {
                SetStatus("Cancelling…", MessageType.Info);
                _cts?.Cancel();                           // the runner ends the run once the SDK has let go
            }
            else
            {
                _run.CancelRemaining();
                EndRun();
            }
            Repaint();
        }

        private void EndRun()
        {
            EditorApplication.update -= ResumeRunTick;
            _run.active = false;
            _run.announced = false;
            _sendProgress = -1;

            // Back to the outfit that was active before, together with its ID and items. Otherwise the last
            // uploaded outfit would stay active and wear the restored blendshapes of another one.
            if (_run.activeBefore.Length > 0 && SelectRunAvatar())
            {
                var before = _outfits.FirstOrDefault(o => o != null && o.Go != null && o.Name == _run.activeBefore);
                if (before != null) ActivateOutfit(before);
            }
            RestoreBlendshapeSnapshot();

            LogUpload("Batch " + (_run.Count(UploadOutcome.Cancelled) > 0 ? "cancelled" : "finished") + " — " + CountsText(_run) + ".");
            _run.note = string.Join("\n", new[] { _run.note, FinishBatchTiming() }.Where(line => !string.IsNullOrEmpty(line)));
            SaveRun();

            _panelHold?.Dispose();
            _panelHold = null;

            bool switching = _run.startedOn != GetCurrentPlatform() && SwitchPlatform(_run.startedOn);
            if (switching) SetStatus($"Switching Unity back to {_run.startedOn}…", MessageType.Info);
            EditorApplication.update -= AnnounceRunWhenReady;
            EditorApplication.update += AnnounceRunWhenReady;
            Repaint();
        }

        private void AnnounceRunWhenReady()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            EditorApplication.update -= AnnounceRunWhenReady;
            if (_run == null || _run.active || _run.announced) return;

            _run.announced = true;
            SaveRun();
            SetStatus(SummaryText(_run), _run.AllConfirmed ? MessageType.Info : MessageType.Warning, alsoInStudio: false);
            if (_run.AllConfirmed) PlayConfirmSound();
            else                   Debug.LogWarning("[OutfitBatchUploader] " + SummaryText(_run));
            FlashTaskbar();
            Repaint();
        }

        private static string CountsText(UploadRun run)
        {
            var parts = new List<string> { $"{run.Count(UploadOutcome.Confirmed)} of {run.Total} confirmed by VRChat" };
            foreach (var outcome in new[] { UploadOutcome.Failed, UploadOutcome.Blocked, UploadOutcome.Declined,
                                            UploadOutcome.Unclear, UploadOutcome.Cancelled })
                if (run.Count(outcome) > 0) parts.Add($"{run.Count(outcome)} {Texts.English.Outcome(outcome).ToLowerInvariant()}");
            return string.Join(", ", parts);
        }

        private static string SummaryText(UploadRun run)
        {
            string text = (run.Count(UploadOutcome.Cancelled) > 0 ? "Stopped — " : "Queue complete — ") + CountsText(run) + ".";
            var unclear = run.items.Where(i => i.outcome == UploadOutcome.Unclear).ToList();
            var problems = run.Retryable.Where(i => i.reason != UploadReason.NotReached).ToList();   // those are only counted
            if (problems.Count > 0)
                text += "\n\nNot uploaded:\n• " + string.Join("\n• ", problems.Select(i =>
                    $"{i.outfit} ({i.platform}) — {Truncate(Texts.English.Explain(i), 160)}"));
            if (unclear.Count > 0)
                text += "\n\nPlease look at these on VRChat. They may have arrived, so they are not repeated automatically:\n• " +
                        string.Join("\n• ", unclear.Select(i => $"{i.outfit} ({i.platform})"));
            if (run.note.Length > 0) text += "\n\n" + run.note;
            return text;
        }

        private void SaveRun()
        {
            if (_run == null) SessionState.EraseString(SESSION_RUN);
            else              SessionState.SetString(SESSION_RUN, JsonUtility.ToJson(_run));
        }

        private static UploadRun LoadRun()
        {
            string json = SessionState.GetString(SESSION_RUN, "");
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<UploadRun>(json); }
            catch (Exception) { return null; }
        }

        /// <summary>0…1 for a progress bar. Building has no measurable progress of its own.</summary>
        private float RunProgress()
        {
            if (_run == null || _run.Total == 0) return 0f;
            float part = 0f;
            switch (_run.InProgress?.stage)
            {
                case UploadStage.Preparing: part = 0.05f; break;
                case UploadStage.Building:  part = 0.1f; break;
                case UploadStage.Uploading: part = 0.5f + 0.4f * Mathf.Clamp01(_sendProgress); break;
                case UploadStage.Checking:  part = 0.95f; break;
            }
            return (_run.DoneCount + part) / _run.Total;
        }

        // ============================================================
        //  The scene side of a run
        // ============================================================
        /// <summary>A run belongs to one avatar. If another one was selected meanwhile, go back.</summary>
        private bool SelectRunAvatar()
        {
            if (_avatarRoot != null && _avatarRoot.GetInstanceID() == _run.avatarInstance) return true;
            var avatar = EditorUtility.InstanceIDToObject(_run.avatarInstance) as GameObject;
            if (avatar == null) return false;
            SelectAvatar(avatar);
            return true;
        }

        private string ActiveOutfitName()
        {
            var active = _outfits.Where(o => o != null && o.Go != null && IsShownActive(o)).ToList();
            return active.Count == 1 ? active[0].Name : "";
        }

        /// <summary>Unity and the SDK for one run.</summary>
        private sealed class SdkUploadBackend : IUploadBackend
        {
            private readonly OutfitBatchUploader _w;
            private VRCAvatar _avatar;          // VRChat's record of the avatar at hand, read right before the build
            private UploadTimes _times = new UploadTimes();

            public SdkUploadBackend(OutfitBatchUploader window) { _w = window; }

            public UploadPlatform CurrentPlatform => GetCurrentPlatform();

            public bool TrySwitchPlatform(UploadPlatform platform)
            {
                MarkPlatformSwitchStarted();
                if (SwitchPlatform(platform)) return true;
                ClearPlatformSwitchMark();
                return false;
            }

            public UploadReason FindObstacle(UploadItem item)
            {
                _w.RecordPlatformSwitchIfPending(CurrentPlatform);
                if (!_w.SelectRunAvatar()) return UploadReason.AvatarMissing;
                return Outfit(item) == null ? UploadReason.OutfitMissing : UploadReason.None;
            }

            private OutfitEntry Outfit(UploadItem item) =>
                _w._outfits.FirstOrDefault(o => o != null && o.Go != null && o.Name == item.outfit);

            public async Task PrepareAsync(UploadItem item, CancellationToken token)
            {
                _times = new UploadTimes { Start = _w.TimingNow() };
                _w.ActivateOutfit(Outfit(item));
                _times.Activated = _w.TimingNow();

                // The one thing that must never go wrong: this outfit on another avatar's ID.
                var pipeline = _w._avatarRoot.GetComponent<PipelineManager>();
                if (pipeline == null || pipeline.blueprintId != item.blueprintId)
                    throw new InvalidOperationException("The Blueprint ID on the avatar is not the one of this upload. Nothing was built.");

                FlushScene();
                _times.Saved = _w.TimingNow();
                await Task.Delay(1500, token);
            }

            public async Task<string> ReadServerVersionAsync(UploadItem item, CancellationToken token)
            {
                bool before = item.stage == UploadStage.Preparing;
                double started = _w.TimingNow();
                var record = await VRCApi.GetAvatar(item.blueprintId, forceRefresh: true, cancellationToken: token);
                if (before)
                {
                    _avatar = record;
                    _times.Fetch = _w.TimingNow() - started;
                    CheckOwner(record);
                }
                else _times.Check += _w.TimingNow() - started;
                return SdkCompat.ServedFile(record);
            }

            private static void CheckOwner(VRCAvatar record)
            {
                if (APIUser.CurrentUser == null || record.AuthorId != APIUser.CurrentUser.id)
                    throw new UploadRefusedException(ProblemKind.WrongOwner, "The Blueprint ID belongs to another VRChat account.");
            }

            public async Task<bool> AskForRightsAsync(UploadItem item, CancellationToken token)
            {
                var record = await VRCApi.GetAvatar(item.blueprintId, cancellationToken: token);
                CheckOwner(record);
                await Task.Delay(50, token);   // a Unity dialog stops the editor: show first which outfit it is about
                return await SdkCompat.AskForRightsAsync(record, token);
            }

            public async Task<bool> BuildAndUploadAsync(UploadItem item, Action<UploadStage> reached, CancellationToken token)
            {
                if (!SdkCompat.TryGetBuilder(out var builder))
                    throw new InvalidOperationException("The VRChat SDK's builder is not available.");

                if (!string.IsNullOrWhiteSpace(_w._run.version))
                    _avatar.Description = VersionStamp.Apply(_avatar.Description, _w._run.version, append: _w._versionMode != 0);

                bool success = false;
                void BuildStarted(object s, object e)   => _times.BuildStart = _w.TimingNow();
                void BuildSucceeded(object s, string p) => _times.FileBytes = UploadTimes.SizeOf(p);
                void BuildFinished(object s, string e)  => _times.BuildEnd = _w.TimingNow();
                void UploadStarted(object s, EventArgs e) { _times.UploadStart = _w.TimingNow(); reached(UploadStage.Uploading); }
                void UploadProgressed(object s, (string status, float percentage) p) { _w._sendProgress = p.percentage; _w.Repaint(); }
                void UploadFinished(object s, string e) => _times.UploadEnd = _w.TimingNow();
                void UploadSucceeded(object s, string id) { if (id == item.blueprintId) success = true; }

                builder.OnSdkBuildStart += BuildStarted;
                builder.OnSdkBuildSuccess += BuildSucceeded;
                builder.OnSdkBuildFinish += BuildFinished;
                builder.OnSdkUploadStart += UploadStarted;
                builder.OnSdkUploadProgress += UploadProgressed;
                builder.OnSdkUploadFinish += UploadFinished;
                builder.OnSdkUploadSuccess += UploadSucceeded;
                _times.SdkStart = _w.TimingNow();
                try
                {
                    await builder.BuildAndUpload(_w._avatarRoot, _avatar, cancellationToken: token);
                }
                catch (Exception ex)
                {
                    // The SDK's exception only says "validation failed". The reasons are in its check results.
                    if (UploadProblem.From(ex).Kind == ProblemKind.Validation) throw WithReasons(ex);
                    throw;
                }
                finally
                {
                    _times.SdkEnd = _w.TimingNow();
                    builder.OnSdkBuildStart -= BuildStarted;
                    builder.OnSdkBuildSuccess -= BuildSucceeded;
                    builder.OnSdkBuildFinish -= BuildFinished;
                    builder.OnSdkUploadStart -= UploadStarted;
                    builder.OnSdkUploadProgress -= UploadProgressed;
                    builder.OnSdkUploadFinish -= UploadFinished;
                    builder.OnSdkUploadSuccess -= UploadSucceeded;
                }
                return success;
            }

            private static Exception WithReasons(Exception ex)
            {
                var reasons = SdkCompat.ReadLastChecks().Results.Where(r => r.Severity == CheckSeverity.Blocking)
                    .Select(r => r.Text).Distinct().ToList();
                return reasons.Count == 0 ? ex
                    : new UploadRefusedException(ProblemKind.Validation, ex.Message + ": " + string.Join(" / ", reasons), ex);
            }

            public bool Unattended => _w._goOnAfterErrors;

            public Task<bool> ContinueAfterAsync(UploadItem item)
            {
                bool declined = item.outcome == UploadOutcome.Declined;
                return Task.FromResult(EditorUtility.DisplayDialog(
                    declined ? "Rights not confirmed" : "Upload failed",
                    declined
                        ? $"\"{item.outfit}\" will not be uploaded.\n\nGo on with the other outfits?"
                        : $"\"{item.outfit}\" ({item.platform}) was not uploaded:\n{Truncate(Texts.English.Explain(item), 300)}\n\n" +
                          $"Go on with the other outfits?\n\nWith \"{GC_GO_ON.text}\" ticked, a batch does not stop to ask this.",
                    "Go on", "Stop"));
            }

            public Task PauseForVRChatAsync(UploadItem item, UploadProblem problem, CancellationToken token)
            {
                if (item.waits == 1)
                    LogUpload($"WAIT  {item.outfit} ({item.platform}): VRChat does not answer. It is asked again every minute, up to " +
                              $"{UploadRunner.MAX_WAITS} times. Reason: {problem.Text}");
                return Task.Delay(UploadRunner.WAIT_SECONDS * 1000, token);
            }

            public Task PauseAsync(CancellationToken token) => Task.Delay(UploadTimes.PAUSE_MS, token);
            public Task PauseBeforeRecheckAsync() => Task.Delay(2000);

            public void OnFinished(UploadItem item)
            {
                string what = $"{item.outfit} ({item.platform})";
                if (item.outcome == UploadOutcome.Confirmed)
                {
                    bool versioned = !string.IsNullOrWhiteSpace(_w._run.version);
                    LogUpload($"OK    {what} → {item.blueprintId}" + (versioned ? $"  v: {_w._run.version}" : ""));
                    if (versioned) AvatarVersionManager.SetVersion(item.blueprintId, _w._run.version);
                    OutfitProjectData.MarkUploaded(Outfit(item)?.Data, item.platform.ToString());
                    _w.RecordUploadTiming(item, _times, pauseAfter: _w._run.Current != null);
                    return;
                }
                string word = item.outcome == UploadOutcome.Unclear ? "CHECK" : item.outcome == UploadOutcome.Failed ? "FAIL " : "SKIP ";
                LogUpload($"{word} {what}: {Texts.English.Outcome(item.outcome)}. {Texts.English.Explain(item)}");
            }
        }

        // ---- Flush scene so the SDK builder sees the tag change ----
        private static void FlushScene()
        {
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            // Pump the editor loop so Unity registers the tag changes before the build starts
            EditorApplication.Step();
        }

        // ---- Platforms ----
        private static UploadPlatform GetCurrentPlatform()
        {
            var target = EditorUserBuildSettings.activeBuildTarget;
            if (target == BuildTarget.Android) return UploadPlatform.Android;
            if (target == BuildTarget.iOS) return UploadPlatform.iOS;
            return UploadPlatform.Windows;
        }

        /// <summary>Switches Unity's build target. Unity reloads its scripts afterwards.</summary>
        private static bool SwitchPlatform(UploadPlatform platform)
        {
            var group = platform == UploadPlatform.Android ? BuildTargetGroup.Android
                      : platform == UploadPlatform.iOS ? BuildTargetGroup.iOS : BuildTargetGroup.Standalone;
            var target = platform == UploadPlatform.Android ? BuildTarget.Android
                       : platform == UploadPlatform.iOS ? BuildTarget.iOS : BuildTarget.StandaloneWindows64;

            if (!BuildPipeline.IsBuildTargetSupported(group, target))
            {
                Debug.LogError($"[OutfitBatchUploader] Build target {target} is not supported or not installed.");
                return false;
            }
            if (EditorUserBuildSettings.activeBuildTarget == target) return true;
            if (EditorUserBuildSettings.SwitchActiveBuildTarget(group, target)) return true;
            Debug.LogError($"[OutfitBatchUploader] Unity refused to switch the active build target to {target}.");
            return false;
        }

        // ---- Blendshapes as they were before a run or a check ----
        [Serializable]
        private class BlendShapeSnapshot
        {
            public List<string> names   = new List<string>();
            public List<float>  weights = new List<float>();
        }

        private void SaveBlendshapeSnapshot()
        {
            if (_skinRenderer == null || _skinRenderer.sharedMesh == null) return;
            var mesh = _skinRenderer.sharedMesh;
            var snap = new BlendShapeSnapshot();
            for (int i = 0; i < mesh.blendShapeCount; i++)
            {
                snap.names.Add(mesh.GetBlendShapeName(i));
                snap.weights.Add(_skinRenderer.GetBlendShapeWeight(i));
            }
            SessionState.SetString("ShiroOutfit_BSSnap", JsonUtility.ToJson(snap));
        }

        private void RestoreBlendshapeSnapshot()
        {
            string json = SessionState.GetString("ShiroOutfit_BSSnap", "");
            SessionState.EraseString("ShiroOutfit_BSSnap");
            if (string.IsNullOrEmpty(json) || _skinRenderer == null || _skinRenderer.sharedMesh == null) return;

            BlendShapeSnapshot snap = null;
            try { snap = JsonUtility.FromJson<BlendShapeSnapshot>(json); } catch { }
            if (snap == null || snap.names == null || snap.weights == null || snap.names.Count != snap.weights.Count) return;

            Undo.RecordObject(_skinRenderer, "Restore blendshapes");
            var mesh = _skinRenderer.sharedMesh;
            for (int i = 0; i < snap.names.Count; i++)
            {
                int idx = mesh.GetBlendShapeIndex(snap.names[i]);
                if (idx >= 0) _skinRenderer.SetBlendShapeWeight(idx, snap.weights[i]);
            }
            EditorUtility.SetDirty(_skinRenderer);
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        }
    }
}
