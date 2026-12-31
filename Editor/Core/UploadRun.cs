// ============================================================
//  VRC Outfit Batch Uploader — one upload run
//
//  The single description of a batch: which uploads it has, how
//  far each one got and how it ended. The window, the log and the
//  resume after a script reload all work on this one object. It is
//  kept as JSON in SessionState, so it survives platform switches.
//
//  Editor/Core has no Unity and no VRChat types on purpose. These
//  rules decide what counts as uploaded, so they are tested
//  outside Unity: Tests~/, run with tools/run-tests.py.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;

namespace ShiroTools
{
    internal enum UploadPlatform { Windows, Android, iOS }

    // SessionState keeps the values of these enums as numbers, also while a newer version of this tool is
    // imported into a running Unity. New ones go to the end.

    /// <summary>How far one upload has got.</summary>
    internal enum UploadStage
    {
        Queued,
        Preparing,    // switching the scene to the outfit, saving
        Confirming,   // the SDK checks the upload rights and may be waiting for an answer
        Building,     // nothing has left the computer yet
        Uploading,    // from here on an interruption leaves the result open
        Checking,     // asking VRChat whether the new version arrived
        Done,
        Waiting       // VRChat gave no answer and is asked again in a moment. Nothing has been built yet
    }

    /// <summary>How one upload ended.</summary>
    internal enum UploadOutcome
    {
        None,
        Confirmed,    // VRChat serves a new version
        Failed,
        Blocked,      // the avatar did not pass the SDK's checks
        Declined,     // the rights question was answered with no
        Cancelled,
        Unclear       // may or may not have arrived: a person has to look
    }

    /// <summary>Why an upload did not end with <see cref="UploadOutcome.Confirmed"/>, where the tool
    /// knows it. The wording lives in Texts; <see cref="UploadItem.detail"/> keeps the SDK's text.</summary>
    internal enum UploadReason
    {
        None,
        SdkError,             // see detail
        AvatarMissing,
        OutfitMissing,
        PlatformUnavailable,
        InterruptedTwice,     // scripts reloaded during this build more than once
        TimedOut,
        StoppedSilently,      // the SDK returned without an error, but nothing arrived (usually a time-out)
        StillOldVersion,      // the SDK reported success, VRChat still shows the previous version
        NoAnswer,             // VRChat could not be asked
        WrongOwner,
        NotReached,           // the run was stopped before this upload began
        Unreachable           // no connection, or VRChat has trouble of its own (see detail)
    }

    [Serializable]
    internal class UploadItem
    {
        public string outfit = "";
        public string blueprintId = "";
        public UploadPlatform platform;
        public UploadStage stage;
        public UploadOutcome outcome;
        public UploadReason reason;
        public string detail = "";

        /// <summary>What VRChat served for this avatar and platform before the upload ("" = nothing yet).
        /// Only meaningful with <see cref="versionBeforeKnown"/>.</summary>
        public string versionBefore = "";
        public bool versionBeforeKnown;

        /// <summary>The rights question for this avatar was answered with yes. Nothing is sent without it.</summary>
        public bool rightsGiven;

        public int interruptions;     // script reloads in the middle of this upload
        public int switchAttempts;    // platform switches started for this upload
        public int waits;             // how often it waited because VRChat gave no answer

        public bool IsDone => stage == UploadStage.Done;

        /// <summary>True while a second attempt could send the same outfit twice.</summary>
        public bool WasBeingSent => stage == UploadStage.Uploading || stage == UploadStage.Checking;
    }

    [Serializable]
    internal class UploadRun
    {
        public bool active;
        public bool simulated;              // UI prototype: nothing is built or sent
        public string avatar = "";          // for display and the log
        public int avatarInstance;          // the run stays with this scene object, whatever a window selects
        public UploadPlatform startedOn;
        public string version = "";         // base version typed in when the run started
        public string activeBefore = "";    // the outfit to switch back to afterwards
        public string note = "";            // shown below the result: new avatars from before the batch, where the time went
        public bool announced;              // the result has been shown (not yet = shown after a script reload)
        public List<UploadItem> items = new List<UploadItem>();

        /// <summary>The upload to work on next, or null when all are done.</summary>
        public UploadItem Current => items.FirstOrDefault(i => !i.IsDone);

        /// <summary>What to show as "now". While the rights questions are asked, this is the one the
        /// question is about; otherwise the same as <see cref="Current"/>.</summary>
        public UploadItem InProgress => items.FirstOrDefault(i => !i.IsDone && i.stage != UploadStage.Queued) ?? Current;

        public int Total => items.Count;
        public int DoneCount => items.Count(i => i.IsDone);

        /// <summary>"Item 3 of 5": the place of the upload at hand in the list.</summary>
        public int CurrentNumber
        {
            get
            {
                var now = InProgress;
                return now == null ? Total : items.IndexOf(now) + 1;
            }
        }

        public int Count(UploadOutcome outcome) => items.Count(i => i.outcome == outcome);

        public bool AllConfirmed => Total > 0 && Count(UploadOutcome.Confirmed) == Total;

        /// <summary>Uploads a person can send again with one click. Unclear ones are not among them:
        /// they may have arrived, so they are only repeated one by one, on purpose.</summary>
        public List<UploadItem> Retryable => items.Where(i =>
            i.outcome == UploadOutcome.Failed || i.outcome == UploadOutcome.Blocked ||
            i.outcome == UploadOutcome.Declined || i.outcome == UploadOutcome.Cancelled).ToList();

        public void MoveTo(UploadItem item, UploadStage stage)
        {
            if (item.IsDone) return;
            item.stage = stage;
        }

        public void Finish(UploadItem item, UploadOutcome outcome, UploadReason reason = UploadReason.None, string detail = "")
        {
            item.stage = UploadStage.Done;
            item.outcome = outcome;
            item.reason = reason;
            item.detail = detail ?? "";
        }

        /// <summary>Ends the run early. What is finished keeps its result.</summary>
        public void CancelRemaining()
        {
            foreach (var item in items.Where(i => !i.IsDone).ToList())
                Finish(item, UploadOutcome.Cancelled, UploadReason.NotReached);
        }

        /// <summary>Call once after Unity reloaded its scripts. An upload that was still being prepared or
        /// built starts over, because nothing had left the computer. One that was being sent keeps its
        /// stage: the runner asks VRChat about it first and never sends it again by itself.</summary>
        public void RecoverAfterReload()
        {
            var item = Current;
            if (item == null || item.stage == UploadStage.Queued) return;
            if (item.stage == UploadStage.Waiting)   // nothing was going on
            {
                item.stage = UploadStage.Queued;
                return;
            }

            item.interruptions++;
            if (item.WasBeingSent) return;

            if (item.interruptions >= 2) Finish(item, UploadOutcome.Failed, UploadReason.InterruptedTwice);
            else                         item.stage = UploadStage.Queued;
        }

        /// <summary>A new run with the given uploads, started from scratch.</summary>
        public static UploadRun Start(IEnumerable<UploadItem> items, string avatar, int avatarInstance,
            UploadPlatform startedOn, string version, bool simulated = false)
        {
            return new UploadRun
            {
                active = true,
                simulated = simulated,
                avatar = avatar ?? "",
                avatarInstance = avatarInstance,
                startedOn = startedOn,
                version = version ?? "",
                items = items.Select(i => new UploadItem
                {
                    outfit = i.outfit,
                    blueprintId = i.blueprintId ?? "",
                    platform = i.platform
                }).ToList()
            };
        }
    }
}
