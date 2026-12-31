// ============================================================
//  VRC Outfit Batch Uploader — small building blocks of the view
// ============================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal static class Kit
    {
        public static T Class<T>(this T element, string classes) where T : VisualElement
        {
            foreach (string name in classes.Split(' '))
                if (name.Length > 0) element.AddToClassList(name);
            return element;
        }

        public static T Named<T>(this T element, string name) where T : VisualElement
        {
            element.name = name;
            return element;
        }

        public static T Tip<T>(this T element, string text) where T : VisualElement
        {
            element.tooltip = text;
            return element;
        }

        /// <summary>Gives the element this class while it is narrower. The width of the window would say little,
        /// because two sides can share it.</summary>
        public static T Below<T>(this T element, float width, string name) where T : VisualElement
        {
            element.RegisterCallback<GeometryChangedEvent>(e => element.EnableInClassList(name, e.newRect.width < width));
            return element;
        }

        /// <summary>For a change that puts something from this element in another place. Unity leaves it the focus,
        /// but takes the ring, so nobody would see any more where the keyboard is.</summary>
        public static void KeepRing(this VisualElement element, Action change)
        {
            var focused = element.focusController?.focusedElement as VisualElement;
            bool inside = focused != null && element.Contains(focused);
            change();
            if (!inside) return;
            element.schedule.Execute(() =>   // until then the focus may be on its way to something else
            {
                if (element.focusController?.focusedElement != focused) return;
                focused.Blur();
                focused.Focus();
            });
        }

        /// <summary>Does this as soon as everything has its place. What is only scheduled mostly runs before Unity
        /// lays out the latest changes. Asking what is under the pointer makes it do that at once.</summary>
        public static void OnceInPlace(this VisualElement element, Action action) => element.schedule.Execute(() =>
        {
            element.panel.Pick(default);
            action();
        });

        /// <summary>Adds children. Nulls are skipped, so optional parts can be written inline.</summary>
        public static T With<T>(this T parent, params VisualElement[] children) where T : VisualElement
        {
            foreach (var child in children)
                if (child != null) parent.Add(child);
            return parent;
        }

        public static VisualElement Box(string classes, params VisualElement[] children) =>
            new VisualElement().Class(classes).With(children);

        public static VisualElement Spacer() => Box("spacer");
        public static VisualElement Divider() => Box("divider");

        /// <summary>Names and SDK messages are shown as they are, never read as formatting.</summary>
        public static Label Text(string text, string classes = "") =>
            new Label(text) { enableRichText = false }.Class(classes);

        /// <summary>A button with a text and optional icons. Its look comes from the style sheet alone.</summary>
        public static Button Press(string text, string classes, Action action, Glyph? before = null, Glyph? after = null)
        {
            var button = new Button(action);
            button.RemoveFromClassList(Button.ussClassName);
            if (before != null) button.Add(new Icon(before.Value, text != null ? "btn__before" : ""));
            if (text != null)   button.Add(Text(text, "btn__text"));
            if (after != null)  button.Add(new Icon(after.Value, "btn__after"));
            return button.Class(classes);
        }

        /// <summary>A button that is only an icon. The tooltip says what it does.</summary>
        public static Button IconPress(Glyph glyph, string tooltip, string classes, Action action) =>
            Press(null, classes, action, glyph).Tip(tooltip);

        /// <summary>Another text for a button made with <see cref="Press"/>.</summary>
        public static void SetText(this Button button, string text) => button.Q<Label>(className: "btn__text").text = text;

        /// <summary>A coloured block: sign and title, an explanation, and what can be done about it.</summary>
        public static VisualElement Block(Tone tone, Glyph glyph, string title, string text, params VisualElement[] actions)
        {
            var row = Box("block__actions").With(actions);
            return Box("block " + ToneClass(tone),
                Box("block__head", new Icon(glyph), Text(title, "block__title")),
                string.IsNullOrEmpty(text) ? null : Text(text, "block__text"),
                row.childCount > 0 ? row : null);
        }

        public static void Show(this VisualElement element, bool visible) =>
            element.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        public static T Enabled<T>(this T element, bool enabled) where T : VisualElement
        {
            element.SetEnabled(enabled);
            return element;
        }

        /// <summary>The frame around an input lights up with it. A style sheet cannot ask what is inside.</summary>
        public static VisualElement Framing(this VisualElement frame, TextField input)
        {
            input.RegisterCallback<FocusInEvent>(e => frame.AddToClassList("has-focus"));
            input.RegisterCallback<FocusOutEvent>(e => frame.RemoveFromClassList("has-focus"));
            return frame;
        }

        public static void SetTone(this VisualElement element, Tone tone)
        {
            foreach (Tone t in Enum.GetValues(typeof(Tone)))
                element.EnableInClassList(ToneClass(t), t == tone);
        }

        public static string ToneClass(Tone tone) => "tone--" + tone.ToString().ToLowerInvariant();

        public static Color Hex(int rgb) =>
            new Color((rgb >> 16 & 255) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f);

        public static Tone ToneOf(CheckSeverity severity) =>
            severity == CheckSeverity.Blocking ? Tone.Error : severity == CheckSeverity.Warning ? Tone.Warning :
            severity == CheckSeverity.Ok ? Tone.Success : Tone.Neutral;

        public static Glyph GlyphOf(CheckSeverity severity) =>
            severity == CheckSeverity.Blocking ? Glyph.Problem : severity == CheckSeverity.Warning ? Glyph.Warning :
            severity == CheckSeverity.Ok ? Glyph.Check : Glyph.Info;

        // ---- Where an outfit or an upload stands, in the same words and signs everywhere ----------------

        public static (Glyph glyph, string text, Tone tone) Standing(StudioOutfit o, StudioState state)
        {
            var t = state.Texts;
            if (o.Upload != null) return Standing(o.Upload, state.Run, t);
            if (state.Checking == o.Name) return (Glyph.Search, t.Status(new WorkspaceStatus { Kind = StatusKind.Checking }), Tone.Action);

            var status = o.Status;
            if (status.Kind == StatusKind.ActionRequired) return (Glyph.Problem, t.Problems(status.Number), Tone.Error);
            if (o.Freshness == Freshness.Stale)           return (Glyph.OutOfDate, t.CheckAgain, Tone.Neutral);
            if (o.Freshness == Freshness.Missing)         return (Glyph.Unchecked, t.NotChecked, Tone.Neutral);
            if (!o.Sdk.Known)                             return (Glyph.Unclear, t.NotCheckable, Tone.Warning);
            if (status.Kind == StatusKind.ReviewWarnings) return (Glyph.Warning, t.Warnings(status.Number), Tone.Warning);
            return (Glyph.Check, t.Status(status), Tone.Success);
        }

        public static (Glyph glyph, string text, Tone tone) Standing(UploadItem item, UploadRun run, Texts t)
        {
            // "Uploaded" is only said about something VRChat has.
            string text = run.simulated && item.outcome == UploadOutcome.Confirmed ? t.SimulatedUpload : t.Stage(item);
            if (!item.IsDone)
            {
                if (!run.active || run.InProgress != item)  return (Glyph.Waiting, text, Tone.Neutral);
                if (item.stage == UploadStage.Waiting)      return (Glyph.Waiting, text, Tone.Warning);
                return (item.stage == UploadStage.Queued ? Glyph.Waiting : Glyph.Swimming, text, Tone.Action);
            }
            switch (item.outcome)
            {
                case UploadOutcome.Confirmed: return (Glyph.Check, text, Tone.Success);
                case UploadOutcome.Failed:
                case UploadOutcome.Blocked:   return (Glyph.Problem, text, Tone.Error);
                case UploadOutcome.Unclear:   return (Glyph.Unclear, text, Tone.Warning);
                default:                      return (Glyph.Skipped, text, Tone.Neutral);
            }
        }
    }

    /// <summary>What an element shows beyond its text and classes, for <see cref="Live"/>.</summary>
    internal interface IShowsMore { string Shown { get; } }

    /// <summary>Content that is described anew on every change, but only replaced when something visible
    /// differs. The button under the pointer, the focus and the input stay while the rest updates.</summary>
    internal sealed class Live : VisualElement
    {
        private string _shown = "";
        private string _waiting;   // should have the focus again, but could not be used at that moment
        private int _place;        // where it was among the buttons, in case it is gone for good

        public Live(string classes = "") => this.Class(classes);

        /// <summary>Returns true when the content was replaced. Null empties it.</summary>
        /// <param name="passing">Something else follows in a moment. The focus waits for that.</param>
        public bool Show(VisualElement content, bool passing = false)
        {
            var description = new StringBuilder();
            if (content != null) Describe(content, description);
            if (description.ToString() == _shown) return false;
            _shown = description.ToString();

            string focused = NameOfFocused();
            if (focused != null)     _place = Buttons(this).ToList().FindIndex(b => b == focusController.focusedElement);
            else if (NobodyHasFocus) focused = _waiting;
            _waiting = null;
            Clear();
            if (content == null) return true;
            Add(content);
            if (focused == null) return true;

            // Whoever works with the keyboard stays where they were, also when the button they pressed is gone.
            var target = this.Q(focused) ?? (passing ? null : NearestTo(_place));
            if (target != null && target.canGrabFocus) target.Focus();
            else
            {
                Focus();   // the view as a whole gets it
                _waiting = focused;
            }
            return true;
        }

        private VisualElement NearestTo(int place)
        {
            var buttons = Buttons(this).Where(b => b.canGrabFocus).ToList();
            return buttons.Count == 0 ? null : buttons[Mathf.Clamp(place, 0, buttons.Count - 1)];
        }

        private static IEnumerable<Button> Buttons(VisualElement e)
        {
            if (e is Button button) yield return button;
            foreach (var child in e.Children())
                foreach (var inside in Buttons(child)) yield return inside;
        }

        private bool NobodyHasFocus => focusController != null && (focusController.focusedElement ?? this) is VisualElement e && (e == this || e is StudioView);

        private string NameOfFocused()
        {
            var element = focusController?.focusedElement as VisualElement;
            if (element == null || !Contains(element)) return null;
            for (; element != this; element = element.parent)
                if (!string.IsNullOrEmpty(element.name) && !element.name.StartsWith("unity-")) return element.name;
            return null;
        }

        private static void Describe(VisualElement e, StringBuilder into)
        {
            into.Append(e.GetType().Name).Append('|').Append(e.name).Append('|').Append(string.Join(" ", e.GetClasses()))
                .Append('|').Append(e.tooltip).Append('|').Append(e.enabledSelf);
            if (e is TextElement text) into.Append('|').Append(text.text);
            if (e is IShowsMore more) { into.Append('|').Append(more.Shown).Append('\n'); return; }
            if (e.userData != null) into.Append('|').Append(RuntimeHelpers.GetHashCode(e.userData));   // what its buttons act on
            into.Append('(');
            foreach (var child in e.Children()) Describe(child, into);
            into.Append(')');
        }
    }

    /// <summary>A sign and a word in one colour. The sign differs per state, so the colour is never needed.</summary>
    internal sealed class StatusTag : VisualElement
    {
        private readonly Icon _icon = new Icon(Glyph.Unchecked);
        private readonly Label _label = Kit.Text("", "tag__text");

        public StatusTag(string classes = "") => this.Class("tag " + classes).With(_icon, _label);

        public StatusTag Set((Glyph glyph, string text, Tone tone) s)
        {
            _icon.Glyph = s.glyph;
            _label.text = s.text;
            this.SetTone(s.tone);
            return this;
        }
    }

    /// <summary>A check box: on, off, or partly on when it stands for several entries.</summary>
    internal sealed class Tick : Button
    {
        private readonly VisualElement _box = Kit.Box("tick__box", new Icon(Glyph.Check), Kit.Box("tick__part"));

        public Tick(string text, Action pressed) : base(pressed)
        {
            RemoveFromClassList(ussClassName);
            this.Class("tick").With(_box, text != null ? Kit.Text(text, "tick__text") : null);
        }

        public Tick Set(bool on, bool partly = false)
        {
            EnableInClassList("is-on", on);
            EnableInClassList("is-partly", partly && !on);
            return this;
        }
    }

    /// <summary>A bar that fills from the left. What it stands for is always written next to it. Below 0 the
    /// share is unknown.</summary>
    internal sealed class Bar : VisualElement, IShowsMore
    {
        private readonly VisualElement _fill = Kit.Box("bar__fill");
        private float _share;

        public string Shown => _share.ToString("F3");

        public Bar(string classes = "")
        {
            this.Class("bar " + classes).With(_fill);
            pickingMode = PickingMode.Ignore;
            _fill.generateVisualContent += DrawDashes;
        }

        public Bar Set(double share)
        {
            bool unknown = share < 0;
            EnableInClassList("bar--unknown", unknown);
            _share = unknown ? -1 : Mathf.Clamp01((float)share);
            _fill.style.width = Length.Percent(unknown ? 100 : _share * 100);
            _fill.MarkDirtyRepaint();
            return this;
        }

        /// <summary>Without a value, dashes over the whole length. A full bar would look like 100 %.</summary>
        private void DrawDashes(MeshGenerationContext context)
        {
            if (_share >= 0) return;
            var area = _fill.contentRect;
            var p = context.painter2D;
            p.fillColor = _fill.resolvedStyle.color;
            p.BeginPath();
            for (float x = area.xMin; x < area.xMax; x += 12)
            {
                float end = Mathf.Min(x + 6, area.xMax);
                p.MoveTo(new Vector2(x, area.yMin));
                p.LineTo(new Vector2(end, area.yMin));
                p.LineTo(new Vector2(end, area.yMax));
                p.LineTo(new Vector2(x, area.yMax));
                p.ClosePath();
            }
            p.Fill(FillRule.NonZero);
        }
    }

    /// <summary>A scroll view that stays where it was. Unity moves it to the top as soon as it is hidden, because
    /// then there is nothing left to scroll.</summary>
    internal sealed class Scroll : ScrollView
    {
        private readonly Action<float> _moved;
        private bool _going;

        public float At { get; private set; }
        public bool InPlace => !_going && contentViewport.layout.height > 0;   // neither hidden nor on its way

        /// <param name="moved">Is told every new position, to save it.</param>
        public Scroll(Action<float> moved = null) : base(ScrollViewMode.Vertical)
        {
            _moved = moved;
            mouseWheelScrollSize = 48;
            horizontalScrollerVisibility = ScrollerVisibility.Hidden;   // otherwise it appears as soon as anything stands out, also an empty margin
            verticalScroller.valueChanged += v =>
            {
                if (InPlace) Remember(v);   // otherwise nobody scrolled
            };
            contentViewport.RegisterCallback<GeometryChangedEvent>(e =>
            {
                if (!(e.oldRect.height > 0)) GoTo(At);   // shown again
            });
            // Whoever scrolls meanwhile has the last word.
            RegisterCallback<WheelEvent>(e => _going = false, TrickleDown.TrickleDown);
            verticalScroller.RegisterCallback<PointerDownEvent>(e => _going = false, TrickleDown.TrickleDown);
        }

        public void GoTo(float at)
        {
            _going = true;
            Remember(at);
            scrollOffset = new Vector2(0, at);   // already now, so it is not seen elsewhere for a moment
            this.OnceInPlace(() =>
            {
                if (!_going) return;
                scrollOffset = new Vector2(0, At);
                _going = false;
                if (InPlace) Remember(scrollOffset.y);   // it may not go that far
            });
        }

        /// <summary>Goes just as far as it takes to see this part of the content.</summary>
        public void Reveal(VisualElement part) => this.OnceInPlace(() =>
        {
            if (part == null || !contentContainer.Contains(part)) return;
            _going = false;
            ScrollTo(part);
            if (InPlace) Remember(scrollOffset.y);
        });

        private void Remember(float at)
        {
            At = at;
            _moved?.Invoke(at);
        }
    }

    /// <summary>A text field whose unfinished input is kept outside of it, so it is still there when the
    /// view is rebuilt, another outfit is looked at or Unity reloads its scripts.</summary>
    internal sealed class DraftField : VisualElement, IShowsMore
    {
        private readonly TextField _field = new TextField { selectAllOnMouseUp = false };
        private readonly Label _hint;
        private readonly Label _problem = Kit.Text("", "field__problem tone--error");
        private readonly StudioUi _ui;
        private readonly string _key, _saved;
        private readonly Func<string, string> _commit;

        public string Shown => _key + "|" + _saved;

        /// <param name="commit">Takes the input over. Returns null, or why it cannot be used.</param>
        /// <param name="onLeave">Also take it over when the field is left, not only with Enter.</param>
        public DraftField(string key, string saved, string hint, StudioUi ui, Func<string, string> commit, bool onLeave)
        {
            _key = key; _saved = saved; _ui = ui; _commit = commit;
            _hint = Kit.Text(hint, "field__hint");
            _hint.pickingMode = PickingMode.Ignore;
            _field.name = key;

            this.Class("field").With(Kit.Box("field__row", _field, _hint).Framing(_field), _problem);
            Fill(ui.Draft(key) ?? saved);

            _field.RegisterValueChangedCallback(e =>
            {
                _ui.SetDraft(_key, e.newValue == _saved ? null : e.newValue);
                _hint.Show(e.newValue.Length == 0);
                _problem.Show(false);
            });
            _field.RegisterCallback<KeyDownEvent>(e =>
            {
                bool enter = e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter;
                bool undo = e.keyCode == KeyCode.Escape && _ui.Draft(_key) != null;
                if (!enter && !undo) return;
                e.StopPropagation();   // the text field itself would go on with an element that may be gone by then
                if (enter) Commit();
                else
                {
                    _ui.SetDraft(_key, null);
                    Fill(_saved);
                }
            }, TrickleDown.TrickleDown);
            // Being removed from the window also ends the focus. That is not a decision to save.
            if (onLeave) _field.RegisterCallback<FocusOutEvent>(e => { if (panel != null && _ui.Draft(_key) != null) Commit(); });
        }

        private void Fill(string text)
        {
            _field.SetValueWithoutNotify(text);
            _hint.Show(text.Length == 0);
            _problem.Show(false);
        }

        public void Commit()
        {
            string problem = _commit(_field.value.Trim());
            if (problem == null) _ui.SetDraft(_key, null);
            else
            {
                _problem.text = problem;
                _problem.Show(true);
            }
        }
    }
}
