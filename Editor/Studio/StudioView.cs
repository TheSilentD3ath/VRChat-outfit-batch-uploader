// ============================================================
//  VRC Outfit Batch Uploader — the new view as a whole
//
//  Header with Sharky, avatar and platform, the outfits on the
//  left, the selected one on the right, the batch at the bottom.
//  In a narrow window the right side becomes a page of its own.
//
//  Nothing is stored here: what is shown comes from StudioState,
//  where the person is from StudioUi, and every wish goes to
//  IStudioActions.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal sealed class StudioView : VisualElement
    {
        private const float COMPACT = 1080, FOLDED = 1000, NARROW = 860, PILED = 680, SLIM = 560, SHORT = 560;

        public readonly IStudioActions Do;
        public readonly StudioUi Ui;
        public readonly Texts T;
        public StudioState State { get; private set; } = new StudioState();

        private readonly Sharky _sharky = new Sharky();
        private readonly StatusTag _status = new StatusTag("who__status");
        private readonly Button _who, _avatar, _platform, _more;
        private readonly Dictionary<StudioPage, Button> _tabs = new Dictionary<StudioPage, Button>();
        private readonly VisualElement _header, _nav, _tools, _main, _defaults;
        private readonly Live _notice = new Live("notice");
        private readonly OutfitList _list;
        private readonly ReviewPage _review;
        private readonly DetailPanel _detail;
        private readonly QueuePanel _queue;
        private readonly BatchBar _batch;
        private StatusKind _kind;
        private bool _narrow;

        /// <summary>The texts are fixed. For another language, make a new view with the same StudioUi.</summary>
        public StudioView(IStudioActions actions, StudioUi ui, Texts texts)
        {
            Do = actions;
            Ui = ui;
            T = texts;
            this.Class("studio");
            focusable = true;   // so keys still arrive after a click on an empty spot
            tabIndex = -1;

            _who = Kit.Press(null, "who", FollowSharky).Named("sharky")
                .With(_sharky, Kit.Box("who__text", Kit.Text(T.AppName, "who__title"), _status));

            _nav = Kit.Box("nav", Tab(StudioPage.Outfits, T.PageOutfits), Tab(StudioPage.New, T.PageNew), Tab(StudioPage.Defaults, T.PageDefaults));
            _nav.pickingMode = PickingMode.Ignore;   // only its buttons: in the smallest window the menu stands on it

            _avatar = Kit.Press("", "btn picker picker--avatar", ChooseAvatar, after: Glyph.Down).Named("avatar");
            _avatar.Insert(0, Kit.Text(T.BaseAvatar + "  /", "picker__lead"));
            _platform = Kit.Press("", "btn picker picker--platform", ChoosePlatform, after: Glyph.Down).Named("platform").Tip(T.ChoosePlatform);
            _more = Kit.IconPress(Glyph.More, T.MoreActions, "btn btn--icon", ShowMore).Named("more");
            _tools = Kit.Box("tools", _avatar, _platform, _more);
            _header = Kit.Box("header", _who, _nav, _tools);

            _list = new OutfitList(this);
            _review = new ReviewPage(this);
            _defaults = Kit.Box("defaults");
            _main = Kit.Box("main", _list, _review, _defaults);
            _detail = new DetailPanel(this);
            _queue = new QueuePanel(this);
            _batch = new BatchBar(this);
            this.With(_header, _notice, Kit.Box("body", _main, _detail), _queue, _batch);

            RegisterCallback<GeometryChangedEvent>(e => Fit(e.newRect.width, e.newRect.height));
            RegisterCallback<KeyDownEvent>(OnKey);
            // As long as nothing has the focus, keys go to the window itself and never come by here.
            RegisterCallback<AttachToPanelEvent>(e => e.destinationPanel.visualTree.RegisterCallback<KeyDownEvent>(OnWindowKey, TrickleDown.TrickleDown));
            RegisterCallback<DetachFromPanelEvent>(e => e.originPanel.visualTree.UnregisterCallback<KeyDownEvent>(OnWindowKey, TrickleDown.TrickleDown));
            RegisterCallback<PointerDownEvent>(e => RemoveFromClassList("keys"), TrickleDown.TrickleDown);
            RegisterCallback<FocusInEvent>(BringIntoView);
        }

        /// <summary>Unity does not scroll by itself to what the Tab key reaches. After a mouse click nothing may
        /// move: the button has to be under the pointer still when it is released.</summary>
        private void BringIntoView(FocusInEvent e)
        {
            if (!ClassListContains("keys") || !(e.target is VisualElement focused)) return;
            schedule.Execute(() =>
            {
                for (var around = focused.parent; around != null; around = around.parent)
                    if (around is ScrollView scroll && scroll.contentContainer.Contains(focused)) scroll.ScrollTo(focused);
            });
        }

        // ---- What is where ----------------------------------------------------------------------

        /// <summary>The entries of the current page.</summary>
        public List<StudioOutfit> Listed => Ui.page == StudioPage.New ? State.Outfits.Where(o => o.IsNew).ToList() : State.Outfits;

        public StudioOutfit Selected => Listed.FirstOrDefault(o => o.Name == Ui.selected);

        public void Refresh(StudioState state)
        {
            State = state;
            Render();
        }

        /// <summary>Only the figures that change several times a second.</summary>
        public void RefreshProgress(float progress)
        {
            State.Progress = progress;
            _list.ShowProgress();
            _batch.ShowProgress();
        }

        public void Render()
        {
            EnableInClassList("dark", State.Dark);
            EnableInClassList("light", !State.Dark);
            EnableInClassList("still", State.ReduceMotion);

            // Somebody has to be looked at, otherwise the right side has nothing to say.
            if (Selected == null) Ui.selected = (Listed.FirstOrDefault(o => o.ActiveInScene) ?? Listed.FirstOrDefault())?.Name ?? "";
            var selected = Selected;

            ShowStatus();
            foreach (var tab in _tabs) tab.Value.EnableInClassList("is-on", tab.Key == Ui.page);
            string avatar = State.HasAvatar ? State.Avatar : T.NoAvatar;
            _avatar.SetText(avatar);
            _avatar.tooltip = avatar + "\n" + T.ChooseAvatar;   // long names are cut off
            _platform.SetText(T.Platform(State.Platform));
            _notice.Show(State.Notice.Length == 0 ? null : Kit.Box("notice__row " + Kit.ToneClass(State.NoticeTone),
                new Icon(State.NoticeTone == Tone.Error ? Glyph.Problem : State.NoticeTone == Tone.Warning ? Glyph.Warning :
                         State.NoticeTone == Tone.Success ? Glyph.Check : Glyph.Info),
                Kit.Text(State.Notice, "notice__text"),
                Kit.IconPress(Glyph.Close, T.Close, "btn btn--quiet btn--icon", Do.DismissNotice).Named("notice-close")));

            bool defaults = Ui.page == StudioPage.Defaults;
            bool detail = !defaults && selected != null;
            _list.Show(!defaults && !Ui.reviewing);
            _review.Show(!defaults && Ui.reviewing);
            _defaults.Show(defaults);
            _main.Show(!_narrow || !detail || !Ui.detailOpen);
            _detail.Show(detail && (!_narrow || Ui.detailOpen));

            if (defaults && _defaults.childCount == 0) _defaults.Add(Do.CreateDefaultsPage());
            if (!defaults && !Ui.reviewing) _list.Render();
            if (!defaults && Ui.reviewing) _review.Render();
            if (detail) _detail.Render();
            _queue.Render();
            _batch.Render();
        }

        private void ShowStatus()
        {
            var outfit = Selected;
            var run = State.Run;
            var status = WorkspaceStatus.From(new StatusFacts
            {
                HasAvatar = State.HasAvatar,
                HasOutfit = outfit != null,
                RunActive = State.RunActive,
                Stage = run?.InProgress?.stage ?? UploadStage.Queued,
                ItemNumber = run?.CurrentNumber ?? 0,
                ItemTotal = run?.Total ?? 0,
                ConfirmationPending = State.ConfirmationPending,
                Checking = State.Checking.Length > 0,
                Freshness = outfit?.Freshness ?? Freshness.Missing,
                ChecksKnown = outfit?.Sdk != null && outfit.Sdk.Known,
                Blocking = outfit?.Sdk?.Blocking ?? 0,
                Warnings = outfit?.Sdk?.Warnings ?? 0,
                OwnBlocking = (outfit?.OwnCount(CheckSeverity.Blocking) ?? 0) + State.AvatarChecks.Count(r => r.Severity == CheckSeverity.Blocking),
                OwnWarnings = (outfit?.OwnCount(CheckSeverity.Warning) ?? 0) + State.AvatarChecks.Count(r => r.Severity == CheckSeverity.Warning),
                HasResults = State.HasResults,
                Confirmed = run?.Count(UploadOutcome.Confirmed) ?? 0,
                NotUploaded = run == null ? 0 : run.Total - run.Count(UploadOutcome.Confirmed) - run.Count(UploadOutcome.Unclear),
                Unclear = run?.Count(UploadOutcome.Unclear) ?? 0
            });

            _kind = status.Kind;
            _sharky.Pose = status.Pose;
            _who.tooltip = T.SharkyDoes(_kind);

            bool aboutRun = _kind >= StatusKind.ConfirmationRequired;
            // An outfit is always selected if there is one, so this is the page of new outfits without any.
            string text = _kind == StatusKind.NoOutfit && State.Outfits.Count > 0 ? T.NothingNew : T.Status(status);
            _status.Set((GlyphOf(_kind), aboutRun && run != null && run.simulated ? T.Simulated(text) : text, status.Tone));
        }

        private static Glyph GlyphOf(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.CheckRequired:        return Glyph.Unchecked;
                case StatusKind.Checking:             return Glyph.Search;
                case StatusKind.ReviewWarnings:       return Glyph.Warning;
                case StatusKind.ActionRequired:
                case StatusKind.PartialFailure:       return Glyph.Problem;
                case StatusKind.NotConfirmed:         return Glyph.Unclear;
                case StatusKind.ConfirmationRequired:
                case StatusKind.Pausing:              return Glyph.Waiting;
                case StatusKind.Building:
                case StatusKind.Uploading:            return Glyph.Swimming;
                case StatusKind.Ready:
                case StatusKind.Complete:             return Glyph.Check;
                default:                              return Glyph.Info;
            }
        }

        // ---- Going somewhere --------------------------------------------------------------------

        private Button Tab(StudioPage page, string text) => _tabs[page] = Kit.Press(text, "nav__tab", () => Go(page)).Named("page-" + page);

        public void Go(StudioPage page)
        {
            Uncover();
            Ui.page = page;
            Ui.reviewing = false;
            Ui.detailOpen = false;
            Render();
        }

        /// <param name="open">In a narrow window, also turn to its page.</param>
        public void Select(string outfit, bool open)
        {
            Ui.selected = outfit;
            if (open) Ui.detailOpen = true;
            Render();
        }

        public void OpenChecksOf(string outfit)
        {
            Uncover();
            Ui.tab = StudioTab.Checks;
            Select(outfit, true);
            _detail.PointToFirstIssue();
        }

        /// <summary>In a low window the open queue takes the place of the outfits.</summary>
        private void Uncover()
        {
            if (ClassListContains("short")) Ui.queueOpen = false;
        }

        public void FocusDetail() => _detail.FocusTab();

        public void BackToList()
        {
            Ui.detailOpen = false;
            Render();
            if (!Ui.reviewing) _list.FocusSelected();
        }

        public void SetReviewing(bool on)
        {
            Ui.reviewing = on;
            Ui.detailOpen = false;
            if (on)
            {
                Ui.queueOpen = false;
                if (Ui.page == StudioPage.Defaults) Ui.page = StudioPage.Outfits;
            }
            Render();
        }

        public void SetQueueOpen(bool open)
        {
            Ui.queueOpen = open;
            Render();
        }

        /// <summary>Sharky leads to whatever the pose is about.</summary>
        private void FollowSharky()
        {
            switch (_kind)
            {
                case StatusKind.NoAvatar:
                    if (State.Avatars.Count > 0) ChooseAvatar();
                    else Do.Rescan();
                    break;
                case StatusKind.NoOutfit:
                    Go(StudioPage.Outfits);
                    break;
                case StatusKind.CheckRequired:
                case StatusKind.Checking:
                case StatusKind.Ready:
                case StatusKind.ReviewWarnings:
                case StatusKind.ActionRequired:
                    if (Ui.page == StudioPage.Defaults) Ui.page = StudioPage.Outfits;
                    OpenChecksOf(Ui.selected);
                    break;
                case StatusKind.ConfirmationRequired when State.QuestionInPanel:
                    Do.OpenSdkPanel();
                    break;
                default:
                    SetQueueOpen(true);
                    break;
            }
        }

        private void OnWindowKey(KeyDownEvent e)
        {
            AddToClassList("keys");   // shows the focus ring. After a mouse click nobody needs it.
            if (e.target == e.currentTarget) OnKey(e);
        }

        private void OnKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape && StepBack()) e.StopPropagation();
        }

        /// <summary>Escape closes one thing at a time, the one opened last first.</summary>
        private bool StepBack()
        {
            if (_detail.CloseConfirmation()) return true;
            if (Ui.queueOpen)                { SetQueueOpen(false); return true; }
            if (_narrow && Ui.detailOpen)    { BackToList(); return true; }
            if (Ui.reviewing)                { SetReviewing(false); return true; }
            if (Ui.adding)                   { Ui.adding = false; Render(); return true; }
            if (Ui.search.Length > 0)        { _list.ClearSearch(); return true; }
            return false;
        }

        // ---- Menus ------------------------------------------------------------------------------

        private void ChooseAvatar()
        {
            var choices = State.Avatars.Select(a => new MenuChoice
            {
                Text = a.name,
                Checked = a.id == State.AvatarId,
                Action = State.Busy ? (Action)null : () => Do.SelectAvatar(a.id)
            }).ToList();
            if (choices.Count == 0) choices.Add(new MenuChoice { Text = T.NoAvatarTitle });
            choices.Add(new MenuChoice());
            choices.Add(new MenuChoice { Text = T.MenuRescan, Action = State.Busy ? (Action)null : Do.Rescan });
            Do.ShowMenu(_avatar.worldBound, choices);
        }

        private void ChoosePlatform() => Do.ShowMenu(_platform.worldBound,
            Enum.GetValues(typeof(UploadPlatform)).Cast<UploadPlatform>().Select(p => new MenuChoice
            {
                Text = T.Platform(p),
                Checked = p == State.Platform,
                Action = State.Busy || p == State.Platform ? (Action)null : () => Do.SwitchPlatform(p)
            }).ToList());

        private void ShowMore() => Do.ShowMenu(_more.worldBound, new List<MenuChoice>
        {
            new MenuChoice { Text = "English", Checked = T.Language == UiLanguage.English, Action = () => Do.SetLanguage(UiLanguage.English) },
            new MenuChoice { Text = "Deutsch", Checked = T.Language == UiLanguage.German,  Action = () => Do.SetLanguage(UiLanguage.German) },
            new MenuChoice(),
            new MenuChoice { Text = T.MenuStill, Checked = State.ReduceMotion, Action = () => Do.SetReduceMotion(!State.ReduceMotion) },
            new MenuChoice(),
            new MenuChoice { Text = T.MenuRescan, Action = State.Busy ? (Action)null : Do.Rescan },
            new MenuChoice { Text = T.MenuDryRun, Action = State.Busy || !State.HasAvatar ? (Action)null : Do.DryRun },
            new MenuChoice { Text = T.MenuLog, Action = Do.OpenLog },
            new MenuChoice(),
            new MenuChoice { Text = T.MenuClassic, Action = () => Do.OpenClassicView(null) }
        });

        // ---- Fitting the window -----------------------------------------------------------------

        private void Fit(float width, float height)
        {
            if (width <= 0 || height <= 0) return;
            EnableInClassList("compact", width < COMPACT);
            EnableInClassList("piled", width < PILED);
            EnableInClassList("slim", width < SLIM);
            EnableInClassList("short", height < SHORT);

            bool folded = width < FOLDED;
            if (folded != ClassListContains("folded"))
            {
                EnableInClassList("folded", folded);
                _nav.KeepRing(() => _header.Insert(folded ? 2 : 1, _nav));   // the pages get a line of their own, so there is room for the avatar's name
            }

            bool narrow = width < NARROW;
            if (narrow == _narrow) return;
            _narrow = narrow;
            EnableInClassList("narrow", narrow);
            Render();
        }
    }
}
