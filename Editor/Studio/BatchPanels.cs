// ============================================================
//  VRC Outfit Batch Uploader — from the queue to the result
//
//  The bar at the bottom always names the next possible step. Its
//  drawer lists every upload with its stage or result. The review
//  sorts the queue by what still needs attention before a start.
//
//  This view is a prototype and only starts simulated uploads. A
//  real one that the classic view started is shown here as well.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal sealed class BatchBar : VisualElement
    {
        private readonly StudioView _view;
        private readonly Label _title = Kit.Text("", "batch__title");
        private readonly Label _text = Kit.Text("", "batch__text");
        private readonly Label _mark;
        private readonly Label _why = Kit.Text("", "batch__why");
        private readonly Bar _bar = new Bar("batch__bar");
        private readonly Button _queue, _cancel, _done, _review, _start;

        private Texts T => _view.T;
        private StudioState S => _view.State;

        public BatchBar(StudioView view)
        {
            _view = view;
            this.Class("batch");
            _mark = Kit.Text(T.Simulation, "pill pill--action");
            _queue  = Kit.Press("", "btn", () => view.SetQueueOpen(!view.Ui.queueOpen)).Named("queue");
            _cancel = Kit.Press(T.Cancel, "btn", view.Do.Cancel).Named("cancel");
            _done   = Kit.Press(T.Dismiss, "btn btn--primary", Dismiss).Named("done");
            _review = Kit.Press(T.ReviewBatch, "btn btn--primary", Review, after: Glyph.Right).Named("review");
            _start  = Kit.Press(T.StartSimulation, "btn btn--primary", Start).Named("start");
            this.With(Kit.Box("batch__info", Kit.Box("batch__line", _title, _mark), _text, _bar), _why,
                Kit.Box("batch__actions", _queue, _cancel, _done, _review, _start));
        }

        private void Dismiss()
        {
            _view.Ui.queueOpen = false;
            _view.Do.DismissResults();
        }

        /// <summary>The start button appears where "Review batch" was. A double click must not hit both.</summary>
        private void Review()
        {
            _view.SetReviewing(true);
            bool allowed = _start.enabledSelf;
            _start.SetEnabled(false);
            schedule.Execute(() => { _start.SetEnabled(allowed); }).StartingIn(500);
            schedule.Execute(() => Render()).StartingIn(550);
        }

        private void Start()
        {
            _view.Ui.reviewing = false;
            _view.Ui.queueOpen = true;
            _view.Do.Simulate(null, _view.Ui.ending);
        }

        public void Render()
        {
            var run = S.Run;
            var queue = S.Queue;
            bool checking = S.Checking.Length > 0;
            bool results = S.HasResults && !checking;
            bool reviewing = _view.Ui.reviewing && !S.RunActive && !checking && !results;
            int blocked = ReviewPage.Blocking(S);

            if (S.RunActive)
            {
                _title.text = T.RunTitle(run);
                _text.text = run.InProgress == null ? "" : run.InProgress.outfit + "  ·  " + T.Platform(run.InProgress.platform);
            }
            else if (checking)
            {
                _title.text = T.CheckingOf(S.CheckNumber, S.CheckTotal);
                _text.text = S.Checking;
            }
            else if (results)
            {
                _title.text = T.ResultTitle(run);
                _text.text = T.ResultCounts(run);
            }
            else if (queue.Count == 0)
            {
                _title.text = T.Queued(0);
                _text.text = S.Outfits.Count > 0 ? T.TickToQueue : "";
            }
            else
            {
                int created = queue.Count(o => o.IsNew);
                _title.text = reviewing ? T.UploadsPlanned(ReviewPage.Uploads(queue)) : T.Queued(queue.Count);
                _text.text = ReviewPage.PlatformsOf(queue, S, T) + "  ·  " + T.NewAndUpdates(created, queue.Count - created);
            }

            _mark.Show(run != null && run.simulated && (S.RunActive || results) || reviewing);
            _why.text = reviewing && blocked > 0 ? T.StartBlocked(blocked) : "";
            _why.Show(_why.text.Length > 0);

            _queue.SetText(_view.Ui.queueOpen ? T.Hide : S.RunActive ? T.ShowProgress : results ? T.ShowResults : T.ViewQueue);
            _queue.Show(!checking && !reviewing && (S.RunActive || results || queue.Count > 0));
            _cancel.Show(S.RunActive || checking);
            _done.Show(results);
            _review.Show(!S.RunActive && !checking && !results && !reviewing);
            _review.SetEnabled(queue.Count > 0 && !S.Busy);
            _start.Show(reviewing);
            _start.SetEnabled(queue.Count > 0 && blocked == 0 && !S.Busy);
            ShowProgress();
        }

        public void ShowProgress()
        {
            bool checking = S.Checking.Length > 0;
            _bar.Show(S.RunActive || checking);
            if (S.RunActive) _bar.Set(S.ProgressOfRun);
            else if (checking) _bar.Set((S.CheckNumber - 1f) / Math.Max(1, S.CheckTotal));
        }
    }

    /// <summary>What is queued, being uploaded or done, one line per upload.</summary>
    internal sealed class QueuePanel : VisualElement
    {
        public const float ROWS = 620;   // narrower than this, the facts stand below the name

        private readonly StudioView _view;
        private readonly Live _content = new Live();
        private readonly Scroll _scroll = new Scroll();
        private UploadRun _listed;

        private Texts T => _view.T;
        private StudioState S => _view.State;

        public QueuePanel(StudioView view)
        {
            _view = view;
            _scroll.Add(_content);
            this.Class("drawer").Below(ROWS, "tight").With(_scroll);
        }

        public void Render()
        {
            bool open = _view.Ui.queueOpen && (S.Run != null || S.Queue.Count > 0);
            this.Show(open);
            _view.EnableInClassList("queue-open", open);
            if (open) _content.Show(S.Run != null ? Run(S.Run) : Queue());
            if (_listed == S.Run) return;
            _listed = S.Run;
            _scroll.GoTo(0);
        }

        private VisualElement Queue()
        {
            var box = Kit.Box("page", Kit.Text(T.InBatch, "section__title"));
            foreach (var o in S.Queue)
                box.Add(Planned(_view, o,
                    Kit.IconPress(Glyph.Close, T.Remove, "btn btn--quiet btn--icon", () => _view.Do.SetQueued(new List<string> { o.Name }, false))
                        .Named("remove-" + o.Name).Enabled(!S.Busy)));
            return box;
        }

        /// <summary>One queued outfit and what will happen to it.</summary>
        public static VisualElement Planned(StudioView view, StudioOutfit o, Button action = null)
        {
            var t = view.T;
            return Line(view, o.Name, Kit.Standing(o, view.State), action, null,
                Kit.Text(ReviewPage.PlatformsOf(new List<StudioOutfit> { o }, view.State, t), "line__note"),
                Kit.Text(o.IsNew ? t.NewAvatar : t.Update, o.IsNew ? "line__kind line__kind--new" : "line__kind"));
        }

        private static VisualElement Line(StudioView view, string outfit, (Glyph, string, Tone) standing, Button action, VisualElement below,
            params VisualElement[] facts) =>
            Kit.Box("line",
                Kit.Box("line__row",
                    Kit.Box("line__main", Name(view, outfit), Kit.Box("line__facts", new StatusTag("line__status").Set(standing)).With(facts)),
                    action),
                below);

        private VisualElement Run(UploadRun run)
        {
            var again = run.active ? new List<UploadItem>() : run.Retryable;
            var box = Kit.Box("page", Kit.Box("section__head",
                Kit.Text(run.active ? T.Progress : T.Results, "section__title"),
                run.simulated ? Kit.Text(T.Simulation, "pill pill--action") : null,
                Kit.Spacer(),
                again.Count == 0 ? null
                    : run.simulated ? Kit.Press(T.Retry(again.Count), "btn", () => _view.Do.Simulate(again, SimulatedEnding.AllSucceed)).Named("retry").Enabled(!S.Busy)
                    : Kit.Press(T.RetryForReal, "btn", () => _view.Do.OpenClassicView(null)).Named("retry-for-real")));

            if (S.QuestionInPanel)
                box.Add(Kit.Block(Tone.Warning, Glyph.Waiting, T.Status(new WorkspaceStatus { Kind = StatusKind.ConfirmationRequired }), T.QuestionInPanel,
                    Kit.Press(T.OpenSdkPanel, "btn btn--primary", _view.Do.OpenSdkPanel).Named("open-panel")));
            else if (S.ConfirmationPending)
                box.Add(Kit.Block(Tone.Warning, Glyph.Waiting, T.Simulated(T.Status(new WorkspaceStatus { Kind = StatusKind.ConfirmationRequired })), T.SimulatedQuestion));
            else if (run.active && run.InProgress?.stage == UploadStage.Waiting)
            {
                string title = T.Status(new WorkspaceStatus { Kind = StatusKind.WaitingForVRChat });
                box.Add(Kit.Block(Tone.Warning, Glyph.Waiting, run.simulated ? T.Simulated(title) : title, T.WaitingText));
            }

            foreach (var item in run.items)
            {
                bool unclear = item.outcome == UploadOutcome.Unclear;
                var why = !item.IsDone || item.outcome == UploadOutcome.Confirmed ? null : Kit.Box("line__below",
                    Kit.Text(T.Explain(item) + (unclear ? " " + T.RetryUnclear : ""), "line__why"),
                    unclear && !run.active && run.simulated
                        ? Kit.Press(T.UploadAgain, "btn", () => _view.Do.Simulate(new List<UploadItem> { item }, SimulatedEnding.AllSucceed))
                            .Named("again-" + item.outfit + item.platform).Enabled(!S.Busy) : null);
                var line = Line(_view, item.outfit, Kit.Standing(item, run, T), null, why, Kit.Text(T.Platform(item.platform), "line__note"));
                line.userData = item;
                box.Add(line);
            }
            if (!run.active && run.note.Length > 0) box.Add(Kit.Text(run.note, "small"));
            return box;
        }

        private static VisualElement Name(StudioView view, string outfit) => view.State.Find(outfit) == null
            ? (VisualElement)Kit.Text(outfit, "line__name").Tip(outfit)
            : Kit.Press(outfit, "btn btn--link line__name", () => view.OpenChecksOf(outfit)).Named("open-" + outfit).Tip(outfit);
    }

    /// <summary>The queue before a start, sorted by what still needs attention.</summary>
    internal sealed class ReviewPage : VisualElement
    {
        private readonly StudioView _view;
        private readonly Live _content = new Live();
        private readonly Scroll _scroll = new Scroll();

        private Texts T => _view.T;
        private StudioState S => _view.State;

        public ReviewPage(StudioView view)
        {
            _view = view;
            _scroll.Add(_content);
            this.Class("review").Below(QueuePanel.ROWS, "tight").With(
                Kit.Box("title__row",
                    Kit.IconPress(Glyph.Left, T.Back(T.PageOutfits), "btn btn--icon title__back", () => view.SetReviewing(false)).Named("review-back"),
                    Kit.Text(T.ReviewBatch, "title")),
                _scroll);
        }

        public void ToTop() => _scroll.GoTo(0);

        private static bool IsBlocked(StudioOutfit o) => o.Status.Kind == StatusKind.ActionRequired;

        /// <summary>How many problems stand in the way of a start.</summary>
        public static int Blocking(StudioState s) =>
            s.Queue.Where(IsBlocked).Sum(o => o.Status.Number) + s.AvatarChecks.Count(r => r.Severity == CheckSeverity.Blocking);

        /// <summary>One per platform. An outfit without a platform is uploaded for the current one.</summary>
        public static int Uploads(List<StudioOutfit> queue) => queue.Sum(o => Math.Max(1, o.Platforms.Count));

        public static string PlatformsOf(List<StudioOutfit> outfits, StudioState s, Texts t) =>
            string.Join(", ", outfits.SelectMany(o => o.Platforms.Count > 0 ? o.Platforms : new List<UploadPlatform> { s.Platform })
                .Distinct().OrderBy(p => p).Select(t.Platform));

        public void Render() => _content.Show(Describe());

        private VisualElement Describe()
        {
            var queue = S.Queue;
            var fix     = queue.Where(IsBlocked).ToList();
            var unknown = queue.Except(fix).Where(o => o.Status.Kind == StatusKind.CheckRequired).ToList();
            var look    = queue.Except(fix).Where(o => o.Status.Kind == StatusKind.ReviewWarnings).ToList();
            var ready   = queue.Except(fix).Where(o => o.Status.Kind == StatusKind.Ready).ToList();
            var wholeAvatar = S.AvatarChecks.Where(r => r.Severity >= CheckSeverity.Warning).OrderByDescending(r => r.Severity).ToList();
            var others = queue.SelectMany(o => o.Platforms).Distinct().Where(p => p != S.Platform).OrderBy(p => p).Select(T.Platform).ToList();

            var box = Kit.Box("page",
                Kit.Block(Tone.Action, Glyph.Info, T.Simulation, T.SimulationText,
                    Kit.Press(T.UploadForReal, "btn", () => _view.Do.OpenClassicView(null)).Named("for-real")));

            foreach (var r in wholeAvatar)
                box.Add(Kit.Block(Kit.ToneOf(r.Severity), Kit.GlyphOf(r.Severity), T.WholeAvatar + ": " + r.Title, r.Text,
                    r.Select != null ? Kit.Press(T.SelectObject, "btn", () => _view.Do.Show(r), Glyph.Locate).Named("select-" + r.Key) : null));

            Group(box, T.FixFirst, T.FixFirstText, fix, null);
            Group(box, T.Unchecked, T.UncheckedText, unknown,
                Kit.Press(T.CheckAll(unknown.Count), "btn", () => _view.Do.Check(unknown.Select(o => o.Name).ToList())).Named("check-all").Enabled(!S.Busy));
            Group(box, T.LookAt, T.LookAtText, look, null);
            Group(box, T.ReadyGroup, null, ready, null);
            if (others.Count > 0) box.Add(Kit.Text(T.OtherPlatforms(T.Platform(S.Platform), string.Join(", ", others)), "small"));

            box.With(Kit.Divider(),
                Kit.Text(T.RightsAhead, "para"),
                Kit.Box("row", Kit.Text(T.EndingHint, "row__label"),
                    Kit.Press(T.Ending(_view.Ui.ending), "btn", ChooseEnding, after: Glyph.Down).Named("ending")));
            return box;
        }

        private void Group(VisualElement into, string title, string text, List<StudioOutfit> outfits, Button action)
        {
            if (outfits.Count == 0) return;
            into.Add(Kit.Box("section__head section__head--next",
                Kit.Text(title, "section__title"), Kit.Text(outfits.Count.ToString(), "section__note"), Kit.Spacer(), action));
            if (text != null) into.Add(Kit.Text(text, "para"));
            foreach (var o in outfits) into.Add(QueuePanel.Planned(_view, o));
        }

        private void ChooseEnding() => _view.Do.ShowMenu(this.Q("ending").worldBound,
            Enum.GetValues(typeof(SimulatedEnding)).Cast<SimulatedEnding>().Select(e => new MenuChoice
            {
                Text = T.Ending(e),
                Checked = e == _view.Ui.ending,
                Action = () => { _view.Ui.ending = e; _view.Render(); }
            }).ToList());
    }
}
