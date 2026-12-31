// ============================================================
//  VRC Outfit Batch Uploader — the one status that matters now
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  Sharky and the line next to it show a single state. This file
//  decides which one: a pending decision or a blocking problem
//  comes before activity, activity before leftovers, and "ready"
//  only when the SDK's checks are current and clean.
//  A running batch comes first all the same: no blocked outfit can
//  be in it, so what is wrong with the selected one can wait.
// ============================================================

namespace ShiroTools
{
    internal enum StatusKind
    {
        NoAvatar,
        NoOutfit,
        CheckRequired,
        Checking,
        Ready,
        ReviewWarnings,
        ActionRequired,
        ConfirmationRequired,
        WaitingForVRChat, // it gave no answer and is asked again in a moment
        Pausing,          // between two uploads
        Building,
        Uploading,
        PartialFailure,
        NotConfirmed,     // nothing failed for sure, but it is not known whether everything arrived
        Complete
    }

    internal enum SharkyPose { Resting, Curious, LookingClosely, Alert, Tilted, Concerned, Waiting, Swimming, Happy }

    internal enum Tone { Neutral, Action, Success, Warning, Error }

    /// <summary>Everything the status depends on. Facts only; nothing here is a guess.</summary>
    internal struct StatusFacts
    {
        public bool HasAvatar;
        public bool HasOutfit;

        public bool RunActive;
        public UploadStage Stage;
        public int ItemNumber;
        public int ItemTotal;

        /// <summary>The SDK's rights question is waiting for an answer.</summary>
        public bool ConfirmationPending;

        /// <summary>The SDK's checks are running right now.</summary>
        public bool Checking;

        /// <summary>The SDK's checks for the selected outfit on the current platform.</summary>
        public Freshness Freshness;
        public bool ChecksKnown;
        public int Blocking;
        public int Warnings;

        /// <summary>This tool's own checks. They cost nothing, so they are always current.</summary>
        public int OwnBlocking;
        public int OwnWarnings;

        /// <summary>Results of the last run that nobody has dismissed yet.</summary>
        public bool HasResults;
        public int Confirmed;
        public int NotUploaded;   // failed, blocked, declined or cancelled
        public int Unclear;       // may have arrived
    }

    internal struct WorkspaceStatus
    {
        public StatusKind Kind;
        public SharkyPose Pose;
        public Tone Tone;
        public int Number;   // item number, or count of problems
        public int Total;

        public static WorkspaceStatus From(StatusFacts f)
        {
            // Someone has to answer or fix something.
            if (f.ConfirmationPending) return Make(StatusKind.ConfirmationRequired, SharkyPose.Waiting, Tone.Warning);
            if (!f.RunActive && !f.HasAvatar) return Make(StatusKind.NoAvatar, SharkyPose.Resting, Tone.Neutral);

            // A report that is out of date says nothing about now, neither good nor bad.
            bool current = f.Freshness == Freshness.Fresh && f.ChecksKnown;
            int blocking = f.OwnBlocking + (current ? f.Blocking : 0);
            int warnings = f.OwnWarnings + (current ? f.Warnings : 0);
            if (!f.RunActive && !f.Checking && blocking > 0)
                return Make(StatusKind.ActionRequired, SharkyPose.Concerned, Tone.Error, blocking);

            // Something is happening.
            if (f.RunActive)
            {
                if (f.Stage == UploadStage.Waiting)
                    return Make(StatusKind.WaitingForVRChat, SharkyPose.Waiting, Tone.Warning, f.ItemNumber, f.ItemTotal);
                bool sending = f.Stage == UploadStage.Uploading || f.Stage == UploadStage.Checking;
                return Make(sending ? StatusKind.Uploading : f.Stage == UploadStage.Queued ? StatusKind.Pausing : StatusKind.Building,
                    SharkyPose.Swimming, Tone.Action, f.ItemNumber, f.ItemTotal);
            }
            if (f.Checking) return Make(StatusKind.Checking, SharkyPose.LookingClosely, Tone.Action);

            // Something ended and has not been looked at.
            int results = f.Confirmed + f.NotUploaded + f.Unclear;
            if (f.HasResults && f.NotUploaded > 0)
                return Make(StatusKind.PartialFailure, SharkyPose.Concerned, Tone.Error, f.NotUploaded, results);
            if (f.HasResults && f.Unclear > 0)
                return Make(StatusKind.NotConfirmed, SharkyPose.Concerned, Tone.Warning, f.Unclear, results);
            if (f.HasResults && f.Confirmed > 0)
                return Make(StatusKind.Complete, SharkyPose.Happy, Tone.Success, f.Confirmed, f.Confirmed);

            // Where the selected outfit stands.
            if (!f.HasOutfit) return Make(StatusKind.NoOutfit, SharkyPose.Resting, Tone.Neutral);
            if (!current) return Make(StatusKind.CheckRequired, SharkyPose.Curious, Tone.Neutral);
            if (warnings > 0) return Make(StatusKind.ReviewWarnings, SharkyPose.Tilted, Tone.Warning, warnings);
            return Make(StatusKind.Ready, SharkyPose.Alert, Tone.Success);
        }

        /// <summary>The same rules for one outfit in the list: only where it stands, not what else is going on.</summary>
        public static WorkspaceStatus OfOutfit(Freshness freshness, bool known, int blocking, int warnings,
            int ownBlocking, int ownWarnings) => From(new StatusFacts
            {
                HasAvatar = true, HasOutfit = true, Freshness = freshness, ChecksKnown = known,
                Blocking = blocking, Warnings = warnings, OwnBlocking = ownBlocking, OwnWarnings = ownWarnings
            });

        private static WorkspaceStatus Make(StatusKind kind, SharkyPose pose, Tone tone, int number = 0, int total = 0) =>
            new WorkspaceStatus { Kind = kind, Pose = pose, Tone = tone, Number = number, Total = total };
    }
}
