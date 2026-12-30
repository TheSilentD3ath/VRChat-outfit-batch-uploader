// ============================================================
//  VRC Outfit Batch Uploader — the outfits, as gallery or list
//
//  Gallery: one picture per outfit, its variants belong to it.
//  List: every outfit and variant on a line of its own. Both are
//  the same tiles, arranged by the style sheet.
//
//  Three things look different on purpose: the frame is what is
//  selected, the tick is what will be uploaded, the bar at the
//  bottom is what is being uploaded now.
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal sealed class OutfitList : VisualElement
    {
        private const float GAP = 12, NARROWEST = 176, SCROLLBAR = 14;

        private readonly StudioView _view;
        private readonly Label _title = Kit.Text("", "title");
        private readonly Label _count = Kit.Text("", "title__count");
        private readonly Button _layout, _add, _clear;
        private readonly Icon _layoutIcon = new Icon(Glyph.List);
        private readonly TextField _search = new TextField { selectAllOnMouseUp = false };
        private readonly VisualElement _searchRow;
        private readonly Label _hint;
        private readonly Live _help = new Live("help");
        private readonly Live _empty = new Live("empty");
        private readonly Scroll _scroll;
        private readonly VisualElement _grid = Kit.Box("grid");
        private readonly List<OutfitTile> _tiles = new List<OutfitTile>();
        private (int columns, float width, float art) _fit;
        private OutfitTile _watched;   // stays in view when the window gets another size
        private float _watchedAt;      // below the upper edge
        private bool _rearranging;

        private Texts T => _view.T;
        private StudioUi Ui => _view.Ui;

        public OutfitList(StudioView view)
        {
            _view = view;
            this.Class("list");

            _layout = Kit.Press(null, "btn btn--quiet btn--icon", ToggleLayout).Named("layout").With(_layoutIcon);
            _add = Kit.Press(T.AddOutfit, "btn btn--primary", ToggleHelp, Glyph.Plus).Named("add").Tip(T.AddOutfit);   // a low window only has room for the plus

            _search.name = "search";
            _search.SetValueWithoutNotify(Ui.search);
            _search.RegisterValueChangedCallback(e =>
            {
                Ui.search = e.newValue;
                _view.Render();
                _scroll.GoTo(0);
            });
            _search.RegisterCallback<KeyDownEvent>(OnSearchKey, TrickleDown.TrickleDown);
            _hint = Kit.Text(T.SearchHint, "field__hint");
            _hint.pickingMode = PickingMode.Ignore;
            _clear = Kit.IconPress(Glyph.Close, T.ClearSearch, "btn btn--quiet btn--icon", ClearSearch).Named("search-clear");
            _searchRow = Kit.Box("search", new Icon(Glyph.Search), Kit.Box("field__row", _search, _hint), _clear).Framing(_search);

            _scroll = new Scroll(at =>
            {
                Ui.ListScroll = at;
                Watch();
            }).With(_help, _empty, _grid);
            _scroll.contentViewport.RegisterCallback<GeometryChangedEvent>(e => Arrange());
            _grid.RegisterCallback<KeyDownEvent>(OnKey);

            this.With(Kit.Box("title__row", _title, _count, Kit.Spacer(), _layout, _add), _searchRow, _scroll);
        }

        // ---- Showing ----------------------------------------------------------------------------

        public void Render()
        {
            var state = _view.State;
            var all = _view.Listed;
            var found = OutfitSearch.Filter(all, Ui.search, o => o.Name, o => o.BaseName);
            var groups = found.Select(o => o.Group).Distinct().ToList();
            int outfits = all.Select(o => o.Group).Distinct().Count();

            _title.text = Ui.page == StudioPage.New ? T.PageNew : T.PageOutfits;
            _count.text = all.Count == 0 ? "" : groups.Count < outfits ? $"{groups.Count} / {outfits}" : outfits.ToString();
            _layoutIcon.Glyph = Ui.asList ? Glyph.Grid : Glyph.List;
            _layout.tooltip = Ui.asList ? T.AsGallery : T.AsList;
            _layout.Show(all.Count > 0);
            _add.Show(state.HasFolder && state.Outfits.Count > 0);
            _searchRow.Show(all.Count > 0);
            _hint.Show(Ui.search.Length == 0);
            _clear.Show(Ui.search.Length > 0);

            var empty = Empty(state, all, found);
            _help.Show(Ui.adding && empty == null ? Help(state) : null);
            _empty.Show(empty);
            _empty.Show(empty != null);
            _grid.Show(empty == null);

            var keys = Ui.asList ? found.Select(o => o.Name).Distinct().ToList() : groups;   // two objects can have the same name
            if (!keys.SequenceEqual(_tiles.Select(t => t.Key)))
            {
                var old = _tiles.ToDictionary(t => t.Key);
                _tiles.Clear();
                foreach (string key in keys) _tiles.Add(old.TryGetValue(key, out var known) ? known : new OutfitTile(_view, key));
                _grid.KeepRing(() =>
                {
                    _grid.Clear();
                    _grid.With(_tiles.ToArray());
                });
            }

            EnableInClassList("list--rows", Ui.asList);
            var places = state.Outfits.Select(o => o.Group).Distinct().ToList();   // also while searching, so the colours stay
            foreach (var tile in _tiles)
            {
                var members = all.Where(o => (Ui.asList ? o.Name : o.Group) == tile.Key).ToList();
                tile.Render(members, Ui.asList, places.IndexOf(members[0].Group));
            }
            // The whole gallery is one stop for the Tab key, the arrow keys move inside it.
            if (_tiles.Count > 0 && !_tiles.Any(t => t.IsSelected)) _tiles[0].tabIndex = 0;
            Arrange();
            if (_scroll.At != Ui.ListScroll) _scroll.GoTo(Ui.ListScroll);   // the other page, or another avatar
            Watch();   // another one may be selected
        }

        public void ShowProgress()
        {
            foreach (var tile in _tiles) tile.ShowProgress();
        }

        private void Arrange()
        {
            float width = _scroll.contentViewport.layout.width - SCROLLBAR;
            if (float.IsNaN(width) || width <= 0) return;

            int columns = Ui.asList ? 1 : Mathf.Max(1, Mathf.FloorToInt((width + GAP) / (NARROWEST + GAP)));
            float tile = Mathf.Floor((width - GAP * (columns - 1)) / columns);
            float art = _view.ClassListContains("short") ? Mathf.Min((tile - 16) * 0.5f, 100) : Mathf.Min((tile - 16) * 0.72f, 180);
            var fit = (columns, tile, Mathf.Round(art));
            if (fit != _fit) KeepInView();
            _fit = fit;

            int lastRow = (_tiles.Count - 1) / columns;
            for (int i = 0; i < _tiles.Count; i++)
                _tiles[i].Fit(tile, _fit.art, (i + 1) % columns == 0 ? 0 : GAP, Ui.asList || i / columns == lastRow ? 0 : GAP);
        }

        /// <summary>Remembers what somebody is looking at: the selected outfit if it can be seen, otherwise the first
        /// that can, for as long as it can. It has to be known before Unity puts the outfits elsewhere.</summary>
        private void Watch()
        {
            if (_rearranging || !_scroll.InPlace) return;
            float from = _scroll.At - _grid.layout.y, to = from + _scroll.contentViewport.layout.height;
            bool Seen(OutfitTile t) => t.layout.yMin >= from - 1 && t.layout.yMax <= to + 1;
            if (Current is OutfitTile current && Seen(current)) _watched = current;
            else if (!_tiles.Contains(_watched) || !Seen(_watched)) _watched = _tiles.FirstOrDefault(Seen) ?? _tiles.FirstOrDefault(t => t.layout.yMax > from);
            if (_watched != null) _watchedAt = _watched.layout.y - from;
        }

        /// <summary>The outfits are about to get another size or other neighbours.</summary>
        private void KeepInView()
        {
            if (_rearranging || _watched == null) return;
            _rearranging = true;
            this.OnceInPlace(() =>
            {
                _rearranging = false;
                float height = _scroll.contentViewport.layout.height;
                if (!(height > 0)) _fit = default;   // hidden by now: once it is shown again
                else if (_tiles.Contains(_watched))
                    _scroll.GoTo(_grid.layout.y + _watched.layout.y - Mathf.Clamp(_watchedAt, 0, Mathf.Max(0, height - _watched.layout.height)));
            });
        }

        // ---- Nothing to show: what is missing, and the next step -------------------------------

        private VisualElement Empty(StudioState state, List<StudioOutfit> all, List<StudioOutfit> found)
        {
            if (!state.HasAvatar && state.Avatars.Count == 0)
                return Welcome(SharkyPose.Resting, T.NoAvatarTitle, T.NoAvatarText,
                    Kit.Press(T.MenuRescan, "btn btn--primary", _view.Do.Rescan).Named("empty-1"));
            if (!state.HasAvatar)
                return Welcome(SharkyPose.Curious, T.PickAvatarTitle, T.PickAvatarText,
                    state.Avatars.Select((a, i) => (VisualElement)Kit.Press(a.name, "btn", () => _view.Do.SelectAvatar(a.id)).Named("empty-" + i)).ToArray());
            if (!state.HasFolder)
                return Welcome(SharkyPose.Curious, T.NoFolderTitle(state.FolderName), T.NoFolderText(state.ItemsFolderName),
                    Kit.Press(T.CreateFolder(state.FolderName), "btn btn--primary", _view.Do.CreateFolder, Glyph.Plus).Named("empty-1"));
            if (state.Outfits.Count == 0)
                return Welcome(SharkyPose.Curious, T.NoOutfitsTitle, T.HowToAdd(state.FolderName),
                    Kit.Press(T.ShowFolder(state.FolderName), "btn btn--primary", _view.Do.ShowFolder, Glyph.Locate).Named("empty-1"));
            if (all.Count == 0)
                return Welcome(SharkyPose.Alert, T.AllSetUpTitle, T.AllSetUpText + "\n" + T.HowToAdd(state.FolderName),
                    Kit.Press(T.ShowFolder(state.FolderName), "btn", _view.Do.ShowFolder, Glyph.Locate).Named("empty-1"));
            if (found.Count == 0)
                return Welcome(SharkyPose.LookingClosely, T.NothingFound(Ui.search.Trim()), "",
                    Kit.Press(T.ClearSearch, "btn", ClearSearch).Named("empty-1"));
            return null;
        }

        private static VisualElement Welcome(SharkyPose pose, string title, string text, params VisualElement[] actions) =>
            Kit.Box("welcome",
                new Sharky { Pose = pose }.Class("sharky--large"),
                Kit.Text(title, "welcome__title"),
                text.Length > 0 ? Kit.Text(text, "welcome__text") : null,
                Kit.Box("welcome__actions", actions));

        private VisualElement Help(StudioState state) =>
            Kit.Block(Tone.Action, Glyph.Info, T.AddOutfit, T.HowToAdd(state.FolderName),
                Kit.Press(T.ShowFolder(state.FolderName), "btn", _view.Do.ShowFolder, Glyph.Locate).Named("help-show"),
                Kit.Press(T.Close, "btn btn--quiet", ToggleHelp).Named("help-close"));

        private void ToggleHelp()
        {
            Ui.adding = !Ui.adding;
            _view.Render();
            if (Ui.adding) _scroll.GoTo(0);   // it stands above the outfits
        }

        private void ToggleLayout()
        {
            Ui.asList = !Ui.asList;
            _watched = null;
            _view.Render();
            _scroll.Reveal(Current);
        }

        // ---- Search and keys --------------------------------------------------------------------

        public void ClearSearch()
        {
            _search.value = "";   // also reports the change
            _search.Focus();
        }

        private void OnSearchKey(KeyDownEvent e)
        {
            if (e.keyCode == KeyCode.Escape && Ui.search.Length > 0) ClearSearch();
            else if (e.keyCode == KeyCode.DownArrow && _tiles.Count > 0) FocusSelected();
            else return;
            e.StopPropagation();
        }

        public void FocusSelected()
        {
            Current?.Focus();
            _scroll.Reveal(Current);
        }

        /// <summary>The selected outfit, or the first one if a search hides that.</summary>
        private OutfitTile Current => _tiles.FirstOrDefault(t => t.IsSelected) ?? _tiles.FirstOrDefault();

        private void OnKey(KeyDownEvent e)
        {
            int at = _tiles.FindIndex(t => t == e.target);
            if (at < 0) return;
            int to;
            switch (e.keyCode)
            {
                case KeyCode.LeftArrow:  to = Ui.asList ? -1 : at - 1; break;
                case KeyCode.RightArrow: to = Ui.asList ? -1 : at + 1; break;
                case KeyCode.UpArrow:    to = at - _fit.columns; break;
                case KeyCode.DownArrow:  to = at + _fit.columns; break;
                case KeyCode.Home:       to = 0; break;
                case KeyCode.End:        to = _tiles.Count - 1; break;
                case KeyCode.Space:      _tiles[at].ToggleQueued(); e.StopPropagation(); return;
                case KeyCode.Return:
                case KeyCode.KeypadEnter:
                    _tiles[at].Select(true);
                    _view.FocusDetail();
                    e.StopPropagation();
                    return;
                default: return;
            }
            e.StopPropagation();
            if (to < 0 || to >= _tiles.Count) return;
            _tiles[to].Select(false);
            FocusSelected();
        }
    }

    internal sealed class OutfitTile : VisualElement
    {
        private const int TINTS = 6;

        private readonly StudioView _view;
        private readonly VisualElement _art = Kit.Box("tile__art", new Icon(Glyph.Hanger, "tile__hanger"));
        private readonly Label _name = Kit.Text("", "tile__name");
        private readonly StatusTag _status = new StatusTag("tile__status");
        private readonly Label _variants = Kit.Text("", "tile__variants");
        private readonly VisualElement _new, _inScene;
        private readonly Tick _tick;
        private readonly Bar _bar = new Bar("tile__bar");
        private List<StudioOutfit> _members = new List<StudioOutfit>();
        private bool _row;

        /// <summary>The outfit, or in the list the single entry, this tile stands for.</summary>
        public readonly string Key;
        public bool IsSelected { get; private set; }

        public OutfitTile(StudioView view, string key)
        {
            _view = view;
            Key = key;
            this.Class("tile");
            focusable = true;

            _new = Kit.Text(view.T.New, "pill").Tip(view.T.NewAvatar);
            _inScene = new Icon(Glyph.Locate, "tile__scene").Tip(view.T.InScene);
            _inScene.pickingMode = PickingMode.Position;   // for its tooltip
            _tick = new Tick(null, ToggleQueued) { focusable = false };   // the Space key does it from the tile
            _tick.RegisterCallback<ClickEvent>(e => e.StopPropagation());

            this.With(_art, Kit.Box("tile__text", _name, Kit.Box("tile__line", _status, _variants)),
                Kit.Box("tile__marks", _inScene, _new), _tick, _bar);
            RegisterCallback<ClickEvent>(e => Select(true));
        }

        public void Select(bool open)
        {
            var now = _members.FirstOrDefault(o => o.Name == _view.Ui.selected) ?? _members.First();
            _view.Select(now.Name, open);
        }

        public void ToggleQueued()
        {
            if (_view.State.Busy) return;
            _view.Do.SetQueued(_members.Select(o => o.Name).ToList(), !_members.All(o => o.Queued));
        }

        /// <param name="place">Among all outfits. Neighbours get different colours.</param>
        public void Render(List<StudioOutfit> members, bool row, int place)
        {
            var t = _view.T;
            var state = _view.State;
            _members = members;
            _row = row;
            var first = members[0];
            int variants = members.Count(o => o.IsVariant);

            IsSelected = members.Any(o => o.Name == _view.Ui.selected);
            tabIndex = IsSelected ? 0 : -1;
            EnableInClassList("tile--row", row);
            EnableInClassList("tile--card", !row);
            EnableInClassList("tile--variant", row && first.IsVariant);
            EnableInClassList("is-selected", IsSelected);
            for (int i = 0; i < TINTS; i++) _art.EnableInClassList("tint--" + i, i == place % TINTS);

            _name.text = row ? first.ShortName : Key;
            _name.tooltip = Key;   // long names are cut off
            _variants.text = row || variants == 0 ? "" : t.Variants(variants);
            _status.Set(members.Select(o => Kit.Standing(o, state)).OrderByDescending(s => Urgency(s.tone)).First());
            _new.Show(members.Any(o => o.IsNew));
            _inScene.Show(members.Any(o => o.ActiveInScene));

            _tick.Set(members.All(o => o.Queued), members.Any(o => o.Queued));
            _tick.tooltip = members.All(o => o.Queued) ? t.Unqueue : t.Queue(members.Count);
            _tick.SetEnabled(!state.Busy);

            var picture = _view.Do.Preview(first.Name, out bool cutOut);
            _art.style.backgroundImage = picture != null ? new StyleBackground(picture) : new StyleBackground(StyleKeyword.None);
            _art.EnableInClassList("has-picture", picture != null);
            _art.EnableInClassList("is-cutout", cutOut);
            ShowProgress();
        }

        public void ShowProgress()
        {
            var now = _view.State.RunActive ? _view.State.Run.InProgress : null;
            bool here = now != null && now.stage != UploadStage.Queued && _members.Any(o => o.Upload == now);
            _bar.Show(here);
            if (here) _bar.Set(_view.State.Progress);
        }

        /// <summary>The most urgent of an outfit's variants speaks for all of them.</summary>
        private static int Urgency(Tone tone) =>
            tone == Tone.Action ? 5 : tone == Tone.Error ? 4 : tone == Tone.Warning ? 3 : tone == Tone.Neutral ? 2 : 1;

        public void Fit(float width, float art, float right, float below)
        {
            style.width = width;
            style.marginRight = right;
            style.marginBottom = below;
            _art.style.height = _row ? StyleKeyword.Null : new StyleLength(art);
        }
    }
}
