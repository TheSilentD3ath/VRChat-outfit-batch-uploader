// ============================================================
//  VRC Outfit Batch Uploader — how an upload ended
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  The SDK's own answer is not enough. Read in the SDK source
//  (3.8.0 to 3.10.7):
//    • a request that times out while an avatar is being sent is
//      swallowed, and BuildAndUpload returns as if it had worked;
//    • when a late step of the file upload fails, the SDK keeps the
//      old file and still raises its success event;
//    • a cancelled upload arrives as an ordinary UploadException.
//  So VRChat is the witness: an upload counts as confirmed when the
//  avatar record points to a new file for that platform.
// ============================================================

using System;
using System.Text.RegularExpressions;

namespace ShiroTools
{
    internal enum ProblemKind
    {
        None,
        Validation,       // the SDK's avatar checks refused the avatar
        RightsDeclined,   // the person answered no
        WrongOwner,       // the avatar ID belongs to another account
        Interrupted,      // cancelled or timed out
        Unreachable,      // no connection, or VRChat has trouble of its own
        Other
    }

    /// <summary>Raised by this tool when it already knows what the problem is.</summary>
    internal sealed class UploadRefusedException : Exception
    {
        public readonly ProblemKind Kind;
        public UploadRefusedException(ProblemKind kind, string message, Exception inner = null) : base(message, inner) { Kind = kind; }
    }

    /// <summary>What went wrong, read from an exception by type name and text. The SDK's exception types
    /// are not referenced, so a renamed type only makes the answer less specific.</summary>
    internal sealed class UploadProblem
    {
        public ProblemKind Kind;
        public string Text = "";

        /// <summary>VRChat gave no answer, so the same question can work later. A definite answer stays the same.</summary>
        public bool IsOutage => Kind == ProblemKind.Interrupted || Kind == ProblemKind.Unreachable;

        public static readonly UploadProblem None = new UploadProblem { Kind = ProblemKind.None };

        // "rig" as a whole word only: a bare search also hits "copyright", "right" and "original".
        private static readonly Regex RIG_WORD = new Regex(@"\brig(s|ged|ging)?\b", RegexOptions.IgnoreCase);

        public static UploadProblem From(Exception exception)
        {
            if (exception == null) return None;
            if (exception is AggregateException many && many.InnerException != null) exception = many.InnerException;

            // The outermost exception that says something specific wins; its text is what people read.
            for (var e = exception; e != null; e = e.InnerException)
            {
                var kind = KindOf(e);
                if (kind != ProblemKind.Other)
                    return new UploadProblem { Kind = kind, Text = TextOf(exception) };
            }
            return new UploadProblem { Kind = ProblemKind.Other, Text = TextOf(exception) };
        }

        /// <summary>The SDK's API errors keep VRChat's answer in a field ErrorMessage. Their Message only names
        /// the exception type or repeats the address, and the one of a time-out speaks of a cancelled task.</summary>
        private static string TextOf(Exception e)
        {
            var answer = e.GetType().GetField("ErrorMessage")?.GetValue(e) as string;
            if (!string.IsNullOrWhiteSpace(answer)) return answer;
            if (StatusOf(e) > 0) return "HTTP " + StatusOf(e);
            if (e is OperationCanceledException) return "The request timed out.";
            return (IsLostConnection(e) ? e.InnerException?.Message : null) ?? e.Message ?? "";
        }

        /// <summary>The HTTP status VRChat answered with; 0 when the exception carries none.</summary>
        private static int StatusOf(Exception e)
        {
            var status = e.GetType().GetField("StatusCode")?.GetValue(e);
            return status is Enum || status is int ? Convert.ToInt32(status) : 0;
        }

        private static bool IsLostConnection(Exception e) => e.GetType().Name == "HttpRequestException";

        /// <summary>Whether an HTTP status means "not now": a time-out, too many requests or an error on
        /// VRChat's side.</summary>
        public static bool IsTrouble(int httpStatus) => httpStatus == 408 || httpStatus == 429 || httpStatus >= 500;

        private static ProblemKind KindOf(Exception e)
        {
            string type = e.GetType().Name;
            string text = TextOf(e);

            if (e is UploadRefusedException refused) return refused.Kind;
            if (e is OperationCanceledException) return ProblemKind.Interrupted;
            if (IsLostConnection(e) || IsTrouble(StatusOf(e))) return ProblemKind.Unreachable;
            if (type.Contains("CopyrightOwnershipAgreement")) return ProblemKind.RightsDeclined;
            if (type == "OwnershipException")
            {
                if (Has(text, "must agree")) return ProblemKind.RightsDeclined;
                if (Has(text, "different user")) return ProblemKind.WrongOwner;
                return ProblemKind.Other;
            }

            // The SDK reports a failed avatar check as a BuilderException whose text only says so.
            if (type.Contains("Validation") || Has(text, "validation") || Has(text, "humanoid") ||
                Has(text, "bone") || text.Contains("Chest") || RIG_WORD.IsMatch(text))
                return ProblemKind.Validation;

            return ProblemKind.Other;
        }

        private static bool Has(string text, string part) =>
            text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>What VRChat shows after an upload, compared with before.</summary>
    internal enum ServerAnswer
    {
        NoAnswer,      // could not be asked, or the state before the upload is unknown
        SameVersion,
        NewVersion
    }

    internal struct Verdict
    {
        public UploadOutcome Outcome;
        public UploadReason Reason;
        public string Detail;
    }

    internal static class UploadVerdict
    {
        /// <param name="server">What VRChat shows now.</param>
        /// <param name="sendingStarted">The SDK had begun to send the file.</param>
        /// <param name="sdkReportedSuccess">The SDK raised its success event.</param>
        /// <param name="problem">The exception the SDK ended with, if any.</param>
        /// <param name="cancelRequested">The person pressed Cancel.</param>
        public static Verdict Judge(ServerAnswer server, bool sendingStarted, bool sdkReportedSuccess,
            UploadProblem problem, bool cancelRequested)
        {
            problem = problem ?? UploadProblem.None;

            if (server == ServerAnswer.NewVersion) return Make(UploadOutcome.Confirmed);

            switch (problem.Kind)
            {
                case ProblemKind.RightsDeclined: return Make(UploadOutcome.Declined, UploadReason.None, problem.Text);
                case ProblemKind.Validation:     return Make(UploadOutcome.Blocked, UploadReason.SdkError, problem.Text);
                case ProblemKind.WrongOwner:     return Make(UploadOutcome.Failed, UploadReason.WrongOwner, problem.Text);
            }

            // Sent, but nobody can tell whether it arrived.
            if (server == ServerAnswer.NoAnswer && (sendingStarted || sdkReportedSuccess))
                return Make(UploadOutcome.Unclear, UploadReason.NoAnswer, problem.Text);

            if (cancelRequested) return Make(UploadOutcome.Cancelled, UploadReason.None, problem.Text);

            if (sdkReportedSuccess) return Make(UploadOutcome.Unclear, UploadReason.StillOldVersion, problem.Text);

            switch (problem.Kind)
            {
                case ProblemKind.None:        return Make(UploadOutcome.Failed, UploadReason.StoppedSilently);
                case ProblemKind.Interrupted: return Make(UploadOutcome.Failed, UploadReason.TimedOut, problem.Text);
                case ProblemKind.Unreachable: return Make(UploadOutcome.Failed, UploadReason.Unreachable, problem.Text);
                default:                      return Make(UploadOutcome.Failed, UploadReason.SdkError, problem.Text);
            }
        }

        private static Verdict Make(UploadOutcome outcome, UploadReason reason = UploadReason.None, string detail = "") =>
            new Verdict { Outcome = outcome, Reason = reason, Detail = detail ?? "" };
    }
}
