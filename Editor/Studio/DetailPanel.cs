// ============================================================
//  VRC Outfit Batch Uploader — the selected outfit
//
//  Validation: what the SDK says, what this tool found, and what
//  can be done about it. Performance: the SDK's figures and what
//  holds the rank back. Details: its settings, with what a variant
//  takes over from its outfit.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal sealed class DetailPanel : VisualElement
    {
        private const float ROOM = 180;   // that a problem and what can be done about it need below the tabs
        private readonly StudioView _view;
        private readonly Button _back;
        private readonly Label _title = Kit.Text("", "side__title");
        private readonly Label _avatar = Kit.Text("", "side__avatar");
        private readonly Label _slash = Kit.Text("/", "side__slash");
        private readonly Label _variant = Kit.Text("", "side__variant");
        private readonly Tick _queued;
        private readonly Live _members = new Live("members");
        private readonly VisualElement _top;   // name, variants and tabs
        private readonly Dictionary<StudioTab, Button> _tabs = new Dictionary<StudioTab, Button>();
        private readonly ScrollView _scroll = new ScrollView(ScrollViewMode.Vertical) { mouseWheelScrollSize = 48 };
        private readonly Live _content = new Live("side__content");
        private string _showing = "";     // outfit and tab, to start a new page at its top
        private string _confirming = "";  // the correction that is being explained before it runs
        private bool _notesOpen;

        private Texts T => _view.T;
        private StudioState S => _view.State;
        private IStudioActions Do => _view.Do;

        public DetailPanel(StudioView view)
        {
            _view = view;
            this.Class("side");
            _back = Kit.Press("", "btn btn--quiet side__back", view.BackToList, Glyph.Left).Named("back");
            _queued = new Tick(T.InBatch, ToggleQueued).Named("queued");
            var tabs = Kit.Box("tabs", Tab(StudioTab.Checks, T.TabChecks), Tab(StudioTab.Performance, T.TabPerformance), Tab(StudioTab.Details, T.TabDetails));

            _scroll.Add(_content);
            _scroll.verticalScroller.valueChanged += v => _view.Ui.detailScroll = _scroll.scrollOffset;
            _top = Kit.Box("side__top",
                Kit.Box("side__head", _title,
                    Kit.Box("side__line", Kit.Box("side__crumbs", _avatar, _slash, _variant), _queued)),
                _members, tabs);
            this.With(_back, _top, _scroll);
            RegisterCallback<GeometryChangedEvent>(e => MakeRoom());
            _top.RegisterCallback<GeometryChangedEvent>(e => MakeRoom());
        }

        /// <summary>In a low window, or with many variants, the upper part scrolls along instead of leaving no
        /// room for the rest. It is as high in one place as in the other, so this settles at once.</summary>
        private void MakeRoom()
        {
            float height = layout.height, top = _top.layout.height, back = _back.layout.height > 0 ? _back.layout.yMax : 0;
            if (!(height > 0 && top > 0)) return;   // not shown, or not laid out yet
            bool along = height - back - top < ROOM;
            if (along == (_top.parent != this)) return;
            _top.KeepRing(() =>
            {
                if (along) _scroll.Insert(0, _top);
                else       Insert(1, _top);
            });
        }

        private Button Tab(StudioTab tab, string text) => _tabs[tab] = Kit.Press(text, "tabs__tab", () =>
        {
            _view.Ui.tab = tab;
            _view.Render();
        }).Named("tab-" + tab);

        public void FocusTab() => _tabs[_view.Ui.tab].Focus();

        private void ToggleQueued()
        {
            var o = _view.Selected;
            Do.SetQueued(new List<string> { o.Name }, !o.Queued);
        }

        public void Render()
        {
            var o = _view.Selected;
            var tab = _view.Ui.tab;
            string page = o.Name + "|" + tab;
            bool firstPage = _showing.Length == 0, turned = page != _showing;
            if (turned) { _confirming = ""; _notesOpen = false; }
            _showing = page;

            _back.SetText(T.Back(_view.Ui.reviewing ? T.ReviewBatch : _view.Ui.page == StudioPage.New ? T.PageNew : T.PageOutfits));
            _title.text = o.Group;
            _avatar.text = _avatar.tooltip = S.Avatar;
            _avatar.EnableInClassList("is-alone", !o.IsVariant);
            _slash.Show(o.IsVariant);
            _variant.text = o.VariantName ?? "";
            _queued.Set(o.Queued).SetEnabled(!S.Busy);
            _members.Show(Members(o));
            foreach (var t in _tabs) t.Value.EnableInClassList("is-on", t.Key == tab);

            _content.Show(tab == StudioTab.Checks ? Checks(o) : tab == StudioTab.Performance ? Performance(o) : Details(o), S.Checking == o.Name);
            if (!turned) return;
            // The first page after a script reload continues where it was, every other one starts at the top.
            var offset = firstPage ? _view.Ui.detailScroll : default;
            _scroll.scrollOffset = offset;
            schedule.Execute(() => _scroll.scrollOffset = offset);
        }

        /// <summary>The outfit and its variants, to move between them.</summary>
        private VisualElement Members(StudioOutfit o)
        {
            var all = _view.Listed.Where(x => x == o || x.Group == o.Group && x.Name != o.Name).ToList();   // two objects can have the same name
            if (all.Count < 2) return null;
            return Kit.Box("members__row", all.Select(x =>
            {
                var (glyph, text, tone) = Kit.Standing(x, S);
                string variant = x.VariantName ?? T.Original;
                return (VisualElement)Kit.Press(variant, "chip " + Kit.ToneClass(tone) + (x == o ? " is-on" : ""),
                    () => _view.Select(x.Name, true), glyph).Named("member-" + x.Name).Tip(variant + "\n" + text);
            }).ToArray());
        }

        // ---- Validation -------------------------------------------------------------------------

        private VisualElement Checks(StudioOutfit o)
        {
            var box = Kit.Box("page");
            string platform = T.Platform(S.Platform);
            bool running = S.Checking == o.Name;
            bool known = o.Sdk != null && o.Sdk.Known;

            box.Add(Kit.Box("section__head", Kit.Text(T.SdkChecks, "section__title"),
                o.Freshness == Freshness.Fresh && known && !running ? CheckButton(o, T.Recheck, "btn btn--link") : null));

            if (running)
                box.Add(Kit.Block(Tone.Action, Glyph.Search, T.Running, ""));
            else if (o.Freshness == Freshness.Missing)
                box.Add(Kit.Block(Tone.Neutral, Glyph.Unchecked, T.NeverChecked(platform), T.CheckExplained(platform), CheckButton(o, T.Check, "btn")));
            else if (!known)
                box.Add(Kit.Block(Tone.Warning, Glyph.Unclear, T.Unknown, T.UnknownText + "\n" + T.WhyUnknown(o.Sdk), CheckButton(o, T.Recheck, "btn")));
            else if (o.Freshness == Freshness.Stale)
                box.Add(Kit.Block(Tone.Neutral, Glyph.OutOfDate, T.OutOfDateTitle, T.OutOfDate(T.Time(o.Sdk.CheckedAt)), CheckButton(o, T.Recheck, "btn")));

            if (known && !running)
            {
                var issues = o.Sdk.Results.Where(r => r.Severity >= CheckSeverity.Warning).OrderByDescending(r => r.Severity).ToList();
                if (issues.Count == 0 && o.Freshness == Freshness.Fresh)
                    box.Add(Kit.Block(Tone.Success, Glyph.Check, T.NoProblems, T.CheckedAt(platform, T.Time(o.Sdk.CheckedAt))));
                foreach (var issue in issues) box.Add(Issue(o, issue).Class(o.Freshness == Freshness.Stale ? "is-old" : ""));
                box.Add(Notes(o.Sdk.Results.Where(r => r.Severity == CheckSeverity.Info && r.Title != CheckResult.PERFORMANCE).ToList()));
            }

            box.Add(Kit.Text(T.OwnChecks, "section__title section__title--next"));
            foreach (var result in o.Own.OrderByDescending(r => r.Severity)) box.Add(OwnCheck(result));
            if (S.AvatarChecks.Count > 0)
            {
                box.Add(Kit.Text(T.WholeAvatar, "section__title section__title--next"));
                foreach (var result in S.AvatarChecks.OrderByDescending(r => r.Severity)) box.Add(OwnCheck(result));
            }
            return box;
        }

        private Button CheckButton(StudioOutfit o, string text, string classes) =>
            Kit.Press(text, classes, () => Do.Check(new List<string> { o.Name })).Named("check").Enabled(!S.Busy);

        /// <summary>One finding of the SDK: what it is, where, and what can be done.</summary>
        private VisualElement Issue(StudioOutfit o, CheckResult issue)
        {
            bool blocks = issue.Severity == CheckSeverity.Blocking;
            string key = issue.Key;
            var block = Kit.Block(Kit.ToneOf(issue.Severity), Kit.GlyphOf(issue.Severity), T.SdkTitle(issue), "").Class("issue");
            block.userData = issue;
            block.With(
                blocks ? Kit.Text(T.BlocksUpload, "issue__weight") : null,
                issue.ObjectName.Length > 0 ? Kit.Text(issue.ObjectName, "issue__object") : null,
                Kit.Text(issue.Text, "block__text"));

            if (_confirming == key && issue.Fix != null)
            {
                string change = T.SdkFix(issue, out var reach);
                block.Add(Kit.Box("confirm",
                    Kit.Text(T.FixTitle, "confirm__title"),
                    change.Length > 0 ? Kit.Text(change, "block__text") : null,
                    Kit.Text(T.Reach(reach), "block__text"),
                    Kit.Box("block__actions",
                        Kit.Press(T.ApplyFix, "btn btn--primary", () => { _confirming = ""; Do.Fix(o.Name, issue); }).Named("fix-now").Enabled(!S.Busy),
                        Kit.Press(T.Cancel, "btn", () => CloseConfirmation()).Named("fix-cancel"))));
                return block;
            }

            var actions = Kit.Box("block__actions",
                issue.Select != null ? Kit.Press(T.SelectObject, "btn", () => Do.Show(issue), Glyph.Locate).Named("select-" + key) : null,
                issue.Fix != null && o.Freshness == Freshness.Fresh
                    ? Kit.Press(T.FixIt, "btn", () => AskBeforeFixing(key)).Named("fix-" + key).Enabled(!S.Busy) : null);
            return actions.childCount > 0 ? block.With(actions) : block;
        }

        private void AskBeforeFixing(string key)
        {
            _confirming = key;
            _view.Render();
            this.Q("fix-cancel")?.Focus();
        }

        /// <summary>Escape and "Cancel" while a correction is being explained.</summary>
        public bool CloseConfirmation()
        {
            if (_confirming.Length == 0) return false;
            string key = _confirming;
            _confirming = "";
            _view.Render();
            this.Q("fix-" + key)?.Focus();
            return true;
        }

        private VisualElement Notes(List<CheckResult> notes)
        {
            if (notes.Count == 0) return null;
            var box = Kit.Box("notes", Kit.Press(T.Hints(notes.Count), "btn btn--quiet notes__toggle", () =>
            {
                _notesOpen = !_notesOpen;
                _view.Render();
            }, after: _notesOpen ? Glyph.Up : Glyph.Down).Named("notes"));
            if (_notesOpen) foreach (var note in notes) box.Add(Kit.Text(note.Text, "notes__text"));
            return box;
        }

        private VisualElement OwnCheck(CheckResult r)
        {
            var row = Kit.Box("check " + Kit.ToneClass(Kit.ToneOf(r.Severity)),
                new Icon(Kit.GlyphOf(r.Severity)),
                Kit.Box("check__words", Kit.Text(r.Title, "check__title"), Kit.Text(r.Text, "check__text")),
                r.Select != null && r.Severity >= CheckSeverity.Warning
                    ? Kit.IconPress(Glyph.Locate, T.SelectObject + ": " + r.ObjectName, "btn btn--icon", () => Do.Show(r)).Named("select-" + r.Key) : null);
            row.userData = r.Select != null ? r : null;
            return row;
        }

        /// <summary>Brings the first problem into view and marks it for a moment.</summary>
        public void PointToFirstIssue()
        {
            var first = this.Q(className: "issue") ?? this.Q(className: "check") ?? _content;
            schedule.Execute(() =>
            {
                if (first.panel == null) return;
                _scroll.ScrollTo(first);
                first.AddToClassList("is-pointed");
                schedule.Execute(() => first.RemoveFromClassList("is-pointed")).StartingIn(900);
            });
        }

        // ---- Performance ------------------------------------------------------------------------

        private VisualElement Performance(StudioOutfit o)
        {
            string platform = T.Platform(S.Platform);
            var report = o.Sdk?.Performance;
            var box = Kit.Box("page", Kit.Box("section__head", Kit.Text(T.BuildFor(platform), "section__title"),
                report != null ? Kit.Text(T.Estimated, "section__note") : null));

            if (S.Checking == o.Name)
                box.Add(Kit.Block(Tone.Action, Glyph.Search, T.Running, ""));
            else if (report == null && o.Freshness == Freshness.Fresh)
                box.Add(Kit.Block(Tone.Warning, Glyph.Unclear, T.CouldNotMeasure, T.WhyUnknown(o.Sdk), CheckButton(o, T.Recheck, "btn")));
            else if (report == null)
                box.Add(Kit.Block(Tone.Neutral, Glyph.Unchecked, T.NotMeasured, T.NotMeasuredText + " " + T.CheckExplained(platform), CheckButton(o, T.Check, "btn")));
            else if (o.Freshness != Freshness.Fresh)
                box.Add(Kit.Block(Tone.Neutral, Glyph.OutOfDate, T.OutOfDateTitle, T.OutOfDate(T.Time(o.Sdk.CheckedAt)), CheckButton(o, T.Recheck, "btn")));

            if (report != null)
            {
                string held = string.Join(", ", report.HeldBackBy.Select(T.Name));
                box.Add(Kit.Box("rank",
                    Kit.Box("rank__line", Kit.Text(T.OverallRank, "rank__label"), Rank(report.Rank).Class("rank__value")),
                    held.Length > 0 ? Kit.Text(T.HeldBackBy(held), "rank__why") : null));

                foreach (var kind in new[] { MetricKind.Triangles, MetricKind.TextureMemory })
                    if (report.Find(kind) is Metric m) box.Add(Large(m));

                box.Add(Kit.Divider());
                var others = report.Metrics.Where(m => m.Kind != MetricKind.Triangles && m.Kind != MetricKind.TextureMemory).ToLookup(m => m.Value > 0 || m.Kind == MetricKind.Other);
                foreach (var m in others[true].OrderByDescending(m => m.Rank).ThenBy(m => m.Kind))
                    box.Add(Kit.Box("figure",
                        Kit.Text(T.Name(m), "figure__name"),
                        Kit.Text(T.Figure(m), "figure__value"),
                        Rank(m.Rank).Class("figure__rank").Tip(m.BetterRank != PerformanceRank.Unknown ? T.NextRank(m) : "")));
                if (others[false].Any()) box.Add(Kit.Text(T.NotUsed(string.Join(", ", others[false].Select(T.Name))), "small"));
                box.Add(Kit.Text(T.MeasuredHow, "small"));
            }

            if (o.MemorySplit.Length > 0)
            {
                box.Add(Kit.Divider());
                box.Add(Kit.Text(T.MemorySplitTitle, "section__title"));
                box.Add(Kit.Text(o.MemorySplit, "para"));
            }

            box.Add(Kit.Divider());
            box.Add(Kit.Box("section__head", Kit.Text(T.ReduceTriangles, "section__title"), Kit.Text(T.NotAvailable, "section__note")));
            box.Add(Kit.Text(T.ReduceTrianglesText, "para"));
            return box;
        }

        private VisualElement Large(Metric m) => Kit.Box("metric",
            Kit.Box("metric__line", Kit.Text(T.Name(m), "metric__name"), Kit.Text(T.Figure(m), "metric__value")),
            new Bar(Kit.ToneClass(ToneOf(m.Rank))).Set(m.Fill),
            Kit.Box("metric__line", Rank(m.Rank), m.BetterRank != PerformanceRank.Unknown ? Kit.Text(T.NextRank(m), "metric__next") : null));

        private StatusTag Rank(PerformanceRank rank) => new StatusTag("rank__tag").Set((
            rank == PerformanceRank.Unknown ? Glyph.Unclear : rank <= PerformanceRank.Good ? Glyph.Check :
            rank == PerformanceRank.Medium ? Glyph.Info : Glyph.Warning, T.Rank(rank), ToneOf(rank)));

        private static Tone ToneOf(PerformanceRank rank) =>
            rank == PerformanceRank.Excellent || rank == PerformanceRank.Good ? Tone.Success :
            rank == PerformanceRank.Poor || rank == PerformanceRank.VeryPoor ? Tone.Warning : Tone.Neutral;

        // ---- Details ----------------------------------------------------------------------------

        private VisualElement Details(StudioOutfit o)
        {
            var box = Kit.Box("page");
            string name = o.Name;
            bool free = !S.Busy;
            if (!free) box.Add(Kit.Block(Tone.Neutral, Glyph.Waiting, T.Locked, ""));

            // Blueprint ID
            box.Add(Kit.Box("section__head", Kit.Text(T.BlueprintId, "section__title")));
            box.Add(new DraftField("id|" + name, o.BlueprintId, T.BlueprintIdHint, _view.Ui, id => { Do.SetBlueprintId(name, id); return null; }, true).Enabled(free));
            if (o.IsNew)
                box.With(Kit.Text(T.BlueprintIdNew, "para field__note"),
                    Kit.Box("row", Kit.Press(T.SetUpClassic, "btn", () => Do.OpenClassicView(name)).Named("setup").Enabled(free)));

            // Platforms
            box.Add(Heading(T.Platforms, o.IsVariant ? T.FromOutfit(o.BaseName) : null));
            if (o.IsVariant)
                box.Add(Kit.Text(o.Platforms.Count > 0 ? string.Join(", ", o.Platforms.Select(T.Platform)) : T.CurrentPlatform(T.Platform(S.Platform)), "para"));
            else
            {
                box.Add(Kit.Box("ticks", Enum.GetValues(typeof(UploadPlatform)).Cast<UploadPlatform>().Select(p =>
                {
                    bool on = o.Platforms.Contains(p);
                    return (VisualElement)new Tick(T.Platform(p), () => Do.SetPlatform(name, p, !on)).Set(on).Named("platform-" + p).Enabled(free);
                }).ToArray()));
                if (o.Platforms.Count == 0) box.Add(Kit.Text(T.CurrentPlatform(T.Platform(S.Platform)), "small"));
            }

            // Items
            box.Add(Heading(T.Items, o.Items.Count > 0 ? T.ItemsText(o.Items.Count(i => i.Included), o.Items.Count) : null));
            if (o.Items.Count == 0) box.Add(Kit.Text(T.NoItems(S.ItemsFolderName), "para"));
            foreach (var item in o.Items)
            {
                bool differs = item.Included != item.ByDefault;
                box.Add(Kit.Box("item",
                    new Tick(item.Name, () => Do.SetItem(name, item.Name, !item.Included)).Set(item.Included).Named("item-" + item.Name).Enabled(free),
                    differs ? Kit.Text(T.Overridden, "item__mark") : null,
                    differs ? Kit.IconPress(Glyph.OutOfDate, T.UseDefault, "btn btn--quiet btn--icon", () => Do.SetItem(name, item.Name, item.ByDefault))
                        .Named("item-default-" + item.Name).Enabled(free) : null));
            }

            // Variants belong to the outfit, whichever of them is selected.
            var variants = S.VariantsOf(o.Group);
            box.Add(Heading(T.VariantsTitle, null));
            box.Add(Kit.Text(T.VariantsText, "para"));
            foreach (var v in variants)
                box.Add(Kit.Box("item",
                    Kit.Press(v.VariantName, "btn btn--link", () => _view.Select(v.Name, true)).Named("variant-" + v.Name).Tip(v.Name),
                    Kit.Spacer(),
                    Kit.IconPress(Glyph.Close, T.RemoveVariant, "btn btn--quiet btn--icon", () => Do.RemoveVariant(v.Name)).Named("variant-remove-" + v.Name).Enabled(free)));
            var add = new DraftField("variant|" + o.Group, "", T.VariantHint, _view.Ui, text => AddVariant(o.Group, text), false).Enabled(free);
            box.Add(Kit.Box("row row--field", add, Kit.Press(T.AddVariant, "btn", add.Commit, Glyph.Plus).Named("variant-add").Enabled(free)));

            // What the classic view still does
            box.Add(Heading(T.MoreSettings, null));
            box.With(
                Pair(T.Blendshapes, T.BlendshapeCount(o.Blendshapes)),
                Pair(T.FaceEmo, o.FaceEmo.Length > 0 ? o.FaceEmo : T.None),
                Pair(T.LastUploads, o.LastUploads.Count == 0 ? T.Never : string.Join("\n", o.LastUploads.Select(u => T.Platform(u.platform) + ": " + u.when))),
                Kit.Text(T.MoreInClassic, "small"),
                Kit.Box("row",
                    Kit.Press(T.ShowInScene, "btn", () => Do.SwitchSceneTo(name)).Named("to-scene").Enabled(free && !o.ActiveInScene),
                    Kit.Press(T.ShowInHierarchy, "btn", () => Do.ShowInHierarchy(name)).Named("to-hierarchy"),
                    Kit.Press(T.MenuClassic, "btn", () => Do.OpenClassicView(name)).Named("to-classic")));
            return box;
        }

        private string AddVariant(string outfit, string name)
        {
            if (name.Length == 0) return T.VariantNameMissing;
            string problem = Do.VariantNameProblem(outfit, name);
            if (problem != null) return problem;
            _view.Ui.SetDraft("variant|" + outfit, null);
            Do.AddVariant(outfit, name);
            return null;
        }

        private static VisualElement Heading(string title, string note) => Kit.Box("section__head section__head--next",
            Kit.Text(title, "section__title"), note != null ? Kit.Text(note, "section__note") : null);

        private static VisualElement Pair(string name, string value) =>
            Kit.Box("pair", Kit.Text(name, "pair__name"), Kit.Text(value, "pair__value"));
    }
}
