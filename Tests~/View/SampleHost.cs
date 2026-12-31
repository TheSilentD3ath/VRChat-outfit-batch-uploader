// ============================================================
//  Invented outfits and a host for them
//
//  Plays the part of OutfitStudioHost.cs for the views: the same
//  answers to the same wishes, on invented outfits. Checks take a
//  moment, corrections really remove their problem, and uploads run
//  through the real UploadRunner with the simulated backend.
// ============================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools.Preview
{
    internal sealed class Sample
    {
        public string Name, Variant, Base, Id = "", Art, Tint = "#8FB8DE", FaceEmo = "";
        public bool Queued, Active, Effects;   // Effects: particles that collide, and a scarf that swings far out
        public List<UploadPlatform> Platforms = new List<UploadPlatform> { UploadPlatform.Windows };
        public HashSet<string> Items = new HashSet<string> { "Glasses", "Headphones" };
        public List<string> Problems = new List<string>();   // keys into SampleHost.Finding
        public int Triangles = 58200, Blendshapes;
        public double Memory = 61.4;
        public List<(UploadPlatform, DateTime)> Uploads = new List<(UploadPlatform, DateTime)>();
    }

    internal sealed class SampleHost : IStudioActions
    {
        public readonly Panel Panel = new Panel();
        public readonly List<string> Log = new List<string>();
        public StudioView View;
        public StudioUi Ui = new StudioUi();
        public Texts T = Texts.English;
        public bool Dark = true, Still, HasFolder = true, SdkMissing;
        public UploadPlatform Platform = UploadPlatform.Windows;
        public List<string> Avatars = new List<string> { "Aoi" };
        public string Avatar = "Aoi", Notice = "";
        public Tone NoticeTone;
        public List<Sample> Outfits = new List<Sample>();
        public List<string> AllItems = new List<string> { "Glasses", "Headphones", "Backpack" };
        public List<string> AvatarProblems = new List<string>();
        public readonly CheckBook Checks = new CheckBook();
        public UploadRun Run;
        public bool QuestionInPanel;
        public string Checking = "";
        public int CheckNumber, CheckTotal, Speed = 1;
        public List<MenuChoice> Menu;
        private float _sent = -1;
        private CancellationTokenSource _stop;

        public void Build()
        {
            View?.RemoveFromHierarchy();
            View = new StudioView(this, Ui, T);
            Panel.Root.Add(View);
            Refresh();
        }

        public void Refresh() => View?.Refresh(Describe());
        public bool Busy => Run != null && Run.active || Checking.Length > 0;
        private Sample Find(string name) => Outfits.First(o => o.Name == name);

        private StudioState Describe() => new StudioState
        {
            Texts = T, Dark = Dark, ReduceMotion = Still, Avatars = Avatars.Select((a, i) => (i + 1, a)).ToList(),
            AvatarId = Avatars.IndexOf(Avatar) + 1, Avatar = Avatar, HasFolder = HasFolder, Platform = Platform,
            Outfits = Outfits.Select(Describe).ToList(), AvatarChecks = AvatarProblems.Select(Finding).ToList(), Run = Run,
            Progress = Run?.InProgress?.stage == UploadStage.Uploading ? _sent : -1, Checking = Checking, CheckNumber = CheckNumber,
            CheckTotal = CheckTotal, QuestionInPanel = QuestionInPanel, Busy = Busy, Notice = Notice, NoticeTone = NoticeTone
        };

        private StudioOutfit Describe(Sample o)
        {
            var uploads = Run == null ? new List<UploadItem>() : Run.items.Where(i => i.outfit == o.Name).ToList();
            var parent = o.Base != null ? Outfits.FirstOrDefault(x => x.Name == o.Base) : null;
            var platforms = parent?.Platforms ?? o.Platforms;
            return new StudioOutfit
            {
                Name = o.Name, VariantName = o.Variant, BaseName = o.Base, Queued = o.Queued, ActiveInScene = o.Active, BlueprintId = o.Id,
                Platforms = platforms.ToList(), Freshness = Checks.FreshnessOf(o.Name, Platform), Sdk = Checks.Find(o.Name, Platform), Own = Own(o, platforms),
                Upload = uploads.FirstOrDefault(i => Run.active && i == Run.InProgress) ?? uploads.FirstOrDefault(i => !i.IsDone)
                      ?? uploads.FirstOrDefault(i => i.outcome != UploadOutcome.Confirmed) ?? uploads.FirstOrDefault(),
                Items = AllItems.Select(i => new StudioItem { Name = i, Included = o.Items.Contains(i), ByDefault = i != "Backpack" }).ToList(),
                Blendshapes = o.Blendshapes, FaceEmo = o.FaceEmo,
                LastUploads = o.Uploads.Select(u => (u.Item1, T.Ago(DateTime.Now - u.Item2))).ToList(),
                MemorySplit = T.MemorySplit("31.2 MiB", T.Number(o.Memory - 31.2 - 4.1) + " MiB", "4.1 MiB")
            };
        }

        private List<CheckResult> Own(Sample o, List<UploadPlatform> platforms)
        {
            CheckResult R(CheckSeverity s, string title, string text) => new CheckResult { Source = CheckSource.Tool, Severity = s, Title = title, Text = text };
            var list = new List<CheckResult>();
            var same = Outfits.Where(x => x != o && x.Id.Length > 0 && x.Id == o.Id).Select(x => x.Name).ToList();
            list.Add(o.Id.Length == 0 ? R(CheckSeverity.Info, T.CheckBlueprintId, T.IdMissing)
                : same.Count > 0 ? R(CheckSeverity.Blocking, T.CheckBlueprintId, T.IdShared(string.Join(", ", same)))
                : R(CheckSeverity.Ok, T.CheckBlueprintId, T.IdValid));
            if (Outfits.Count(x => x.Name == o.Name) > 1) list.Add(R(CheckSeverity.Blocking, T.CheckName, T.NameShared));
            list.Add(platforms.Count == 0 ? R(CheckSeverity.Warning, T.CheckPlatforms, T.NoPlatform(Platform)) : R(CheckSeverity.Ok, T.CheckPlatforms, string.Join(", ", platforms)));
            list.Add(R(CheckSeverity.Ok, T.CheckContacts, T.ContactsFine(12, 18, 256)));
            foreach (string p in o.Problems.Where(p => p.StartsWith("own-"))) list.Add(Finding(p));
            return list;
        }

        // ---- What can be wrong ------------------------------------------------------------------

        private CheckResult Finding(string key)
        {
            void Select() => Log.Add("select " + key);
            switch (key)
            {
                case "mips": return new CheckResult { Severity = CheckSeverity.Warning, ObjectName = "Coastal hoodie", Select = Select, Fix = () => Log.Add("fix"),
                    Text = "This avatar has mipmapped textures without 'Streaming Mip Maps' enabled. This will increase the avatar's memory usage and may cause long load times." };
                case "size": return new CheckResult { Severity = CheckSeverity.Warning, ObjectName = "Hoodie_BaseColor", Select = Select, Fix = () => Log.Add("fix"),
                    Text = "This avatar has textures bigger than 4096. Please reduce them to save memory for users." };
                case "parameters": return new CheckResult { Severity = CheckSeverity.Blocking, ObjectName = "Aoi_Parameters", Select = Select,
                    Text = "VRCExpressionParameters has too many parameters defined. Memory used: 272/256" };
                case "colliders": return new CheckResult { Severity = CheckSeverity.Blocking, ObjectName = "Aoi", Select = Select,
                    Text = "This avatar contains a total of 6 global PhysBone colliders, but the maximum number allowed per avatar is 4. Reduce the global collider count by switching Global Collision to False." };
                case "layers": return new CheckResult { Severity = CheckSeverity.Blocking, ObjectName = "Aoi", Select = Select, Fix = () => Log.Add("fix"),
                    Text = "This avatar has multiple playable layers of the same type. Only one of each is allowed." };
                case "unknown-sdk": return new CheckResult { Severity = CheckSeverity.Blocking, ObjectName = "", Fix = () => Log.Add("fix"),
                    Text = "A brand new check from a later SDK that this tool has never heard of, with a rather long explanation that has to wrap over several lines in a narrow panel." };
                case "defaults": return new CheckResult { Severity = CheckSeverity.Info, Text = "This avatar has a mixture of Write Defaults on and off." };
                case "own-lights": return new CheckResult { Source = CheckSource.Tool, Severity = CheckSeverity.Warning, Title = T.CheckLights, Text = T.LightsFound(2), ObjectName = "Lamp", Select = Select };
                case "own-shaders": return new CheckResult { Source = CheckSource.Tool, Severity = CheckSeverity.Blocking, Title = T.CheckMobileShaders,
                    Text = T.MobileShadersWrong(3, "Hoodie (lilToon), Skirt (lilToon), Hair (Poiyomi/Poiyomi Toon)"), ObjectName = "Hoodie", Select = Select };
                case "leftover": return new CheckResult { Source = CheckSource.Tool, Severity = CheckSeverity.Warning, Title = "FaceEmo", Text = T.FaceEmoLeftover, ObjectName = "FaceEmoPrefab", Select = Select };
                default: throw new ArgumentException(key);
            }
        }

        public CheckReport Report(Sample o, int minutesAgo = 0)
        {
            var report = new CheckReport { Outfit = o.Name, Platform = Platform, CheckedAt = DateTime.Now.AddMinutes(-minutesAgo), Known = !SdkMissing,
                Obstacle = SdkMissing ? CheckObstacle.NoBuilder : CheckObstacle.None };
            if (SdkMissing) return report;
            report.Results = o.Problems.Where(p => !p.StartsWith("own-")).Select(Finding).ToList();
            report.Performance = Figures(o);
            return report;
        }

        private static PerformanceReport Figures(Sample o)
        {
            Metric M(MetricKind kind, double value, params double[] limits)   // the highest value for each rank down to Poor
            {
                int rank = Array.FindIndex(limits, l => value <= l);
                return new Metric { Kind = kind, Value = value, Limits = limits, Rank = PerformanceRank.Excellent + (rank < 0 ? limits.Length : rank) };
            }
            var list = new List<Metric>
            {
                M(MetricKind.Triangles, o.Triangles, 32000, 70000, 70000, 70000), M(MetricKind.TextureMemory, o.Memory, 40, 75, 110, 150),
                M(MetricKind.MaterialSlots, 12, 4, 8, 16, 32), M(MetricKind.SkinnedMeshes, 5, 1, 2, 8, 16), M(MetricKind.Meshes, 3, 4, 8, 16, 24),
                M(MetricKind.Bones, 214, 75, 150, 256, 400), M(MetricKind.PhysBones, 9, 4, 8, 16, 32), M(MetricKind.PhysBoneTransforms, 88, 16, 64, 128, 256),
                M(MetricKind.PhysBoneColliders, 6, 4, 8, 16, 32), M(MetricKind.PhysBoneChecks, 122, 32, 128, 256, 512), M(MetricKind.Contacts, 12, 8, 16, 24, 32),
                M(MetricKind.Constraints, 14, 100, 250, 300, 350), M(MetricKind.Animators, 1, 1, 4, 16, 32), M(MetricKind.Lights, 0, 0, 0, 0, 1),
                M(MetricKind.ParticleSystems, o.Effects ? 3 : 0, 0, 4, 8, 16), M(MetricKind.AudioSources, 0, 1, 4, 8, 8),
                M(MetricKind.Particles, o.Effects ? 1200 : 0, 0, 300, 1000, 2500), M(MetricKind.ParticleTriangles, o.Effects ? 12480 : 0, 0, 1000, 2000, 5000),
                M(MetricKind.ParticleTrails, 0, 0, 0, 1, 1), M(MetricKind.ParticleCollision, o.Effects ? 1 : 0, 0, 0, 1, 1),
                M(MetricKind.Rigidbodies, o.Effects ? 3 : 0, 0, 1, 8, 8), M(MetricKind.Bounds, o.Effects ? 5.4 : 2.1, 2.5, 4, 5, 5)
            };
            return new PerformanceReport { Rank = list.Max(m => m.Rank), Metrics = list };
        }

        public void CheckedAlready(params string[] names) { foreach (string name in names) Checks.Store(Report(Find(name), 3)); }

        // ---- IStudioActions ---------------------------------------------------------------------

        void IStudioActions.ShowMenu(Rect below, List<MenuChoice> choices) { Menu = choices; Log.Add("menu " + string.Join(" / ", choices.Select(c => (c.Checked ? "✓" : "") + (c.Text ?? "—") + (c.Text != null && c.Action == null ? "(off)" : "")))); }
        void IStudioActions.SelectAvatar(int id) { Avatar = Avatars[id - 1]; Checks.Clear(); Refresh(); }
        void IStudioActions.Rescan() => Log.Add("rescan");
        void IStudioActions.SwitchPlatform(UploadPlatform platform) { Platform = platform; Refresh(); }
        void IStudioActions.CreateFolder() { HasFolder = true; Refresh(); }
        void IStudioActions.ShowFolder() => Log.Add("show folder");

        void IStudioActions.SetQueued(List<string> outfits, bool queued)
        {
            foreach (var o in Outfits.Where(o => outfits.Contains(o.Name))) o.Queued = queued;
            Refresh();
        }

        Texture2D IStudioActions.Preview(string outfit, out bool cutOut)
        {
            cutOut = true;
            var o = Find(outfit);
            o = o.Base != null ? Find(o.Base) : o;   // a variant is the same object
            return o.Art == null ? null : new Texture2D { Url = Pictures.Of(o.Art, o.Tint) };
        }

        async void IStudioActions.Check(List<string> outfits) { if (!Busy) await CheckAsync(outfits); }

        private async Task CheckAsync(List<string> outfits)
        {
            _stop = new CancellationTokenSource();
            CheckTotal = outfits.Count;
            for (int i = 0; i < outfits.Count && !_stop.IsCancellationRequested; i++)
            {
                CheckNumber = i + 1;
                Checking = outfits[i];
                Refresh();
                await Task.Delay(400 / Speed);
                Checks.Store(Report(Find(outfits[i])));
                if (outfits.Count == 1) foreach (var o in Outfits) o.Active = o.Name == outfits[0];
            }
            Checking = "";
            Refresh();
        }

        void IStudioActions.Show(CheckResult result) => result.Select();

        async void IStudioActions.Fix(string outfit, CheckResult result)
        {
            result.Fix();
            var o = Find(outfit);
            o.Problems.RemoveAll(p => !p.StartsWith("own-") && Finding(p).Key == result.Key);
            Checks.MarkEdited();
            await CheckAsync(new List<string> { outfit });
            Notice = T.FixDone;
            NoticeTone = Tone.Success;
            Refresh();
        }

        void IStudioActions.SwitchSceneTo(string outfit) { foreach (var o in Outfits) o.Active = o.Name == outfit; Refresh(); }
        void IStudioActions.ShowInHierarchy(string outfit) => Log.Add("hierarchy " + outfit);
        void IStudioActions.SetBlueprintId(string outfit, string id) { Find(outfit).Id = id; Checks.MarkEdited(outfit); Refresh(); }

        void IStudioActions.SetPlatform(string outfit, UploadPlatform platform, bool on)
        {
            var o = Find(outfit);
            o.Platforms.Remove(platform);
            if (on) o.Platforms.Add(platform);
            Refresh();
        }

        void IStudioActions.SetItem(string outfit, string item, bool included)
        {
            var o = Find(outfit);
            if (included) o.Items.Add(item); else o.Items.Remove(item);
            Checks.MarkEdited(outfit);
            Refresh();
        }

        string IStudioActions.VariantNameProblem(string outfit, string name) =>
            Outfits.Any(o => o.Base == outfit && o.Variant == name) ? T.VariantNameTaken(outfit + " (" + name + ")") : null;

        void IStudioActions.AddVariant(string outfit, string name)
        {
            int after = Outfits.FindLastIndex(o => o.Name == outfit || o.Base == outfit);
            Outfits.Insert(after + 1, new Sample { Name = outfit + " (" + name + ")", Variant = name, Base = outfit });
            Ui.selected = outfit + " (" + name + ")";
            Ui.tab = StudioTab.Details;
            Ui.detailOpen = true;
            Refresh();
        }

        void IStudioActions.RemoveVariant(string outfit)
        {
            var o = Find(outfit);
            Outfits.Remove(o);
            if (Ui.selected == outfit) Ui.selected = o.Base;
            Refresh();
        }

        async void IStudioActions.Simulate(List<UploadItem> again, SimulatedEnding ending)
        {
            if (Busy) return;
            var uploads = again ?? UploadPlanner.Plan(Outfits.Where(o => o.Queued).Select(o =>
            {
                var p = o.Base != null ? Find(o.Base).Platforms : o.Platforms;
                return new PlannedOutfit { Name = o.Name, BlueprintId = o.Id, Windows = p.Contains(UploadPlatform.Windows), Android = p.Contains(UploadPlatform.Android), IOS = p.Contains(UploadPlatform.iOS) };
            }), Platform);
            var run = Run = UploadRun.Start(uploads, Avatar, 1, Platform, "3.0", simulated: true);
            _stop = new CancellationTokenSource();
            Refresh();
            var backend = new SimulatedUploadBackend(run, run.startedOn, ending, (ms, token) => Task.Delay(ms / Speed, token), sent: p => { _sent = p; View.RefreshProgress(p); });
            var runner = new UploadRunner(run, backend, () => { if (run.InProgress?.stage != UploadStage.Uploading) _sent = -1; Refresh(); });
            while (await runner.RunAsync(_stop.Token) == RunEnd.WaitingForPlatform) { }
            run.active = false;
            _sent = -1;
            Refresh();
        }

        void IStudioActions.Cancel() => _stop?.Cancel();
        void IStudioActions.DismissResults() { Run = null; Refresh(); }
        void IStudioActions.DismissNotice() { Notice = ""; Refresh(); }
        void IStudioActions.SetLanguage(UiLanguage language) { T = Texts.For(language); Build(); }
        void IStudioActions.SetReduceMotion(bool on) { Still = on; Refresh(); }
        void IStudioActions.DryRun() => Log.Add("dry run");
        void IStudioActions.OpenLog() => Log.Add("log");
        void IStudioActions.OpenSdkPanel() => Log.Add("sdk panel");
        void IStudioActions.OpenClassicView(string outfit) => Log.Add("classic view " + outfit);
        VisualElement IStudioActions.CreateDefaultsPage() => Kit.Text("(In Unity: the settings for new outfits, drawn by the classic view)", "para");
    }

    /// <summary>Drawn garments in the size of Unity's previews. Real pictures are renderings of the prefabs.</summary>
    internal static class Pictures
    {
        public static string Of(string kind, string tint)
        {
            string dark = "#00000055", body = kind == "dress"
                ? "<path d='M48 26 L80 26 L84 58 L104 112 L24 112 L44 58 Z' fill='{0}'/><path d='M44 58 L84 58 L86 64 L42 64 Z' fill='{1}'/>"
                : kind == "jacket"
                ? "<path d='M44 32 L84 32 L112 88 L98 94 L86 66 L86 104 L42 104 L42 66 L30 94 L16 88 Z' fill='{0}'/><path d='M50 32 L64 52 L78 32 L84 32 L64 62 L44 32 Z' fill='{1}'/><path d='M63 60 L65 60 L65 104 L63 104 Z' fill='{1}'/>"
                : "<path d='M46 34 C46 14 82 14 82 34 L112 88 L98 94 L86 66 L86 104 L42 104 L42 66 L30 94 L16 88 Z' fill='{0}'/><path d='M52 34 C52 22 76 22 76 34 L64 48 Z' fill='{1}'/><path d='M50 78 L78 78 L82 92 L46 92 Z' fill='{1}'/>";
            string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='128' height='128' viewBox='0 0 128 128'>" + string.Format(body, tint, dark) + "</svg>";
            return "data:image/svg+xml," + Uri.EscapeDataString(svg);
        }
    }

    internal static class Scenes
    {
        private static string Id(int n) => $"avtr_{n:x8}-0000-4000-8000-{n:x12}";

        public static SampleHost Make(string scene)
        {
            var p = new SampleHost();
            var now = DateTime.Now;
            void Six(bool pictures)
            {
                p.Outfits.AddRange(new[]
                {
                    new Sample { Name = "Coastal hoodie", Id = Id(1), Queued = true, Active = true, Art = "hoodie", Tint = "#8FB8DE", Problems = { "size", "defaults" }, Uploads = { (UploadPlatform.Windows, now.AddDays(-2)) }, Blendshapes = 3, FaceEmo = "FaceEmo Hoodie" },
                    new Sample { Name = "Coastal hoodie (Winter)", Variant = "Winter", Base = "Coastal hoodie", Id = Id(2), Items = { "Backpack" }, Problems = { "size" } },
                    new Sample { Name = "Coastal hoodie (Beach)", Variant = "Beach", Base = "Coastal hoodie", Id = Id(3) },
                    new Sample { Name = "Cherry jacket", Queued = true, Art = "jacket", Tint = "#E3A8C6" },
                    new Sample { Name = "Midnight zip", Id = Id(5), Art = "hoodie", Tint = "#8E9CC4" },
                    new Sample { Name = "Mint cardigan", Id = Id(6), Art = "jacket", Tint = "#93CDB9", Platforms = { UploadPlatform.Android } },
                    new Sample { Name = "Mint cardigan (Rain)", Variant = "Rain", Base = "Mint cardigan", Id = Id(7) },
                    new Sample { Name = "Mint cardigan (Bare)", Variant = "Bare", Base = "Mint cardigan", Id = Id(8) },
                    new Sample { Name = "Sandstone", Id = Id(9), Art = "hoodie", Tint = "#D9B48F" },
                    new Sample { Name = "Lavender club", Id = Id(10), Art = "dress", Tint = "#B9A6E0" }
                });
                if (!pictures) foreach (var o in p.Outfits) o.Art = null;
                foreach (var o in p.Outfits) p.CheckedAlready(o.Name);
                p.Ui.selected = "Coastal hoodie (Winter)";
            }

            switch (scene)
            {
                case "concept": Six(true); break;
                case "no-pictures": Six(false); break;
                case "ready":
                    Six(true);
                    foreach (var o in p.Outfits) { o.Problems.Clear(); p.CheckedAlready(o.Name); }
                    p.Ui.tab = StudioTab.Performance;
                    break;
                case "unchecked":
                    Six(true);
                    p.Checks.Clear();
                    break;
                case "blocked":
                    Six(true);
                    p.Outfits[0].Problems = new List<string> { "layers", "parameters", "unknown-sdk", "mips", "own-lights", "own-shaders" };
                    p.AvatarProblems.Add("leftover");
                    p.CheckedAlready("Coastal hoodie");
                    p.Ui.selected = "Coastal hoodie";
                    break;
                case "colliders":
                    Six(true);
                    foreach (var o in p.Outfits) { o.Problems = new List<string> { "colliders" }; p.CheckedAlready(o.Name); }
                    break;
                case "unknown":
                    Six(true);
                    p.Checks.Clear();
                    p.SdkMissing = true;
                    p.CheckedAlready("Coastal hoodie");
                    p.Ui.selected = "Coastal hoodie";
                    break;
                case "stale":
                    Six(true);
                    p.Checks.MarkEdited();
                    p.Ui.selected = "Coastal hoodie";
                    break;
                case "heavy":
                    Six(true);
                    p.Outfits[0].Effects = true;
                    p.Outfits[0].Triangles = 82400;
                    p.Outfits[0].Memory = 168;
                    p.CheckedAlready("Coastal hoodie");
                    p.Ui.selected = "Coastal hoodie";
                    p.Ui.tab = StudioTab.Performance;
                    break;
                case "many":
                    string[] first = { "Coastal", "Cherry", "Midnight", "Mint", "Sandstone", "Lavender", "Ember", "Frost" }, second = { "hoodie", "jacket", "dress", "set", "coat" };
                    for (int i = 0; i < 40; i++)
                        p.Outfits.Add(new Sample { Name = first[i % 8] + " " + second[i / 8], Id = i % 7 == 3 ? "" : Id(100 + i), Queued = i % 3 == 0, Active = i == 0,
                            Art = i % 5 == 4 ? null : i % 3 == 0 ? "hoodie" : i % 3 == 1 ? "jacket" : "dress", Tint = new[] { "#8FB8DE", "#E3A8C6", "#8E9CC4", "#93CDB9", "#D9B48F", "#B9A6E0" }[i % 6],
                            Problems = i % 9 == 2 ? new List<string> { "size" } : i % 13 == 5 ? new List<string> { "layers" } : new List<string>() });
                    p.CheckedAlready(p.Outfits.Where((o, i) => i % 4 != 1).Select(o => o.Name).ToArray());
                    p.Ui.selected = "Coastal hoodie";
                    break;
                case "long":
                    p.Avatars = new List<string> { "Aoi_Kipfel_FT_PhysBones_v2.3_(Quest optimised) final FINAL" };
                    p.Avatar = p.Avatars[0];
                    p.Outfits.AddRange(new[]
                    {
                        new Sample { Name = "[SHOP NAME] Ultra Oversized Winter Hoodie with Fluffy Collar & Belt (Kipfel ver.) v1.2.4", Id = Id(1), Queued = true, Active = true, Problems = { "mips", "layers" } },
                        new Sample { Name = "[SHOP NAME] Ultra Oversized Winter Hoodie with Fluffy Collar & Belt (Kipfel ver.) v1.2.4 (Evening with the very long glittering scarf)", Variant = "Evening with the very long glittering scarf",
                            Base = "[SHOP NAME] Ultra Oversized Winter Hoodie with Fluffy Collar & Belt (Kipfel ver.) v1.2.4" },
                        new Sample { Name = "Donaudampfschifffahrtsgesellschaftskapitänsuniform", Queued = true },
                        new Sample { Name = "さくらセーラー服_桜ver", Id = Id(3), Queued = true },
                        new Sample { Name = "<b>Bold</b> <color=red>name</color>", Id = Id(4) }
                    });
                    p.AllItems = new List<string> { "Glasses", "Headphones with the extraordinarily long descriptive name (left and right)", "Backpack" };
                    p.CheckedAlready(p.Outfits[0].Name);
                    p.Ui.selected = p.Outfits[0].Name;
                    break;
                case "variants":
                    p.Outfits.Add(new Sample { Name = "Coastal hoodie", Id = Id(1), Queued = true, Active = true, Art = "hoodie" });
                    foreach (string v in "Winter,Beach,Rain,Autumn leaves,Evening,Sport,Gym with headphones,Bare,Office,Festival,Halloween,Christmas with lights,Spring,Night,Formal,Casual Friday".Split(','))
                        p.Outfits.Add(new Sample { Name = $"Coastal hoodie ({v})", Variant = v, Base = "Coastal hoodie", Id = Id(10 + p.Outfits.Count), Problems = v.Length % 4 == 0 ? new List<string> { "size" } : new List<string>() });
                    p.CheckedAlready(p.Outfits.Select(o => o.Name).ToArray());
                    p.Ui.selected = "Coastal hoodie (Sport)";
                    break;
                case "one": p.Outfits.Add(new Sample { Name = "Casual", Id = Id(1), Active = true }); break;
                case "same-name":
                    p.Outfits.Add(new Sample { Name = "Casual", Id = Id(1), Active = true });
                    p.Outfits.Add(new Sample { Name = "Casual", Id = Id(2) });
                    p.Outfits.Add(new Sample { Name = "Other", Id = Id(3) });
                    break;
                case "no-avatar": p.Avatar = ""; p.Avatars.Clear(); break;
                case "pick-avatar": p.Avatar = ""; p.Avatars = new List<string> { "Aoi", "Aoi Quest", "Miko" }; break;
                case "no-folder": p.HasFolder = false; break;
                case "no-outfits": break;
                default: throw new ArgumentException("No scene " + scene);
            }
            return p;
        }
    }
}
