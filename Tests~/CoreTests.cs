using System.Collections.Generic;
using System.Linq;

namespace ShiroTools.Tests
{
    internal class WorkspaceStatusTests
    {
        private static StatusFacts Clean() => new StatusFacts { HasAvatar = true, HasOutfit = true, Freshness = Freshness.Fresh, ChecksKnown = true };
        private static StatusKind Kind(StatusFacts f) => WorkspaceStatus.From(f).Kind;

        public void ReadyNeedsCurrentCleanChecks()
        {
            Expect.Equal(StatusKind.Ready, Kind(Clean()), "clean");
            var f = Clean(); f.Freshness = Freshness.Stale; Expect.Equal(StatusKind.CheckRequired, Kind(f), "stale");
            f = Clean(); f.Freshness = Freshness.Missing; Expect.Equal(StatusKind.CheckRequired, Kind(f), "missing");
            f = Clean(); f.ChecksKnown = false; Expect.Equal(StatusKind.CheckRequired, Kind(f), "checks could not run");
            f = Clean(); f.Warnings = 1; Expect.Equal(StatusKind.ReviewWarnings, Kind(f), "warnings");
        }

        public void DecisionsAndBlockersComeBeforeActivity()
        {
            var f = Clean(); f.RunActive = true; f.ConfirmationPending = true;
            Expect.Equal(StatusKind.ConfirmationRequired, Kind(f), "rights question during a run");
            f = Clean(); f.Blocking = 2; f.Warnings = 3; f.HasResults = true; f.Confirmed = 5;
            var s = WorkspaceStatus.From(f);
            Expect.Equal(StatusKind.ActionRequired, s.Kind, "blocker"); Expect.Equal(2, s.Number, "count");
        }

        public void OldBlockersDoNotCount()
        {
            var f = Clean(); f.Blocking = 2; f.Freshness = Freshness.Stale;
            Expect.Equal(StatusKind.CheckRequired, Kind(f), "stale blocker");
        }

        public void ActivityShowsItemAndTotal()
        {
            var f = Clean(); f.RunActive = true; f.Stage = UploadStage.Building; f.ItemNumber = 3; f.ItemTotal = 5;
            var s = WorkspaceStatus.From(f);
            Expect.Equal(StatusKind.Building, s.Kind, "building"); Expect.Equal(3, s.Number, "item"); Expect.Equal(5, s.Total, "of");
            f.Stage = UploadStage.Uploading; Expect.Equal(StatusKind.Uploading, Kind(f), "uploading");
        }

        public void PartialFailureStaysUntilDismissed()
        {
            var f = Clean(); f.HasResults = true; f.Confirmed = 4; f.NotUploaded = 1;
            var s = WorkspaceStatus.From(f);
            Expect.Equal(StatusKind.PartialFailure, s.Kind, "kind"); Expect.Equal(1, s.Number, "failed"); Expect.Equal(5, s.Total, "of");
            f.HasResults = false; Expect.Equal(StatusKind.Ready, Kind(f), "dismissed");
        }

        public void AnUnclearUploadIsNeverCalledFailedOrDone()
        {
            var f = Clean(); f.HasResults = true; f.Confirmed = 3; f.Unclear = 1;
            var s = WorkspaceStatus.From(f);
            Expect.Equal(StatusKind.NotConfirmed, s.Kind, "only unclear"); Expect.Equal(1, s.Number, "unclear"); Expect.Equal(4, s.Total, "of");
            f.NotUploaded = 2; s = WorkspaceStatus.From(f);
            Expect.Equal(StatusKind.PartialFailure, s.Kind, "failures as well"); Expect.Equal(2, s.Number, "only what surely failed"); Expect.Equal(6, s.Total, "of");
        }

        public void NoAvatarNoOutfit()
        {
            Expect.Equal(StatusKind.NoAvatar, Kind(new StatusFacts()), "no avatar");
            Expect.Equal(StatusKind.NoOutfit, Kind(new StatusFacts { HasAvatar = true }), "no outfit");
        }

        public void EveryKindHasItsOwnPoseExceptWhereTheBriefSharesOne()
        {
            Expect.Equal(SharkyPose.Resting, WorkspaceStatus.From(new StatusFacts()).Pose, "no avatar");
            var f = Clean(); f.Checking = true; Expect.Equal(SharkyPose.LookingClosely, WorkspaceStatus.From(f).Pose, "checking");
            f = Clean(); f.Warnings = 1; Expect.Equal(SharkyPose.Tilted, WorkspaceStatus.From(f).Pose, "warnings");
            f = Clean(); f.HasResults = true; f.Confirmed = 2; Expect.Equal(SharkyPose.Happy, WorkspaceStatus.From(f).Pose, "complete");
        }
    }

    internal class CheckBookTests
    {
        private static CheckReport Report(string outfit, UploadPlatform platform = UploadPlatform.Windows) =>
            new CheckReport { Outfit = outfit, Platform = platform, Known = true };

        public void ResultsBelongToOneOutfitAndOnePlatform()
        {
            var book = new CheckBook(); book.Store(Report("Dress"));
            Expect.Equal(Freshness.Fresh, book.FreshnessOf("Dress", UploadPlatform.Windows), "same");
            Expect.Equal(Freshness.Missing, book.FreshnessOf("Dress – With Bag", UploadPlatform.Windows), "its variant");
            Expect.Equal(Freshness.Missing, book.FreshnessOf("Dress", UploadPlatform.Android), "other platform");
            Expect.Equal(Freshness.Missing, book.FreshnessOf(null, UploadPlatform.Windows), "nothing selected");
        }

        public void EditsMakeResultsStale()
        {
            var book = new CheckBook(); book.Store(Report("Dress")); book.Store(Report("Suit"));
            book.MarkEdited("Dress");
            Expect.Equal(Freshness.Stale, book.FreshnessOf("Dress", UploadPlatform.Windows), "edited outfit");
            Expect.Equal(Freshness.Fresh, book.FreshnessOf("Suit", UploadPlatform.Windows), "other outfit");
            book.MarkEdited();
            Expect.Equal(Freshness.Stale, book.FreshnessOf("Suit", UploadPlatform.Windows), "after an edit to the body");
            book.Store(Report("Suit"));
            Expect.Equal(Freshness.Fresh, book.FreshnessOf("Suit", UploadPlatform.Windows), "checked again");
        }
    }

    internal class OutfitSearchTests
    {
        private static readonly (string name, string baseName)[] ALL =
            { ("Black Dress", null), ("Black Dress – With Bag", "Black Dress"), ("Café Hoodie", null), ("Suit", null) };
        private static string[] Find(string query) => OutfitSearch.Filter(ALL, query, o => o.name, o => o.baseName).Select(o => o.name).ToArray();

        public void FindsWordsInAnyOrderWithoutCaseAndAccents()
        {
            Expect.Same(new[] { "Café Hoodie" }, Find("hood CAFE"), "accents");
            Expect.Same(ALL.Select(o => o.name).ToArray(), Find("  "), "empty query");
            Expect.Same(new string[0], Find("dress hoodie"), "no hit");
        }

        public void KeepsOutfitAndVariantTogether()
        {
            Expect.Same(new[] { "Black Dress", "Black Dress – With Bag" }, Find("bag"), "hit in the variant");
            Expect.Same(new[] { "Black Dress", "Black Dress – With Bag" }, Find("dress"), "hit in the outfit");
        }
    }

    internal class VersionStampTests
    {
        public void ReplacesOrAppends()
        {
            Expect.Equal("1.2", VersionStamp.Apply("My avatar", "1.2", append: false), "replace");
            Expect.Equal("My avatar\nv1.2", VersionStamp.Apply("My avatar", "1.2", append: true), "append");
            Expect.Equal("My avatar\nv1.3", VersionStamp.Apply("My avatar\nv1.2\n", "v1.3", append: true), "update");
            Expect.Equal("My avatar", VersionStamp.Apply("My avatar", " ", append: false), "no version");
        }
    }
}
