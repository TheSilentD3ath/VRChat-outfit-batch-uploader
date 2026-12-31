// ============================================================
//  VRC Outfit Batch Uploader — simulated upload
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  Stands in for Unity and the SDK while the new interface is a
//  prototype: it goes through the same steps as a real upload but
//  changes no scene, builds nothing and contacts nobody. The
//  chosen ending makes the rarer results visible on purpose.
// ============================================================

using System;
using System.Threading;
using System.Threading.Tasks;

namespace ShiroTools
{
    internal enum SimulatedEnding { AllSucceed, OneFails, OneUnclear, OneDeclined, Outage }

    internal sealed class SimulatedUploadBackend : IUploadBackend
    {
        private readonly SimulatedEnding _ending;
        private readonly Func<int, CancellationToken, Task> _wait;
        private readonly Action<UploadItem> _finished;
        private readonly Action<float> _sent;
        private readonly UploadItem _special;   // the upload that gets the chosen ending
        private bool _arrived, _asked;

        /// <param name="wait">Waits for a number of milliseconds. Tests pass one that returns at once.</param>
        /// <param name="sent">Told how much of a file has been sent, 0…1.</param>
        public SimulatedUploadBackend(UploadRun run, UploadPlatform current, SimulatedEnding ending,
            Func<int, CancellationToken, Task> wait = null, Action<UploadItem> finished = null, Action<float> sent = null)
        {
            CurrentPlatform = current;
            _ending = ending;
            _wait = wait ?? ((ms, token) => Task.Delay(ms, token));
            _finished = finished;
            _sent = sent;
            _special = ending == SimulatedEnding.AllSucceed || run.Total == 0 ? null : run.items[Math.Min(1, run.Total - 1)];
        }

        public UploadPlatform CurrentPlatform { get; private set; }

        public bool TrySwitchPlatform(UploadPlatform platform)
        {
            CurrentPlatform = platform;   // no real switch, so the runner simply goes on
            return true;
        }

        public UploadReason FindObstacle(UploadItem item) => UploadReason.None;

        public Task PrepareAsync(UploadItem item, CancellationToken token)
        {
            _arrived = false;
            return _wait(500, token);
        }

        public async Task<string> ReadServerVersionAsync(UploadItem item, CancellationToken token)
        {
            await _wait(200, token);
            if (item == _special && _ending == SimulatedEnding.Outage && item.waits < 2)
                throw new TaskCanceledException();   // how the SDK reports a time-out
            if (item.stage == UploadStage.Checking && item == _special && _ending == SimulatedEnding.OneUnclear)
                throw new InvalidOperationException("Simulated: no answer from VRChat.");
            return _arrived ? "simulated-new" : "simulated-old";
        }

        public async Task<bool> AskForRightsAsync(UploadItem item, CancellationToken token)
        {
            await _wait(_asked ? 250 : 1500, token);   // the first one long enough to read what it is about
            _asked = true;
            return !(item == _special && _ending == SimulatedEnding.OneDeclined);
        }

        public async Task<bool> BuildAndUploadAsync(UploadItem item, Action<UploadStage> reached, CancellationToken token)
        {
            await _wait(1600, token);
            if (item == _special && _ending == SimulatedEnding.OneFails)
                throw new InvalidOperationException("Simulated: Avatar validation failed");
            reached(UploadStage.Uploading);
            const int PARTS = 7;
            for (int part = 1; part <= PARTS; part++)
            {
                await _wait(200, token);
                _sent?.Invoke(part / (float)PARTS);
            }
            _arrived = true;
            return true;
        }

        public bool Unattended => true;   // a simulation asks nothing
        public Task<bool> ContinueAfterAsync(UploadItem item) => Task.FromResult(true);
        public Task PauseForVRChatAsync(UploadItem item, UploadProblem problem, CancellationToken token) => _wait(2500, token);
        public Task PauseAsync(CancellationToken token) => _wait(250, token);
        public Task PauseBeforeRecheckAsync() => _wait(250, CancellationToken.None);
        public void OnFinished(UploadItem item) => _finished?.Invoke(item);
    }
}
