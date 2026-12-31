using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace ShiroTools.Tests
{
    /// <summary>Stands in for Unity and the SDK and writes down what it was asked to do.</summary>
    internal sealed class FakeBackend : IUploadBackend
    {
        public readonly List<string> Calls = new List<string>();
        public readonly List<UploadItem> Finished = new List<UploadItem>();
        public UploadPlatform CurrentPlatform { get; set; } = UploadPlatform.Windows;

        public Func<UploadPlatform, bool> CanSwitch = p => true;
        public Func<UploadItem, UploadReason> Obstacle = i => UploadReason.None;
        public Func<UploadItem, bool> Rights = i => true;
        /// <summary>Gets the item and the "sending has started" callback; returns whether the SDK reported success.</summary>
        public Func<UploadItem, Action<UploadStage>, bool> Upload;
        public Func<UploadItem, bool> GoOn = i => true;
        public Action<UploadItem> WhilePreparing = i => { }, WhileWaiting = i => { };
        public bool Unattended { get; set; }
        public Func<UploadItem, string> Server;

        /// <summary>What VRChat serves, per outfit and platform. An upload that arrives raises it.</summary>
        public readonly Dictionary<string, int> Versions = new Dictionary<string, int>();
        public static string Id(UploadItem i) => i.outfit + "/" + i.platform;

        public FakeBackend()
        {
            Upload = (item, reached) => { reached(UploadStage.Uploading); Arrive(item); return true; };
            Server = item => Versions.TryGetValue(Id(item), out int v) ? "v" + v : "";
        }

        public void Arrive(UploadItem item) { Versions.TryGetValue(Id(item), out int v); Versions[Id(item)] = v + 1; }

        public bool TrySwitchPlatform(UploadPlatform platform)
        {
            Calls.Add("switch " + platform);
            if (!CanSwitch(platform)) return false;
            CurrentPlatform = platform;
            return true;
        }
        public UploadReason FindObstacle(UploadItem item) => Obstacle(item);
        public Task PrepareAsync(UploadItem item, CancellationToken token)
        { Calls.Add("prepare " + Id(item)); token.ThrowIfCancellationRequested(); WhilePreparing(item); return Task.CompletedTask; }
        public Task<string> ReadServerVersionAsync(UploadItem item, CancellationToken token)
        { Calls.Add("ask server " + Id(item)); return Task.FromResult(Server(item)); }
        public Task<bool> AskForRightsAsync(UploadItem item, CancellationToken token)
        { Calls.Add("rights " + Id(item)); return Task.FromResult(Rights(item)); }
        public Task<bool> BuildAndUploadAsync(UploadItem item, Action<UploadStage> reached, CancellationToken token)
        { Calls.Add("upload " + Id(item)); return Task.FromResult(Upload(item, reached)); }
        public Task<bool> ContinueAfterAsync(UploadItem failed) { Calls.Add("continue? " + Id(failed)); return Task.FromResult(GoOn(failed)); }
        public Task PauseAsync(CancellationToken token) { token.ThrowIfCancellationRequested(); return Task.CompletedTask; }
        public Task PauseBeforeRecheckAsync() { Calls.Add("wait"); return Task.CompletedTask; }
        public Task PauseForVRChatAsync(UploadItem item, UploadProblem problem, CancellationToken token)
        { Calls.Add("silence " + Id(item)); WhileWaiting(item); token.ThrowIfCancellationRequested(); return Task.CompletedTask; }
        public void OnFinished(UploadItem item) => Finished.Add(item);

        public int CountCalls(string start) => Calls.Count(c => c.StartsWith(start));
    }

    // The names of the SDK's exceptions; UploadProblem reads names and texts, not types.
    internal class OwnershipException : Exception { public OwnershipException(string m) : base(m) { } }
    internal class BuilderException : Exception { public BuilderException(string m) : base(m) { } }
    internal class UploadException : Exception { public UploadException(string m, Exception inner = null) : base(m, inner) { } }
    internal class ApiErrorException : Exception { public string ErrorMessage; public HttpStatusCode StatusCode; }
    internal class RequestFailedException : Exception { public HttpStatusCode StatusCode; public RequestFailedException(int s) : base("Failed to perform a request for https://…") { StatusCode = (HttpStatusCode)s; } }

    internal class UploadPlannerTests
    {
        private static PlannedOutfit O(string name, bool win = false, bool android = false, bool ios = false) =>
            new PlannedOutfit { Name = name, BlueprintId = "avtr_" + name, Windows = win, Android = android, IOS = ios };
        private static string[] Names(IEnumerable<UploadItem> items) => items.Select(i => i.outfit + "/" + i.platform).ToArray();

        public void StartsWithTheCurrentPlatformAndGroupsByPlatform()
        {
            var plan = UploadPlanner.Plan(new[] { O("A", win: true, android: true), O("B", win: true, android: true, ios: true) }, UploadPlatform.Android);
            Expect.Same(new[] { "A/Android", "B/Android", "A/Windows", "B/Windows", "B/iOS" }, Names(plan), "order");
        }

        public void OutfitWithoutPlatformGoesToTheCurrentOne()
        {
            Expect.Same(new[] { "A/iOS" }, Names(UploadPlanner.Plan(new[] { O("A") }, UploadPlatform.iOS)), "plan");
        }

        public void KeepsTheBlueprintIdOfEachOutfit()
        {
            var plan = UploadPlanner.Plan(new[] { O("A", win: true), O("B", win: true) }, UploadPlatform.Windows);
            Expect.Same(new[] { "avtr_A", "avtr_B" }, plan.Select(i => i.blueprintId).ToArray(), "ids");
        }
    }

    internal class UploadRunnerTests
    {
        internal static UploadRun Run(params string[] names) => UploadRun.Start(
            names.Select(n => { var p = n.Split('/'); return new UploadItem { outfit = p[0], blueprintId = "avtr_" + p[0],
                platform = p.Length > 1 ? (UploadPlatform)Enum.Parse(typeof(UploadPlatform), p[1]) : UploadPlatform.Windows }; }),
            "Avatar", 1, UploadPlatform.Windows, "");

        internal static Task<RunEnd> Go(UploadRun run, FakeBackend backend, CancellationToken token = default, Action changed = null) =>
            new UploadRunner(run, backend, changed).RunAsync(token);

        internal static string Outcomes(UploadRun run) => string.Join(" ", run.items.Select(i => i.outcome.ToString()));

        public async Task UploadsEverythingAndConfirmsItOnTheServer()
        {
            var run = Run("A", "B"); var b = new FakeBackend();
            Expect.Equal(RunEnd.Finished, await Go(run, b), "end");
            Expect.Equal("Confirmed Confirmed", Outcomes(run), "outcomes");
            Expect.True(run.AllConfirmed && !run.active, "run is closed and complete");
        }

        public async Task DeclinedRightsNeverLeadToAnUpload()
        {
            var run = Run("A", "B"); var b = new FakeBackend { Rights = i => i.outfit != "A" };
            await Go(run, b);
            Expect.Equal("Declined Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(0, b.CountCalls("upload A"), "uploads of the declined outfit");
        }

        public async Task AllRightsQuestionsComeBeforeTheFirstUpload()
        {
            var run = Run("A/Windows", "B/Windows", "A/Android"); var b = new FakeBackend();
            while (await Go(run, b) == RunEnd.WaitingForPlatform) run.RecoverAfterReload();
            Expect.Same(new[] { "rights A/Windows", "rights B/Windows" }, b.Calls.Where(c => c.StartsWith("rights")).ToArray(), "one question per avatar");
            Expect.True(b.Calls.FindLastIndex(c => c.StartsWith("rights")) < b.Calls.FindIndex(c => c.StartsWith("prepare")), "questions first");
            Expect.Equal("Confirmed Confirmed Confirmed", Outcomes(run), "outcomes");
        }

        public async Task DeclineAppliesToEveryPlatformOfThatAvatar()
        {
            var run = Run("A/Windows", "A/Android", "B/Windows"); var b = new FakeBackend { Rights = i => i.outfit != "A" };
            await Go(run, b);
            Expect.Equal("Declined Declined Confirmed", Outcomes(run), "outcomes");
        }

        public async Task PersonCanStopAfterADecline()
        {
            var run = Run("A", "B", "C"); var b = new FakeBackend { Rights = i => i.outfit != "B", GoOn = i => false };
            Expect.Equal(RunEnd.Cancelled, await Go(run, b), "end");
            Expect.Equal("Cancelled Declined Cancelled", Outcomes(run), "outcomes");
            Expect.Equal(0, b.CountCalls("upload"), "uploads");
        }

        public async Task UnansweredRightsQuestionIsNotAYes()
        {
            var run = Run("A"); var b = new FakeBackend { Rights = i => throw new Exception("server unavailable") };
            await Go(run, b);
            Expect.Equal(UploadOutcome.Failed, run.items[0].outcome, "outcome");
            Expect.Equal(0, b.CountCalls("upload"), "uploads");
        }

        public async Task CancelWhileAQuestionIsOpenEndsTheRun()
        {
            var cancel = new CancellationTokenSource(); var run = Run("A", "B"); var b = new FakeBackend();
            b.Rights = i => { cancel.Cancel(); throw new OperationCanceledException(); };
            Expect.Equal(RunEnd.Cancelled, await Go(run, b, cancel.Token), "end");
            Expect.Equal("Cancelled Cancelled", Outcomes(run), "outcomes");
        }

        public async Task ShowsTheOutfitTheQuestionIsAbout()
        {
            var run = Run("A", "B", "C"); var b = new FakeBackend(); var shown = new List<string>();
            b.Rights = i => { shown.Add($"{run.InProgress.outfit} {run.CurrentNumber}/{run.Total}"); return true; };
            await Go(run, b);
            Expect.Same(new[] { "A 1/3", "B 2/3", "C 3/3" }, shown.ToArray(), "shown while asking");
        }

        public async Task DeclineInsideTheSdkCallIsADecline()
        {
            var run = Run("A");
            var b = new FakeBackend { Upload = (i, r) => throw new OwnershipException("You must agree to the ownership agreement to upload") };
            await Go(run, b);
            Expect.Equal(UploadOutcome.Declined, run.items[0].outcome, "outcome");
        }

        public async Task SilentSdkReturnIsNotASuccess()
        {
            // SDK 3.10.6: a time-out while sending is swallowed and the call returns normally.
            var run = Run("A");
            var b = new FakeBackend { Upload = (i, reached) => { reached(UploadStage.Uploading); return false; } };
            await Go(run, b);
            Expect.Equal(UploadOutcome.Failed, run.items[0].outcome, "outcome");
            Expect.Equal(UploadReason.StoppedSilently, run.items[0].reason, "reason");
        }

        public async Task SuccessEventWithoutANewVersionIsUnclear()
        {
            // SDK 3.10.6: when the last step of the file upload fails, the success event is raised anyway.
            var run = Run("A");
            var b = new FakeBackend { Upload = (i, reached) => { reached(UploadStage.Uploading); return true; } };
            await Go(run, b);
            Expect.Equal(UploadOutcome.Unclear, run.items[0].outcome, "outcome");
            Expect.Equal(UploadReason.StillOldVersion, run.items[0].reason, "reason");
            Expect.Equal(2, b.CountCalls("wait"), "VRChat gets time to show the new version");
        }

        public async Task NewVersionThatShowsUpLateIsConfirmed()
        {
            var run = Run("A"); int asked = 0; var b = new FakeBackend();
            b.Server = i => ++asked <= 2 ? "old" : "new";   // before, first check, second check
            await Go(run, b);
            Expect.Equal(UploadOutcome.Confirmed, run.items[0].outcome, "outcome");
        }

        public async Task ErrorAfterTheNewVersionArrivedStillCountsAsUploaded()
        {
            var run = Run("A"); var b = new FakeBackend();
            b.Upload = (i, reached) => { reached(UploadStage.Uploading); b.Arrive(i); throw new UploadException("Failed to refresh"); };
            await Go(run, b);
            Expect.Equal(UploadOutcome.Confirmed, run.items[0].outcome, "outcome");
        }

        public async Task NoAnswerFromTheServerAfterSendingIsUnclearAndNotRetryable()
        {
            var run = Run("A"); bool offline = false; var b = new FakeBackend();
            b.Upload = (i, reached) => { reached(UploadStage.Uploading); offline = true; throw new UploadException("connection lost"); };
            b.Server = i => offline ? throw new Exception("offline") : "old";
            await Go(run, b);
            Expect.Equal(UploadOutcome.Unclear, run.items[0].outcome, "outcome");
            Expect.Equal(0, run.Retryable.Count, "retryable");
        }

        public async Task FailedAvatarCheckBlocksOnlyThisOutfitAndAsksNothing()
        {
            var run = Run("A", "B"); var b = new FakeBackend(); var normal = b.Upload;
            b.Upload = (i, reached) => i.outfit == "A" ? throw new BuilderException("Avatar validation failed") : normal(i, reached);
            await Go(run, b);
            Expect.Equal("Blocked Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(0, b.CountCalls("continue?"), "questions");
        }

        public async Task OtherErrorsAskOnceAndStopOnNo()
        {
            var run = Run("A", "B", "C"); var b = new FakeBackend { GoOn = i => false };
            b.Upload = (i, reached) => throw new UploadException("Server error");
            Expect.Equal(RunEnd.Cancelled, await Go(run, b), "end");
            Expect.Equal("Failed Cancelled Cancelled", Outcomes(run), "outcomes");
            Expect.Equal(1, b.CountCalls("upload"), "uploads");
        }

        public async Task DoesNotAskWhenNothingIsLeft()
        {
            var run = Run("A"); var b = new FakeBackend { Upload = (i, r) => throw new UploadException("Server error") };
            Expect.Equal(RunEnd.Finished, await Go(run, b), "end");
            Expect.Equal(0, b.CountCalls("continue?"), "questions");
        }

        public async Task CancelArrivingAsUploadExceptionIsACancel()
        {
            // The SDK wraps the cancellation; the old code reported "Queue complete — 0/0" for this.
            var cancel = new CancellationTokenSource(); var run = Run("A", "B"); var b = new FakeBackend();
            b.Upload = (i, reached) => { reached(UploadStage.Uploading); cancel.Cancel();
                throw new UploadException("Request Cancelled", new TaskCanceledException()); };
            Expect.Equal(RunEnd.Cancelled, await Go(run, b, cancel.Token), "end");
            Expect.Equal("Cancelled Cancelled", Outcomes(run), "outcomes");
            Expect.Equal(UploadReason.NotReached, run.items[1].reason, "second upload never began");
        }

        public async Task CancelThatCameTooLateIsReportedAsUploaded()
        {
            var cancel = new CancellationTokenSource(); var run = Run("A", "B"); var b = new FakeBackend();
            b.Upload = (i, reached) => { reached(UploadStage.Uploading); b.Arrive(i); cancel.Cancel();
                throw new UploadException("Request Cancelled", new TaskCanceledException()); };
            await Go(run, b, cancel.Token);
            Expect.Equal("Confirmed Cancelled", Outcomes(run), "outcomes");
        }

        public async Task SwitchingPlatformStopsTheCodeAndContinuesAfterTheReload()
        {
            var run = Run("A/Windows", "A/Android"); var b = new FakeBackend();
            Expect.Equal(RunEnd.WaitingForPlatform, await Go(run, b), "first part");
            Expect.Equal(UploadStage.Queued, run.items[1].stage, "second upload waits");
            run.RecoverAfterReload();
            Expect.Equal(RunEnd.Finished, await Go(run, b), "second part");
            Expect.Equal("Confirmed Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(2, b.CountCalls("upload"), "uploads");
        }

        public async Task MissingPlatformFailsItsUploadsAndKeepsTheOthers()
        {
            var run = Run("A/Android", "B/Android", "A/Windows"); var b = new FakeBackend { CanSwitch = p => p != UploadPlatform.Android };
            await Go(run, b);
            Expect.Equal("Failed Failed Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(UploadReason.PlatformUnavailable, run.items[0].reason, "reason");
        }

        public async Task PlatformThatNeverChangesDoesNotLoopForever()
        {
            var run = Run("A/Android"); var b = new StubbornBackend();
            for (int i = 0; i < 10 && run.active; i++) await new UploadRunner(run, b, null).RunAsync(CancellationToken.None);
            Expect.Equal(UploadReason.PlatformUnavailable, run.items[0].reason, "reason");
        }

        public async Task MissingOutfitFailsQuietlyMissingAvatarFailsTheRest()
        {
            var run = Run("A", "B"); var b = new FakeBackend { Obstacle = i => i.outfit == "A" ? UploadReason.OutfitMissing : UploadReason.None };
            await Go(run, b);
            Expect.Equal("Failed Confirmed", Outcomes(run), "outfit missing");
            Expect.Equal(0, b.CountCalls("continue?"), "questions");

            run = Run("A", "B"); b = new FakeBackend { Obstacle = i => UploadReason.AvatarMissing };
            await Go(run, b);
            Expect.Equal("Failed Failed", Outcomes(run), "avatar missing");
            Expect.Equal(0, b.CountCalls("upload"), "uploads");
        }

        public async Task PlatformChangedByHandWhilePreparingIsSwitchedBack()
        {
            var run = Run("A/Windows"); var b = new FakeBackend(); bool once = false;
            b.WhilePreparing = i => { if (!once) { once = true; b.CurrentPlatform = UploadPlatform.Android; } };
            Expect.Equal(RunEnd.WaitingForPlatform, await Go(run, b), "switches back");
            await Go(run, b);
            Expect.Equal("Confirmed", Outcomes(run), "outcome");
        }

        public async Task SavesTheStageBeforeSendingStarts()
        {
            var run = Run("A"); var stages = new List<UploadStage>(); var b = new FakeBackend();
            await Go(run, b, default, () => stages.Add(run.items[0].stage));
            Expect.True(stages.IndexOf(UploadStage.Uploading) > stages.IndexOf(UploadStage.Building) &&
                        stages.IndexOf(UploadStage.Checking) > stages.IndexOf(UploadStage.Uploading), string.Join(",", stages));
        }

        private sealed class StubbornBackend : IUploadBackend
        {
            public UploadPlatform CurrentPlatform => UploadPlatform.Windows;
            public bool TrySwitchPlatform(UploadPlatform platform) => true;   // claims to switch and never does
            public UploadReason FindObstacle(UploadItem item) => UploadReason.None;
            public Task PrepareAsync(UploadItem item, CancellationToken token) => throw new Exception("must not get here");
            public Task<string> ReadServerVersionAsync(UploadItem item, CancellationToken token) => throw new Exception("must not get here");
            public Task<bool> AskForRightsAsync(UploadItem item, CancellationToken token) => Task.FromResult(true);
            public Task<bool> BuildAndUploadAsync(UploadItem item, Action<UploadStage> reached, CancellationToken token) => throw new Exception("must not get here");
            public bool Unattended => false;
            public Task<bool> ContinueAfterAsync(UploadItem failed) => Task.FromResult(true);
            public Task PauseAsync(CancellationToken token) => Task.CompletedTask;
            public Task PauseBeforeRecheckAsync() => Task.CompletedTask;
            public Task PauseForVRChatAsync(UploadItem item, UploadProblem problem, CancellationToken token) => throw new Exception("must not get here");
            public void OnFinished(UploadItem item) { }
        }
    }

    /// <summary>"Go on after errors" is ticked: nobody may be there.</summary>
    internal class UnattendedRunTests
    {
        private static UploadRun Run(params string[] names) => UploadRunnerTests.Run(names);
        private static Task<RunEnd> Go(UploadRun run, FakeBackend backend, CancellationToken token = default, Action changed = null) =>
            UploadRunnerTests.Go(run, backend, token, changed);
        private static string Outcomes(UploadRun run) => UploadRunnerTests.Outcomes(run);

        /// <summary>VRChat gives no answer the first few times it is asked for a version.</summary>
        private static FakeBackend Away(int times, Func<Exception> how = null)
        {
            var b = new FakeBackend { Unattended = true }; var normal = b.Server; int asked = 0;
            b.Server = i => asked++ < times ? throw (how == null ? new TaskCanceledException() : how()) : normal(i);
            return b;
        }

        public async Task AnErrorDoesNotStopTheRunToAsk()
        {
            var run = Run("A", "B", "C"); var b = new FakeBackend { Unattended = true, GoOn = i => false }; var normal = b.Upload;
            b.Upload = (i, reached) => i.outfit != "C" ? throw new UploadException("Server error") : normal(i, reached);
            Expect.Equal(RunEnd.Finished, await Go(run, b), "end");
            Expect.Equal("Failed Failed Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(0, b.CountCalls("continue?"), "questions");
        }

        public async Task ANoToTheRightsQuestionStillAsksWhetherToGoOn()
        {
            var run = Run("A", "B"); var b = new FakeBackend { Unattended = true, Rights = i => i.outfit != "A", GoOn = i => false };
            Expect.Equal(RunEnd.Cancelled, await Go(run, b), "end");
            Expect.Equal("Declined Cancelled", Outcomes(run), "outcomes");
            Expect.Equal(0, b.CountCalls("upload"), "uploads");
        }

        public async Task RightsAreAskedForLikeInAnyOtherRun()
        {
            var run = Run("A", "B"); var b = new FakeBackend { Unattended = true, Rights = i => i.outfit != "A" };
            await Go(run, b);
            Expect.Equal("Declined Confirmed", Outcomes(run), "outcomes");
            Expect.Same(new[] { "rights A/Windows", "rights B/Windows" }, b.Calls.Where(c => c.StartsWith("rights")).ToArray(), "questions");
            Expect.Equal(0, b.CountCalls("upload A"), "uploads of the declined outfit");
        }

        public async Task AnOutageBeforeTheBuildIsWaitedOut()
        {
            var run = Run("A", "B"); var b = Away(3); var seen = new List<string>();
            await Go(run, b, default, () => { if (run.InProgress?.stage == UploadStage.Waiting) seen.Add(run.InProgress.outfit + run.InProgress.waits); });
            Expect.Equal("Confirmed Confirmed", Outcomes(run), "outcomes");
            Expect.Same(new[] { "A1", "A2", "A3" }, seen.ToArray(), "shown while waiting");
            Expect.Equal(4, b.CountCalls("prepare A"), "the scene is prepared anew after every wait");
            Expect.Equal(1, b.CountCalls("upload A"), "uploads");
            Expect.Equal(0, b.CountCalls("continue?"), "questions");
        }

        public async Task WaitingEndsAndTheNextUploadGetsItsTurn()
        {
            var run = Run("A", "B"); var b = new FakeBackend { Unattended = true }; var normal = b.Server;
            b.Server = i => i.outfit == "A" ? throw new RequestFailedException(503) : normal(i);
            Expect.Equal(RunEnd.Finished, await Go(run, b), "end");
            Expect.Equal("Failed Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(UploadReason.Unreachable, run.items[0].reason, "reason");
            Expect.Equal(UploadRunner.MAX_WAITS, b.CountCalls("silence A"), "waits");
            Expect.Equal(0, b.CountCalls("upload A"), "uploads");
        }

        public async Task ADefiniteAnswerIsNotWaitedFor()
        {
            foreach (var answer in new Exception[] { new RequestFailedException(404), new ApiErrorException { StatusCode = HttpStatusCode.Unauthorized, ErrorMessage = "Missing Credentials" },
                                                     new UploadRefusedException(ProblemKind.WrongOwner, "not yours"), new InvalidOperationException("Something in this tool") })
            {
                var run = Run("A", "B"); var b = Away(1, () => answer);
                await Go(run, b);
                Expect.Equal("Failed Confirmed", Outcomes(run), answer.GetType().Name);
                Expect.Equal(0, b.CountCalls("silence"), answer.GetType().Name + ", waits");
            }
        }

        public async Task WithSomeoneThereAnOutageAsksAsBefore()
        {
            var run = Run("A", "B"); var b = Away(1); b.Unattended = false; b.GoOn = i => false;
            Expect.Equal(RunEnd.Cancelled, await Go(run, b), "end");
            Expect.Equal("Failed Cancelled", Outcomes(run), "outcomes");
            Expect.Equal(0, b.CountCalls("silence"), "waits");
        }

        public async Task CancelWhileWaitingEndsTheRun()
        {
            var cancel = new CancellationTokenSource(); var run = Run("A", "B"); var b = Away(99); b.WhileWaiting = i => cancel.Cancel();
            Expect.Equal(RunEnd.Cancelled, await Go(run, b, cancel.Token), "end");
            Expect.Equal("Cancelled Cancelled", Outcomes(run), "outcomes");
            Expect.Equal(1, b.CountCalls("silence"), "waits");
        }

        public async Task AnOutageDuringTheRightsQuestionsIsNoAnswerToThem()
        {
            foreach (bool yes in new[] { true, false })
            {
                var run = Run("A", "B"); var b = new FakeBackend { Unattended = true }; int asked = 0;
                b.Rights = i => i.outfit != "B" || (asked++ == 0 ? throw new HttpRequestException("lost") : yes);
                await Go(run, b);
                Expect.Equal(yes ? "Confirmed Confirmed" : "Confirmed Declined", Outcomes(run), "answered later with " + yes);
                Expect.Equal(1, b.CountCalls("rights A"), "nobody is asked twice");
                Expect.Equal(2, b.CountCalls("rights B"), "asked again");
                Expect.Equal(yes ? 1 : 0, b.CountCalls("upload B"), "uploads");
            }
        }

        public async Task WhatWasBeingSentIsNeverSentAgain()
        {
            var run = Run("A", "B"); bool offline = false; var b = new FakeBackend { Unattended = true }; var send = b.Upload; var serve = b.Server;
            b.Upload = (i, reached) => { if (i.outfit != "A") return send(i, reached); reached(UploadStage.Uploading); offline = true; throw new HttpRequestException("lost"); };
            b.Server = i => offline ? throw new HttpRequestException("lost") : serve(i);
            b.WhileWaiting = i => offline = i.waits < 2;
            await Go(run, b);
            Expect.Equal("Unclear Confirmed", Outcomes(run), "outcomes");
            Expect.Equal(1, b.CountCalls("upload A"), "uploads of the unclear one");
            Expect.Equal(0, b.CountCalls("silence A"), "waits after sending");
            Expect.Equal(2, b.CountCalls("silence B"), "the next one waits");
        }

        public async Task TheChoiceCanChangeWhileTheRunGoesOn()
        {
            var run = Run("A", "B", "C", "D"); var b = new FakeBackend { GoOn = i => false };
            b.Upload = (i, reached) => { b.Unattended = i.outfit != "C"; throw new UploadException("Server error"); };
            Expect.Equal(RunEnd.Cancelled, await Go(run, b), "end");
            Expect.Equal("Failed Failed Failed Cancelled", Outcomes(run), "outcomes");
            Expect.Same(new[] { "continue? C/Windows" }, b.Calls.Where(c => c.StartsWith("continue?")).ToArray(), "questions");
        }
    }

    internal class ReloadTests
    {
        private static UploadRun At(UploadStage stage)
        {
            var run = UploadRun.Start(new[] { new UploadItem { outfit = "A" }, new UploadItem { outfit = "B" } }, "Avatar", 1, UploadPlatform.Windows, "");
            run.items[0].stage = stage; run.items[0].versionBefore = "v1"; run.items[0].versionBeforeKnown = true; run.items[0].rightsGiven = true;
            return run;
        }

        public async Task ReloadWhileSendingAsksVRChatAndNeverSendsAgain()
        {
            foreach (var arrived in new[] { true, false })
            {
                var run = At(UploadStage.Uploading); var b = new FakeBackend();
                b.Versions["A/Windows"] = arrived ? 2 : 1;
                run.RecoverAfterReload();
                await new UploadRunner(run, b, null).RunAsync(CancellationToken.None);
                Expect.Equal(arrived ? UploadOutcome.Confirmed : UploadOutcome.Failed, run.items[0].outcome, "arrived: " + arrived);
                Expect.Equal(0, b.CountCalls("upload A"), "repeated uploads");
                Expect.Equal(UploadOutcome.Confirmed, run.items[1].outcome, "the next upload goes on");
            }
        }

        public void ReloadWhileBuildingStartsOverOnceThenGivesUp()
        {
            var run = At(UploadStage.Building);
            run.RecoverAfterReload();
            Expect.Equal(UploadStage.Queued, run.items[0].stage, "first reload");
            run.items[0].stage = UploadStage.Building;
            run.RecoverAfterReload();
            Expect.Equal(UploadReason.InterruptedTwice, run.items[0].reason, "second reload");
        }

        public void ReloadBetweenUploadsCostsNothing()
        {
            foreach (var stage in new[] { UploadStage.Queued, UploadStage.Waiting })
            {
                var run = At(stage);
                for (int i = 0; i < 3; i++) { run.RecoverAfterReload(); Expect.Equal(UploadStage.Queued, run.items[0].stage, stage + ", stage"); run.items[0].stage = stage; }
                Expect.Equal(0, run.items[0].interruptions, stage + ", interruptions");
            }
        }

        public void StoredNumbersKeepTheirMeaning()
        {
            // A run is stored with numbers. Importing a newer version must not turn "done" into something else.
            Expect.Equal("Queued Preparing Confirming Building Uploading Checking Done Waiting", string.Join(" ", Enum.GetNames(typeof(UploadStage))), "stages");
            Expect.Equal("None Confirmed Failed Blocked Declined Cancelled Unclear", string.Join(" ", Enum.GetNames(typeof(UploadOutcome))), "outcomes");
            Expect.Equal("None SdkError AvatarMissing OutfitMissing PlatformUnavailable InterruptedTwice TimedOut StoppedSilently StillOldVersion NoAnswer WrongOwner NotReached Unreachable",
                string.Join(" ", Enum.GetNames(typeof(UploadReason))), "reasons");
        }
    }

    internal class UploadProblemTests
    {
        public void ReadsVRChatsAnswerFromApiErrors()
        {
            Expect.Equal("Avatar not found", UploadProblem.From(new ApiErrorException { ErrorMessage = "Avatar not found" }).Text, "text");
        }

        public void KnowsAnOutageFromAnAnswer()
        {
            bool Outage(Exception ex) => UploadProblem.From(ex).IsOutage;
            foreach (int status in new[] { 408, 429, 500, 502, 503, 504, 520 })
                Expect.True(Outage(new RequestFailedException(status)), "HTTP " + status);
            foreach (int status in new[] { 0, 400, 401, 403, 404, 422 })
                Expect.True(!Outage(new RequestFailedException(status)), "HTTP " + status);
            Expect.True(Outage(new TaskCanceledException()), "timed out");
            Expect.True(Outage(new HttpRequestException("lost")), "no connection");
            Expect.True(Outage(new UploadException("Failed", new HttpRequestException("lost"))), "wrapped");
            Expect.True(Outage(new ApiErrorException { StatusCode = HttpStatusCode.ServiceUnavailable, ErrorMessage = "Validation is down" }), "whatever its text says");
            Expect.True(!Outage(new Exception("connection")), "an error nobody knows");
            Expect.True(!Outage(null), "no error");
        }

        public void SaysWhatHappenedInPlainWords()
        {
            Expect.Equal("HTTP 503", UploadProblem.From(new RequestFailedException(503)).Text, "status");
            Expect.Equal("Too many requests", UploadProblem.From(new ApiErrorException { StatusCode = (HttpStatusCode)429, ErrorMessage = "Too many requests" }).Text, "VRChat's own words");
            Expect.Equal("The request timed out.", UploadProblem.From(new TaskCanceledException()).Text, "time-out");
            Expect.Equal("Error: NameResolutionFailure", UploadProblem.From(new HttpRequestException("An error occurred", new Exception("Error: NameResolutionFailure"))).Text, "reason inside");
            Expect.Equal("lost", UploadProblem.From(new HttpRequestException("lost")).Text, "without one");
            var item = new UploadItem { reason = UploadReason.Unreachable, detail = "HTTP 503" };
            Expect.Equal("VRChat could not be reached (HTTP 503). It still has the previous version.", Texts.English.Explain(item), "explained");
            Expect.Equal("VRChat war nicht erreichbar. Dort liegt weiter die vorige Version.", Texts.German.Explain(new UploadItem { reason = UploadReason.Unreachable }), "without a detail");
        }

        public void KnowsWhatTheToolItselfRefused()
        {
            var refused = new UploadRefusedException(ProblemKind.WrongOwner, "not yours");
            Expect.Equal(ProblemKind.WrongOwner, Kind(refused), "kind");
            Expect.Equal(UploadReason.WrongOwner, UploadVerdict.Judge(ServerAnswer.SameVersion, false, false, UploadProblem.From(refused), false).Reason, "reason");
        }

        private static ProblemKind Kind(Exception e) => UploadProblem.From(e).Kind;

        public void ReadsTheSdkExceptions()
        {
            Expect.Equal(ProblemKind.RightsDeclined, Kind(new OwnershipException("You must agree to the ownership agreement to upload")), "declined");
            Expect.Equal(ProblemKind.Other, Kind(new OwnershipException("Failed to agree to the ownership agreement")), "server refused the yes");
            Expect.Equal(ProblemKind.WrongOwner, Kind(new OwnershipException("Avatar's current ID belongs to a different user, assign a different ID")), "wrong owner");
            Expect.Equal(ProblemKind.Validation, Kind(new BuilderException("Avatar validation failed")), "checks");
            Expect.Equal(ProblemKind.Interrupted, Kind(new UploadException("Request Cancelled", new TaskCanceledException())), "wrapped cancel");
            Expect.Equal(ProblemKind.Interrupted, Kind(new AggregateException(new TaskCanceledException())), "aggregate");
        }

        public void CopyrightIsNotARig()
        {
            Expect.Equal(ProblemKind.Other, Kind(new Exception("Something about copyright and the original")), "copyright");
            Expect.Equal(ProblemKind.Validation, Kind(new Exception("The rig is not valid")), "rig");
        }
    }

    internal class SimulatedUploadTests
    {
        private static async Task<UploadRun> Go(SimulatedEnding ending, int count = 3)
        {
            var run = UploadRun.Start(Enumerable.Range(1, count).Select(n => new UploadItem { outfit = "O" + n,
                platform = n == count ? UploadPlatform.Android : UploadPlatform.Windows }), "Avatar", 1, UploadPlatform.Windows, "", true);
            var backend = new SimulatedUploadBackend(run, UploadPlatform.Windows, ending, (ms, t) => Task.CompletedTask);
            var runner = new UploadRunner(run, backend, null);
            for (int i = 0; i < 10 && await runner.RunAsync(CancellationToken.None) == RunEnd.WaitingForPlatform; i++) { }
            return run;
        }

        public async Task EveryEndingCanBeShown()
        {
            Expect.True((await Go(SimulatedEnding.AllSucceed)).AllConfirmed, "all succeed");
            Expect.Equal(UploadOutcome.Blocked, (await Go(SimulatedEnding.OneFails)).items[1].outcome, "one fails");
            Expect.Equal(UploadOutcome.Unclear, (await Go(SimulatedEnding.OneUnclear)).items[1].outcome, "one unclear");
            Expect.Equal(UploadOutcome.Declined, (await Go(SimulatedEnding.OneDeclined)).items[1].outcome, "one declined");
            Expect.Equal(UploadOutcome.Blocked, (await Go(SimulatedEnding.OneFails, 1)).items[0].outcome, "single upload");
            var outage = await Go(SimulatedEnding.Outage);
            Expect.True(outage.AllConfirmed && outage.items[1].waits == 2 && outage.items[0].waits == 0, "outage");
        }
    }
}
