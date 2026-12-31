// ============================================================
//  VRC Outfit Batch Uploader — works through an upload run
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  The order of steps and the rules live here; everything that
//  touches Unity or the SDK sits behind IUploadBackend. The real
//  backend is in OutfitBatchRun.cs, the simulated one for the UI
//  prototype in SimulatedUpload.cs. Both run through these rules:
//
//    • no upload without a yes to the rights question; all of
//      them are asked before the first upload, so a long batch can
//      run on its own afterwards;
//    • an upload that was being sent when Unity reloaded is looked
//      up on VRChat, never sent again by itself;
//    • "uploaded" means VRChat serves a new version;
//    • after an error the person decides whether to go on, unless
//      they said beforehand that it shall go on without them. Then
//      an outage is waited out: otherwise every upload still in the
//      queue would fail within seconds.
// ============================================================

using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ShiroTools
{
    internal enum RunEnd
    {
        Finished,
        Cancelled,
        WaitingForPlatform   // Unity is switching platform; the run continues after its script reload
    }

    /// <summary>What the runner needs from Unity and the SDK. Methods may throw; an exception ends the
    /// upload at hand, not the run.</summary>
    internal interface IUploadBackend
    {
        UploadPlatform CurrentPlatform { get; }

        /// <summary>Starts switching. False when Unity cannot build for the platform.</summary>
        bool TrySwitchPlatform(UploadPlatform platform);

        /// <summary><see cref="UploadReason.None"/> when the outfit can be uploaded from the open scene.</summary>
        UploadReason FindObstacle(UploadItem item);

        /// <summary>Switches the scene to the outfit and saves it.</summary>
        Task PrepareAsync(UploadItem item, CancellationToken token);

        /// <summary>The file VRChat serves for this avatar on the current platform; "" when there is none yet.</summary>
        Task<string> ReadServerVersionAsync(UploadItem item, CancellationToken token);

        /// <summary>Lets the SDK ask its rights question for this avatar if it has to. False = answered with no.</summary>
        Task<bool> AskForRightsAsync(UploadItem item, CancellationToken token);

        /// <summary>Builds and sends. Reports <see cref="UploadStage.Uploading"/> when sending starts.
        /// Returns whether the SDK reported success.</summary>
        Task<bool> BuildAndUploadAsync(UploadItem item, Action<UploadStage> reached, CancellationToken token);

        /// <summary>The person wants the run to go on after errors without being asked, because they may not be
        /// there. Read anew every time: it can change while the run goes on.</summary>
        bool Unattended { get; }

        /// <summary>After a failure or a declined rights question, with uploads still waiting: carry on with them?</summary>
        Task<bool> ContinueAfterAsync(UploadItem item);

        /// <summary>The pause of <see cref="UploadRunner.WAIT_SECONDS"/> before VRChat is asked again after it
        /// gave no answer.</summary>
        Task PauseForVRChatAsync(UploadItem item, UploadProblem problem, CancellationToken token);

        /// <summary>The pause between two uploads.</summary>
        Task PauseAsync(CancellationToken token);

        /// <summary>The pause before VRChat is asked again whether an upload arrived.</summary>
        Task PauseBeforeRecheckAsync();

        /// <summary>One upload has its result.</summary>
        void OnFinished(UploadItem item);
    }

    internal sealed class UploadRunner
    {
        /// <summary>VRChat may need a moment until it shows a new version.</summary>
        private const int SERVER_CHECKS = 3;

        /// <summary>One upload waits for VRChat this often at most. After that it has failed and the next one
        /// gets its turn, so a problem of a single avatar cannot hold up the others for good.</summary>
        public const int MAX_WAITS = 60;
        public const int WAIT_SECONDS = 60;

        private readonly UploadRun _run;
        private readonly IUploadBackend _backend;
        private readonly Action _changed;

        /// <param name="changed">Called after every change to the run: save it, redraw.</param>
        public UploadRunner(UploadRun run, IUploadBackend backend, Action changed)
        {
            _run = run;
            _backend = backend;
            _changed = changed ?? (() => { });
        }

        public async Task<RunEnd> RunAsync(CancellationToken token)
        {
            while (true)
            {
                if (token.IsCancellationRequested) return Stop();

                var item = _run.Current;
                if (item == null)
                {
                    _run.active = false;
                    _changed();
                    return RunEnd.Finished;
                }

                if (item.WasBeingSent)   // a script reload interrupted it
                {
                    await SettleAsync(item, true, false, null, token);
                    continue;
                }

                if (_run.items.Any(i => !i.IsDone && !i.rightsGiven))
                {
                    if (!await AskForAllRightsAsync(token)) return Stop();
                    continue;
                }

                if (item.platform != _backend.CurrentPlatform)
                {
                    if (StartSwitch(item)) return RunEnd.WaitingForPlatform;
                    continue;
                }

                await UploadAsync(item, token);

                bool more = _run.Current != null;
                if (more && MayAffectTheRest(item) && !token.IsCancellationRequested && !await GoOnAfterAsync(item))
                    return Stop();

                if (more && !token.IsCancellationRequested)
                {
                    try { await _backend.PauseAsync(token); }
                    catch (OperationCanceledException) { /* handled at the top of the loop */ }
                }
            }
        }

        /// <summary>One question per avatar, however many platforms it is uploaded for. Returns false when the
        /// person wants to stop.</summary>
        private async Task<bool> AskForAllRightsAsync(CancellationToken token)
        {
            foreach (var item in _run.items.Where(i => !i.IsDone).ToList())
            {
                if (item.IsDone || item.rightsGiven) continue;   // settled together with an earlier one
                if (token.IsCancellationRequested) return true;  // the main loop ends the run

                // Uploads without an ID are new avatars, each one its own.
                var sameAvatar = _run.items.Where(i => i == item ||
                    (!i.IsDone && item.blueprintId.Length > 0 && i.blueprintId == item.blueprintId)).ToList();
                Move(item, UploadStage.Confirming);
                try
                {
                    if (await _backend.AskForRightsAsync(item, token))
                    {
                        foreach (var i in sameAvatar) i.rightsGiven = true;
                        Move(item, UploadStage.Queued);
                        continue;
                    }
                    foreach (var i in sameAvatar) Finish(i, UploadOutcome.Declined);
                }
                catch (Exception ex)
                {
                    var problem = UploadProblem.From(ex);
                    if (await WaitForVRChatAsync(item, problem, token)) return true;   // the main loop asks again

                    // Not answered is not a yes. Nothing was sent.
                    var verdict = UploadVerdict.Judge(ServerAnswer.SameVersion, false, false, problem, token.IsCancellationRequested);
                    foreach (var i in sameAvatar) Finish(i, verdict.Outcome, verdict.Reason, verdict.Detail);
                }

                if (_run.Current != null && !token.IsCancellationRequested && !await GoOnAfterAsync(item)) return false;
            }
            return true;
        }

        /// <summary>An error from the SDK or the network may hit the next uploads too, so the person decides.
        /// Problems of a single outfit do not stop the others.</summary>
        private static bool MayAffectTheRest(UploadItem item) =>
            item.outcome == UploadOutcome.Failed &&
            (item.reason == UploadReason.SdkError || item.reason == UploadReason.TimedOut ||
             item.reason == UploadReason.StoppedSilently || item.reason == UploadReason.Unreachable);

        /// <summary>A no to the rights question is always followed by the question whether to go on: that is no
        /// error, and whoever said no is there to answer.</summary>
        private async Task<bool> GoOnAfterAsync(UploadItem item) =>
            _backend.Unattended && item.outcome != UploadOutcome.Declined || await _backend.ContinueAfterAsync(item);

        /// <summary>Waits when VRChat gave no answer and nobody may be there. The upload then starts over, so
        /// this is only for steps before anything is sent. False = do not wait, or not any longer.</summary>
        private async Task<bool> WaitForVRChatAsync(UploadItem item, UploadProblem problem, CancellationToken token)
        {
            if (!problem.IsOutage || !_backend.Unattended || item.waits >= MAX_WAITS || token.IsCancellationRequested)
                return false;

            item.waits++;
            Move(item, UploadStage.Waiting);
            try { await _backend.PauseForVRChatAsync(item, problem, token); }
            catch (OperationCanceledException) { /* handled at the top of the main loop */ }
            Move(item, UploadStage.Queued);
            return true;
        }

        private RunEnd Stop()
        {
            _run.CancelRemaining();
            _run.active = false;
            _changed();
            return RunEnd.Cancelled;
        }

        /// <summary>True when Unity is switching. Otherwise every upload for that platform has failed, so
        /// the run goes on with the platforms that are available.</summary>
        private bool StartSwitch(UploadItem item)
        {
            item.switchAttempts++;
            _changed();   // before the switch: its script reload ends this code at any point after
            if (item.switchAttempts <= 2 && _backend.TrySwitchPlatform(item.platform)) return true;

            FailAll(i => i.platform == item.platform, UploadReason.PlatformUnavailable);
            return false;
        }

        private void FailAll(Func<UploadItem, bool> which, UploadReason reason)
        {
            foreach (var item in _run.items.Where(i => !i.IsDone && which(i)).ToList())
            {
                _run.Finish(item, UploadOutcome.Failed, reason);
                _backend.OnFinished(item);
            }
            _changed();
        }

        private async Task UploadAsync(UploadItem item, CancellationToken token)
        {
            var obstacle = _backend.FindObstacle(item);
            if (obstacle == UploadReason.AvatarMissing)
            {
                FailAll(i => true, obstacle);   // all of them belong to this avatar
                return;
            }
            if (obstacle != UploadReason.None)
            {
                Finish(item, UploadOutcome.Failed, obstacle);
                return;
            }

            bool reportedSuccess = false, asking = false;
            UploadProblem problem = null;
            try
            {
                Move(item, UploadStage.Preparing);
                await _backend.PrepareAsync(item, token);
                if (_backend.CurrentPlatform != item.platform)
                {
                    Move(item, UploadStage.Queued);   // someone switched meanwhile: go back and switch first
                    return;
                }

                asking = true;
                item.versionBefore = await _backend.ReadServerVersionAsync(item, token) ?? "";
                item.versionBeforeKnown = true;
                asking = false;

                token.ThrowIfCancellationRequested();
                if (!item.rightsGiven) throw new InvalidOperationException("No answer to the rights question.");
                Move(item, UploadStage.Building);
                reportedSuccess = await _backend.BuildAndUploadAsync(item, stage => Move(item, stage), token);
            }
            catch (Exception ex)
            {
                problem = UploadProblem.From(ex);
                // Only the question before the build is repeated, never an upload.
                if (asking && await WaitForVRChatAsync(item, problem, token)) return;
            }

            await SettleAsync(item, item.WasBeingSent, reportedSuccess, problem, token);
        }

        /// <summary>Finds out how an upload ended. Asks VRChat only when something was sent.</summary>
        private async Task SettleAsync(UploadItem item, bool sendingStarted, bool reportedSuccess,
            UploadProblem problem, CancellationToken token)
        {
            var server = ServerAnswer.NoAnswer;
            if ((sendingStarted || reportedSuccess) && item.versionBeforeKnown)
            {
                Move(item, UploadStage.Checking);
                server = await AskServerAsync(item);
            }
            else if (!sendingStarted && !reportedSuccess)
                server = ServerAnswer.SameVersion;   // nothing was sent, so nothing can have changed

            var verdict = UploadVerdict.Judge(server, sendingStarted, reportedSuccess, problem, token.IsCancellationRequested);
            Finish(item, verdict.Outcome, verdict.Reason, verdict.Detail);
        }

        /// <summary>Not cancellable on purpose: after Cancel this check is what tells the person whether
        /// the upload still went through.</summary>
        private async Task<ServerAnswer> AskServerAsync(UploadItem item)
        {
            var answer = ServerAnswer.NoAnswer;
            for (int attempt = 0; attempt < SERVER_CHECKS; attempt++)
            {
                if (attempt > 0) await _backend.PauseBeforeRecheckAsync();
                try
                {
                    string now = await _backend.ReadServerVersionAsync(item, CancellationToken.None) ?? "";
                    if (now.Length > 0 && now != item.versionBefore) return ServerAnswer.NewVersion;
                    answer = ServerAnswer.SameVersion;
                }
                catch (Exception) { /* no answer this time; the next attempt may get one */ }
            }
            return answer;
        }

        private void Move(UploadItem item, UploadStage stage)
        {
            _run.MoveTo(item, stage);
            _changed();
        }

        private void Finish(UploadItem item, UploadOutcome outcome, UploadReason reason = UploadReason.None, string detail = "")
        {
            _run.Finish(item, outcome, reason, detail);
            _backend.OnFinished(item);
            _changed();
        }
    }
}
