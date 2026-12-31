using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace ShiroTools.Tests
{
    /// <summary>Calls every text once in both languages, with every value of every enum.</summary>
    internal class TextsTests
    {
        private static IEnumerable<object> Samples(Type type)
        {
            if (type == typeof(int))      return new object[] { 0, 1, 2 };
            if (type == typeof(string))   return new object[] { "Sample" };
            if (type == typeof(double))   return new object[] { 0d, 61.4, 82400d };
            if (type == typeof(bool))     return new object[] { true, false };
            if (type == typeof(DateTime)) return new object[] { new DateTime(2026, 1, 2, 3, 4, 5) };
            if (type == typeof(TimeSpan)) return new object[] { TimeSpan.Zero, TimeSpan.FromMinutes(5), TimeSpan.FromHours(3), TimeSpan.FromDays(1), TimeSpan.FromDays(9) };
            if (type.IsEnum)              return Enum.GetValues(type).Cast<object>();
            if (type == typeof(WorkspaceStatus)) return Samples(typeof(StatusKind)).Select(k => (object)new WorkspaceStatus { Kind = (StatusKind)k, Number = 2, Total = 5 });
            if (type == typeof(CheckReport)) return Samples(typeof(CheckObstacle)).Select(o => (object)new CheckReport { Obstacle = (CheckObstacle)o, Error = "Sample" });
            if (type == typeof(CheckResult)) return new object[] { new CheckResult { Text = "This avatar has textures bigger than 4096." }, new CheckResult { Text = "Something new", Severity = CheckSeverity.Blocking } };
            if (type == typeof(Metric))   return Samples(typeof(MetricKind)).Select(k => (object)new Metric { Kind = (MetricKind)k, SdkName = "Cloth", Value = 5, Limits = new double[] { 1, 2, 3, 4 } });
            if (type == typeof(UploadItem))
                return Samples(typeof(UploadOutcome)).SelectMany(o => Samples(typeof(UploadStage)).SelectMany(s => Samples(typeof(UploadReason)).Select(r =>
                    (object)new UploadItem { outfit = "Sample", outcome = (UploadOutcome)o, stage = (UploadStage)s, reason = (UploadReason)r, detail = "Sample" })));
            if (type == typeof(UploadRun))
                return Samples(typeof(UploadItem)).Select(i => (object)new UploadRun { items = { (UploadItem)i } });
            throw new TestFailure("no sample for " + type.Name);
        }

        private static IEnumerable<object[]> Calls(ParameterInfo[] parameters)
        {
            IEnumerable<object[]> calls = new[] { new object[0] };
            foreach (var p in parameters)
            {
                var type = p.ParameterType.IsByRef ? p.ParameterType.GetElementType() : p.ParameterType;
                var samples = p.IsOut ? new object[] { null } : Samples(type).ToArray();
                calls = calls.SelectMany(c => samples.Select(s => c.Append(s).ToArray())).ToList();
            }
            return calls;
        }

        private static string Tell(object[] arguments) => string.Join(", ", arguments.Select(a => a?.ToString()));

        public void EveryTextExistsInBothLanguages()
        {
            // The explanation of an upload that went well is empty on purpose, so is a note where the SDK's text is enough.
            var mayBeEmpty = new HashSet<string> { "Explain", "SdkNote", "RunTitle", "Outcome" };
            foreach (var texts in new[] { Texts.English, Texts.German })
                foreach (var member in typeof(Texts).GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (member is PropertyInfo property && property.PropertyType == typeof(string))
                        Good(property.Name, (string)property.GetValue(texts));
                    if (member is MethodInfo method && !method.IsSpecialName && method.ReturnType == typeof(string))
                        foreach (var arguments in Calls(method.GetParameters()))
                            Good($"{method.Name}({Tell(arguments)})", (string)method.Invoke(texts, arguments));

                    void Good(string call, string text)
                    {
                        string what = $"{texts.Language} {call}: <{text}>";
                        Expect.True(text != null, what);
                        Expect.True(text.Length > 0 || mayBeEmpty.Contains(member.Name), what + " is empty");
                        Expect.True(!text.Contains("{0}") && !text.Contains("  ") && text == text.Trim(), what);
                    }
                }
        }

        public void GermanIsTranslated()
        {
            var same = typeof(Texts).GetProperties().Where(p => p.PropertyType == typeof(string) && (string)p.GetValue(Texts.English) == (string)p.GetValue(Texts.German))
                .Select(p => p.Name).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Expect.Same(new[] { "AppName", "Blendshapes", "BlueprintId", "BlueprintIdHint", "CheckBlendshapes", "CheckBlueprintId", "CheckName", "FaceEmo", "Original", "PageOutfits", "Simulation", "TabDetails" }, same, "the same in both");
        }

        public void OneIsNotMany()
        {
            Expect.Equal("1 outfit queued", Texts.English.Queued(1), "one");
            Expect.Equal("2 outfits queued", Texts.English.Queued(2), "two");
            Expect.Equal("1 Outfit vorgemerkt", Texts.German.Queued(1), "eins");
            Expect.Equal("1 neuer Avatar, 2 Aktualisierungen", Texts.German.NewAndUpdates(1, 2), "beides");
            Expect.Equal("2 updates", Texts.English.NewAndUpdates(0, 2), "only updates");
        }

        public void NumbersFollowTheLanguage()
        {
            Expect.Equal("82,400", Texts.English.Number(82400), "English");
            Expect.Equal("82.400", Texts.German.Number(82400), "German");
            Expect.Equal("61,4 MB", Texts.German.Figure(MetricKind.TextureMemory, 61.4), "with unit");
        }

        public void OnlyRealUploadsAreCalledUploaded()
        {
            var item = new UploadItem { outfit = "O", stage = UploadStage.Done, outcome = UploadOutcome.Confirmed };
            var real = new UploadRun { items = { item } };
            var played = new UploadRun { simulated = true, items = { item } };
            Expect.Equal("VRChat has every new version.", Texts.English.ResultCounts(real), "real");
            Expect.Equal("Played through. Nothing was built or sent.", Texts.English.ResultCounts(played), "simulated");
        }

        public void BetweenTwoUploadsItSaysPause()
        {
            var run = new UploadRun { active = true, items = { new UploadItem { stage = UploadStage.Done, outcome = UploadOutcome.Confirmed }, new UploadItem { outfit = "B" } } };
            Expect.Equal("Pause before 2\u00A0of\u00A02", Texts.English.RunTitle(run), "waiting for the second");
            run.items[1].stage = UploadStage.Building;
            Expect.Equal("Building: 2\u00A0of\u00A02", Texts.English.RunTitle(run), "building the second");
        }
    }

    internal class SdkMessageTests
    {
        private static CheckResult Sdk(string text, CheckSeverity severity = CheckSeverity.Warning) => new CheckResult { Text = text, Severity = severity };

        public void SharedFilesAreAnnouncedBeforeTheyChange()
        {
            string text = Texts.English.SdkFix(Sdk("This avatar has textures bigger than 4096. Please reduce them to save memory for users."), out var reach);
            Expect.Equal(FixReach.SharedFiles, reach, "reach");
            Expect.Equal("Texture size", Texts.English.SdkTitle(Sdk("This avatar has textures bigger than 4096.")), "title");
            Expect.True(text.Contains("maximum size"), text);
            Expect.True(Texts.English.Reach(reach).Contains("Every outfit and avatar") && Texts.English.Reach(reach).Contains("does not take it back"), "scope");
            Expect.True(Texts.German.Reach(reach).Contains("jedes Outfit und jeden Avatar"), "German scope");
        }

        public void UnknownMessagesKeepTheirTextAndPromiseNothing()
        {
            string text = Texts.English.SdkFix(Sdk("A check of tomorrow"), out var reach);
            Expect.Equal(FixReach.Unknown, reach, "reach");
            Expect.True(text.Contains("does not know"), text);
            Expect.True(Texts.English.Reach(reach).Contains("may not"), "no promise about Undo");
            Expect.Equal("Problem", Texts.English.SdkTitle(Sdk("A check of tomorrow", CheckSeverity.Blocking)), "title of a blocker");
            Expect.Equal("Warnung", Texts.German.SdkTitle(Sdk("A check of tomorrow")), "title of a warning");
        }

        public void SaysWhenEveryOutfitIsAffected()
        {
            var colliders = Sdk("This avatar contains a total of 6 global PhysBone colliders, but the maximum number allowed per avatar is 4.", CheckSeverity.Blocking);
            Expect.True(Texts.English.SdkNote(colliders).Contains("switched off"), Texts.English.SdkNote(colliders));
            Expect.True(Texts.German.SdkNote(colliders).Contains("ausgeschaltete"), Texts.German.SdkNote(colliders));
            Expect.Equal("", Texts.English.SdkNote(Sdk("This avatar has textures bigger than 4096.")), "only looks at the outfit that is on");
            Expect.Equal("", Texts.English.SdkNote(Sdk("A check of tomorrow")), "nothing is claimed about an unknown check");
        }

        public void PhrasesDoNotHideEachOther()
        {
            var phrases = Texts.KnownSdkPhrases;
            for (int i = 0; i < phrases.Length; i++)
                for (int k = i + 1; k < phrases.Length; k++)
                    Expect.True(phrases[k].IndexOf(phrases[i], StringComparison.OrdinalIgnoreCase) < 0, $"\"{phrases[i]}\" comes before \"{phrases[k]}\" and is part of it");
        }
    }

    internal class PerformanceTests
    {
        // PC limits as the SDK has them: 70,000 triangles are Good and Poor alike.
        private static Metric Triangles(double value) => new Metric { Kind = MetricKind.Triangles, Value = value, Limits = new double[] { 32000, 70000, 70000, 70000 } };

        public void NextStepLeadsToTheBestRankThatSharesTheLimit()
        {
            Expect.Equal(PerformanceRank.Good, Triangles(82400).BetterRank, "from Very Poor");
            Expect.Equal(70000d, Triangles(82400).BetterLimit, "limit");
            Expect.Equal(PerformanceRank.Excellent, Triangles(58200).BetterRank, "from Good");
            Expect.Equal(PerformanceRank.Unknown, Triangles(20000).BetterRank, "already the best");
            Expect.Equal(PerformanceRank.Good, Triangles(70001).BetterRank, "one too many");
            Expect.Equal(PerformanceRank.Excellent, Triangles(70000).BetterRank, "exactly on the limit is still Good");
        }

        public void BarIsFullAtTheWorstLimit()
        {
            Expect.Equal(0.5, Triangles(35000).Fill, "half");
            Expect.Equal(1d, Triangles(500000).Fill, "never more than full");
            Expect.Equal(0d, new Metric().Fill, "nothing without limits");
            Expect.Equal(1d, new Metric { Value = 1 }.Fill, "anything is too much where none is allowed");
        }

        public void FiguresHaveTheirUnit()
        {
            var collision = new Metric { Kind = MetricKind.ParticleCollision, Value = 1, Limits = new double[] { 0, 0, 1, 1 } };
            Expect.Equal("On", Texts.English.Figure(collision), "a switch is not a number");
            Expect.Equal("Excellent: Off", Texts.English.NextRank(collision), "and there is no \"off or less\"");
            var bounds = new Metric { Kind = MetricKind.Bounds, Value = 5.4, Limits = new double[] { 2.5, 4, 5, 5 } };
            Expect.Equal("5,4 m", Texts.German.Figure(bounds), "metres");
            Expect.Equal("Medium: höchstens 5 m", Texts.German.NextRank(bounds), "next step");
            var later = new Metric { Kind = MetricKind.Other, SdkName = "Raycasts" };
            Expect.Equal("", Texts.English.Figure(later), "a figure that could not be read is not called 0");
            later.Value = 12;
            Expect.Equal("Raycasts 12", Texts.English.Name(later) + " " + Texts.English.Figure(later), "one that could be");
        }

        public void SaysWhatTheOverallRankComesFrom()
        {
            var report = new PerformanceReport { Rank = PerformanceRank.VeryPoor };
            report.Metrics.Add(new Metric { Kind = MetricKind.Triangles, Rank = PerformanceRank.Good });
            report.Metrics.Add(new Metric { Kind = MetricKind.Other, SdkName = "Cloth", Rank = PerformanceRank.VeryPoor });
            Expect.Equal("Cloth", string.Join(",", report.HeldBackBy.Select(Texts.English.Name)), "also what has no figure here");
            report.Rank = PerformanceRank.Excellent;
            Expect.Equal(0, report.HeldBackBy.Count, "nothing holds Excellent back");
        }
    }

    internal class OutfitStatusTests
    {
        private static StatusKind Of(Freshness freshness, bool known = true, int blocking = 0, int warnings = 0, int ownBlocking = 0, int ownWarnings = 0) =>
            WorkspaceStatus.OfOutfit(freshness, known, blocking, warnings, ownBlocking, ownWarnings).Kind;

        public void OwnFindingsCountWithoutTheSdk()
        {
            Expect.Equal(StatusKind.ActionRequired, Of(Freshness.Missing, false, ownBlocking: 1), "own blocker, SDK never asked");
            Expect.Equal(StatusKind.CheckRequired, Of(Freshness.Missing, false, ownWarnings: 1), "own warning does not replace the SDK's answer");
            Expect.Equal(StatusKind.ReviewWarnings, Of(Freshness.Fresh, ownWarnings: 1), "own warning beside a clean report");
        }

        public void NothingIsReadyWithoutACurrentAnswer()
        {
            foreach (Freshness freshness in Enum.GetValues(typeof(Freshness)))
                foreach (bool known in new[] { true, false })
                    Expect.Equal(freshness == Freshness.Fresh && known, Of(freshness, known) == StatusKind.Ready, $"{freshness}, known: {known}");
        }

        public void PauseIsNotCalledBuilding()
        {
            var facts = new StatusFacts { HasAvatar = true, HasOutfit = true, RunActive = true, Stage = UploadStage.Queued, ItemNumber = 2, ItemTotal = 5 };
            Expect.Equal(StatusKind.Pausing, WorkspaceStatus.From(facts).Kind, "waiting for the next upload");
            facts.ConfirmationPending = true;
            Expect.Equal(StatusKind.ConfirmationRequired, WorkspaceStatus.From(facts).Kind, "a question comes first");
        }

        public void EveryStageOfARunIsActivity()
        {
            foreach (UploadStage stage in Enum.GetValues(typeof(UploadStage)))
            {
                var kind = WorkspaceStatus.From(new StatusFacts { HasAvatar = true, HasOutfit = true, RunActive = true, Stage = stage, Blocking = 1, Freshness = Freshness.Fresh, ChecksKnown = true }).Kind;
                Expect.True(kind == StatusKind.Pausing || kind == StatusKind.Building || kind == StatusKind.Uploading || kind == StatusKind.WaitingForVRChat, stage + ": " + kind);
                Expect.Equal(stage == UploadStage.Waiting, kind == StatusKind.WaitingForVRChat, stage + " is an outage");
            }
        }
    }

    internal class CheckBookChangeTests
    {
        public void OnlyTheFirstEditIsNews()
        {
            var book = new CheckBook();
            Expect.True(!book.MarkEdited(), "nothing was checked yet");
            book.Store(new CheckReport { Outfit = "Dress", Known = true });
            Expect.True(book.MarkEdited(), "the report was current until now");
            Expect.True(!book.MarkEdited(), "it already was out of date");
        }

        public void ForgottenOutfitsAreUnchecked()
        {
            var book = new CheckBook();
            book.Store(new CheckReport { Outfit = "Dress", Platform = UploadPlatform.Windows });
            book.Store(new CheckReport { Outfit = "Dress", Platform = UploadPlatform.Android });
            book.Store(new CheckReport { Outfit = "Suit", Platform = UploadPlatform.Windows });
            book.Forget("Dress");
            Expect.Equal(Freshness.Missing, book.FreshnessOf("Dress", UploadPlatform.Android), "on every platform");
            Expect.Equal(Freshness.Fresh, book.FreshnessOf("Suit", UploadPlatform.Windows), "others stay");
        }
    }

    internal class SimulatedProgressTests
    {
        public async Task ReportsHowMuchWasSentAndNothingAfterACancel()
        {
            var run = UploadRun.Start(new[] { new UploadItem { outfit = "A" }, new UploadItem { outfit = "B" } }, "Avatar", 1, UploadPlatform.Windows, "", true);
            var sent = new List<float>();
            var backend = new SimulatedUploadBackend(run, UploadPlatform.Windows, SimulatedEnding.AllSucceed, (ms, t) => Task.CompletedTask, null, sent.Add);
            await new UploadRunner(run, backend, null).RunAsync(CancellationToken.None);
            Expect.Equal(14, sent.Count, "steps of two uploads");
            Expect.True(sent.Take(7).SequenceEqual(sent.Take(7).OrderBy(s => s)) && sent[6] == 1f, "rises to the end");

            sent.Clear();
            var stop = new CancellationTokenSource();
            run = UploadRun.Start(new[] { new UploadItem { outfit = "A" }, new UploadItem { outfit = "B" } }, "Avatar", 1, UploadPlatform.Windows, "", true);
            backend = new SimulatedUploadBackend(run, UploadPlatform.Windows, SimulatedEnding.AllSucceed,
                (ms, t) => { t.ThrowIfCancellationRequested(); return Task.CompletedTask; }, null, s => { sent.Add(s); if (sent.Count == 3) stop.Cancel(); });
            await new UploadRunner(run, backend, null).RunAsync(stop.Token);
            Expect.Equal(3, sent.Count, "steps after the cancel");
            Expect.Equal(2, run.Count(UploadOutcome.Cancelled), "both cancelled");
        }
    }

    internal class CutoutTests
    {
        private const int SIZE = 64, GREY = 82;

        /// <summary>A disc on Unity's preview grey, with a smooth outline like the real pictures have.</summary>
        private static byte[] Disc(Func<int, int, (int r, int g, int b)> colour, int radius = 20)
        {
            var rgba = new byte[SIZE * SIZE * 4];
            for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                {
                    double covered = Covered(x, y, radius);
                    var c = colour(x, y);
                    int i = (y * SIZE + x) * 4;
                    rgba[i]     = (byte)Math.Round(c.r * covered + GREY * (1 - covered));
                    rgba[i + 1] = (byte)Math.Round(c.g * covered + GREY * (1 - covered));
                    rgba[i + 2] = (byte)Math.Round(c.b * covered + GREY * (1 - covered));
                    rgba[i + 3] = 255;
                }
            return rgba;
        }

        private static double Covered(int x, int y, int radius)
        {
            int inside = 0;
            for (int v = 0; v < 8; v++)
                for (int u = 0; u < 8; u++)
                {
                    double dx = x + (u + 0.5) / 8 - SIZE / 2.0, dy = y + (v + 0.5) / 8 - SIZE / 2.0;
                    if (dx * dx + dy * dy < radius * radius) inside++;
                }
            return inside / 64.0;
        }

        public void OutfitStandsFreeWithASmoothOutline()
        {
            var picture = Disc((x, y) => (200, 80, 90));
            Expect.True(Cutout.ClearBackground(picture, SIZE), "has a background");
            for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                {
                    int i = (y * SIZE + x) * 4;
                    double covered = Covered(x, y, 20);
                    Expect.True(Math.Abs(picture[i + 3] / 255.0 - covered) < 0.06, $"{x},{y}: covered {covered:F2}, alpha {picture[i + 3] / 255.0:F2}");
                    if (covered > 0.1) Expect.True(picture[i] > 185, $"{x},{y}: no grey in the outline, red is {picture[i]}");
                }
        }

        public void GreyInsideTheOutfitStays()
        {
            // A white coat with a patch in exactly the background's colour.
            var picture = Disc((x, y) => Covered(x, y, 9) > 0 ? (GREY, GREY, GREY) : (230, 230, 235));
            Expect.True(Cutout.ClearBackground(picture, SIZE), "has a background");
            for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                    if (Covered(x, y, 18) == 1) Expect.Equal((byte)255, picture[(y * SIZE + x) * 4 + 3], $"{x},{y}");
        }

        public void ClothesInTheBackgroundsGreyAreLeftAlone()
        {
            // From dark to light across the outfit, so somewhere it has exactly the background's brightness.
            var picture = Disc((x, y) => { int g = 40 + 2 * (x - 12) ; return (g, g, g); });
            var before = (byte[])picture.Clone();
            Expect.True(!Cutout.ClearBackground(picture, SIZE), "refused, because it would get holes");
            Expect.True(before.SequenceEqual(picture), "unchanged");
        }

        public void OutfitMayTouchTheBorder()
        {
            var picture = Disc((x, y) => (30, 160, 220), 34);   // reaches over the four sides, not into the corners
            Expect.True(Cutout.ClearBackground(picture, SIZE), "has a background");
            Expect.Equal((byte)0, picture[3], "corner"); Expect.Equal((byte)255, picture[(SIZE / 2 * SIZE + SIZE / 2) * 4 + 3], "middle");
        }

        public void BackgroundBehindANarrowGapGoesToo()
        {
            // A bent arm: behind a gap of two by two pixels, the background goes on.
            var picture = Disc((x, y) => (200, 80, 90), 26);
            for (int y = 0; y < SIZE; y++)
                for (int x = 0; x < SIZE; x++)
                    if (Covered(x, y, 24) > 0 || x > SIZE / 2 && (y == SIZE / 2 || y == SIZE / 2 - 1))
                        for (int c = 0; c < 3; c++) picture[(y * SIZE + x) * 4 + c] = GREY;
            Expect.True(Cutout.ClearBackground(picture, SIZE), "has a background");
            Expect.Equal((byte)0, picture[(SIZE / 2 * SIZE + SIZE / 2) * 4 + 3], "behind the gap");
            Expect.Equal((byte)255, picture[(SIZE / 2 * SIZE + SIZE / 2 - 25) * 4 + 3], "the arm itself");
        }

        public void NoPictureBreaksIt()
        {
            var random = new Random(7);
            int cut = 0;
            for (int n = 0; n < 400; n++)
            {
                // Strokes in all directions leave gaps, pockets and specks, like straps, hair and lace do.
                var picture = Disc((x, y) => (GREY, GREY, GREY), 0);
                for (int stroke = random.Next(1, 14); stroke > 0; stroke--)
                {
                    double x = random.Next(4, SIZE - 4), y = random.Next(4, SIZE - 4), angle = random.NextDouble() * 7, width = random.NextDouble() * 3;
                    var colour = new[] { (byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256) };
                    for (int step = random.Next(4, 60); step > 0; step--, x += Math.Cos(angle), y += Math.Sin(angle), angle += 0.1)
                        for (int v = (int)(y - width); v <= y + width; v++)
                            for (int u = (int)(x - width); u <= x + width; u++)
                                if (u > 1 && v > 1 && u < SIZE - 2 && v < SIZE - 2) colour.CopyTo(picture, (v * SIZE + u) * 4);
                }
                var before = (byte[])picture.Clone();
                if (Cutout.ClearBackground(picture, SIZE)) { cut++; Expect.Equal((byte)0, picture[3], "corner of picture " + n); }
                else Expect.True(before.SequenceEqual(picture), "refused, so unchanged: picture " + n);
            }
            Expect.True(cut > 200, "most of them have a clear background, but only " + cut + " were cut out");
        }

        public void PictureWithoutAPlainBackgroundStaysAsItIs()
        {
            var picture = Disc((x, y) => (200, 80, 90));
            picture[(SIZE - 1) * 4] = 200;
            var before = (byte[])picture.Clone();
            Expect.True(!Cutout.ClearBackground(picture, SIZE), "refused");
            Expect.True(before.SequenceEqual(picture), "unchanged");
            Expect.True(!Cutout.ClearBackground(new byte[4], 1), "too small");
        }
    }
}
