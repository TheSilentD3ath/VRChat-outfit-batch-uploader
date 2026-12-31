// ============================================================
//  A small stand-in for the parts of Unity that Editor/Studio uses
//
//  It lets the real view code run without Unity. Events, focus,
//  disabled elements and scrolling follow what Unity 2022.3 does.
//  Layout and drawing are left to a browser: Html() describes the
//  elements, Boxes() takes back their places.
//  It is not Unity. What it shows still has to be seen in Unity.
// ============================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace UnityEngine
{
    public class SerializeField : Attribute { }

    public class Object { }
    public class Texture2D : Object { public string Url; }

    public struct Vector2 : IEquatable<Vector2>
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public static Vector2 zero => default;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float f) => new Vector2(a.x * f, a.y * f);
        public static Vector2 operator /(Vector2 a, float f) => new Vector2(a.x / f, a.y / f);
        public static bool operator ==(Vector2 a, Vector2 b) => a.Equals(b);
        public static bool operator !=(Vector2 a, Vector2 b) => !a.Equals(b);
        public bool Equals(Vector2 o) => x == o.x && y == o.y;
        public override bool Equals(object o) => o is Vector2 v && Equals(v);
        public override int GetHashCode() => (x, y).GetHashCode();
    }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float width, float height) { this.x = x; this.y = y; this.width = width; this.height = height; }
        public float xMin => x;
        public float xMax => x + width;
        public float yMin => y;
        public float yMax => y + height;
        public Vector2 center => new Vector2(x + width / 2, y + height / 2);
        public Vector2 size => new Vector2(width, height);
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color clear => default;
        /// <summary>Not Unity: the text colour of the element, whatever the browser works it out to be.</summary>
        public static readonly Color Current = new Color(-1, -1, -1);
        public static bool operator ==(Color a, Color b) => (a.r, a.g, a.b, a.a) == (b.r, b.g, b.b, b.a);
        public static bool operator !=(Color a, Color b) => !(a == b);
        public override bool Equals(object o) => o is Color c && this == c;
        public override int GetHashCode() => (r, g, b, a).GetHashCode();
        public string Css => this == Current ? "currentColor" : a == 0 ? "none"
            : $"rgb({Math.Round(r * 255)},{Math.Round(g * 255)},{Math.Round(b * 255)})";
    }

    public static class Mathf
    {
        public const float Deg2Rad = (float)(Math.PI / 180);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static float Clamp(float f, float min, float max) => Math.Max(min, Math.Min(max, f));
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Clamp(int v, int min, int max) => Math.Max(min, Math.Min(max, v));
        public static float Clamp01(float f) => Math.Max(0, Math.Min(1, f));
        public static float Round(float f) => (float)Math.Round(f);
        public static float Floor(float f) => (float)Math.Floor(f);
        public static int FloorToInt(float f) => (int)Math.Floor(f);
    }

    public enum KeyCode
    {
        None, Return, KeypadEnter, Escape, Space, Tab, Backspace, LeftArrow, RightArrow, UpArrow, DownArrow, Home, End, Other
    }
}

namespace UnityEngine.UIElements
{
    public enum PickingMode { Position, Ignore }
    public enum DisplayStyle { Flex, None }
    public enum StyleKeyword { Undefined, Null, Auto, None, Initial }
    public enum TrickleDown { NoTrickleDown, TrickleDown }
    public enum ScrollViewMode { Vertical }
    public enum ScrollerVisibility { Auto, AlwaysVisible, Hidden }
    public enum FillRule { NonZero, OddEven }
    public enum LineCap { Butt, Round }
    public enum LineJoin { Miter, Bevel, Round }

    public struct Angle
    {
        public float Value;
        public static Angle Degrees(float v) => new Angle { Value = v };
    }

    public struct Length
    {
        public float value;
        public bool percent;
        public static Length Percent(float v) => new Length { value = v, percent = true };
        public static implicit operator Length(float v) => new Length { value = v };
        public override string ToString() => value.ToString("0.###", CultureInfo.InvariantCulture) + (percent ? "%" : "px");
    }

    public struct StyleLength
    {
        internal string Css;   // null = not set
        public StyleLength(float v) { Css = ((Length)v).ToString(); }
        public static implicit operator StyleLength(float v) => new StyleLength(v);
        public static implicit operator StyleLength(Length v) => new StyleLength { Css = v.ToString() };
        public static implicit operator StyleLength(StyleKeyword v) => new StyleLength { Css = v == StyleKeyword.Auto ? "auto" : null };
    }

    public struct StyleBackground
    {
        internal Texture2D Texture;
        public StyleBackground(Texture2D texture) { Texture = texture; }
        public StyleBackground(StyleKeyword keyword) { Texture = null; }
    }

    public sealed class InlineStyle
    {
        public DisplayStyle display;
        public StyleLength width, height, marginRight, marginBottom, flexGrow;
        public StyleBackground backgroundImage;
    }

    public sealed class ResolvedStyle { public Color color => Color.Current; }

    // ---- Events ---------------------------------------------------------------------------------

    public abstract class EventBase
    {
        public VisualElement target, currentTarget;
        internal bool Stopped, StoppedAtOnce;
        internal virtual bool Travels => true;
        internal virtual bool SkipsDisabled => false;
        public void StopPropagation() => Stopped = true;
        public void StopImmediatePropagation() => Stopped = StoppedAtOnce = true;
    }

    public sealed class KeyDownEvent : EventBase
    {
        public KeyCode keyCode;
        public char character;
        public bool shiftKey;
        internal override bool SkipsDisabled => true;
    }
    public sealed class NavigationSubmitEvent : EventBase { internal override bool SkipsDisabled => true; }
    public sealed class PointerDownEvent : EventBase { internal override bool SkipsDisabled => true; }
    public sealed class MouseUpEvent : EventBase { internal override bool SkipsDisabled => true; }
    public sealed class ClickEvent : EventBase { internal override bool SkipsDisabled => true; }
    public sealed class FocusInEvent : EventBase { }
    public sealed class FocusOutEvent : EventBase { }
    public sealed class FocusEvent : EventBase { internal override bool Travels => false; }
    public sealed class BlurEvent : EventBase { internal bool ToNobody; internal override bool Travels => false; }
    public sealed class GeometryChangedEvent : EventBase { public Rect oldRect, newRect; internal override bool Travels => false; }
    public sealed class ChangeEvent<T> : EventBase { public T previousValue, newValue; }
    public sealed class AttachToPanelEvent : EventBase { public Panel destinationPanel; internal override bool Travels => false; }
    public sealed class DetachFromPanelEvent : EventBase { public Panel originPanel; internal override bool Travels => false; }

    public interface IVisualElementScheduledItem { IVisualElementScheduledItem StartingIn(long ms); }

    public sealed class Scheduler
    {
        private readonly VisualElement _of;
        internal Scheduler(VisualElement of) { _of = of; }

        internal sealed class Item : IVisualElementScheduledItem
        {
            internal VisualElement Of; internal Action Run; internal long Delay; internal long? Due;
            public IVisualElementScheduledItem StartingIn(long ms) { Delay = ms; Due = null; return this; }
        }

        public IVisualElementScheduledItem Execute(Action run)
        {
            var item = new Item { Of = _of, Run = run };
            Panel.Scheduled.Add(item);
            return item;
        }
    }

    // ---- Elements -------------------------------------------------------------------------------

    public class VisualElement
    {
        private static int _ids;
        internal readonly int Id = ++_ids;
        internal readonly List<VisualElement> Kids = new List<VisualElement>();
        internal VisualElement Up;
        private readonly List<string> _classes = new List<string>();
        private readonly List<(Type type, Delegate call, bool down)> _callbacks = new List<(Type, Delegate, bool)>();
        internal Panel RootOf;          // only for the outermost element
        internal Rect World;
        internal float[] Inset = new float[4];   // left, top, right, bottom: border and padding
        internal bool Placed;
        internal string ExtraCss = "";
        internal bool Moved;
        internal Rect OldRect;

        public string name = "", tooltip = "";
        public object userData;
        public PickingMode pickingMode = PickingMode.Position;
        public bool focusable;
        public int tabIndex;
        public bool enabledSelf { get; private set; } = true;
        public readonly InlineStyle style = new InlineStyle();
        public readonly ResolvedStyle resolvedStyle = new ResolvedStyle();
        public Action<MeshGenerationContext> generateVisualContent;
        public Scheduler schedule => new Scheduler(this);

        public Panel panel { get { var e = this; while (e.Up != null) e = e.Up; return e.RootOf; } }
        public FocusController focusController => panel?.Focus;
        public VisualElement parent => Up;
        protected virtual VisualElement Content => this;
        internal bool EnabledHere { get { for (var e = this; e != null; e = e.Up) if (!e.enabledSelf) return false; return true; } }
        internal bool HiddenByStyle;   // display: none from the style sheet, as resolvedStyle would tell
        internal bool LostRing;        // moved to another place: may still have the focus, but no longer looks like it
        internal bool Displayed { get { for (var e = this; e != null; e = e.Up) if (e.style.display == DisplayStyle.None || e.HiddenByStyle) return false; return true; } }
        public bool canGrabFocus => CanGrabFocus;
        internal bool CanGrabFocus => focusable && EnabledHere && style.display != DisplayStyle.None && !HiddenByStyle;

        public Rect worldBound => World;
        public Rect layout => Placed ? new Rect(World.x - (Up?.World.x ?? 0), World.y - (Up?.World.y ?? 0), World.width, World.height)
                                     : new Rect(float.NaN, float.NaN, float.NaN, float.NaN);
        public Rect contentRect => new Rect(Inset[0], Inset[1], Math.Max(0, World.width - Inset[0] - Inset[2]), Math.Max(0, World.height - Inset[1] - Inset[3]));

        // ---- Classes
        public void AddToClassList(string c) { if (!_classes.Contains(c)) _classes.Add(c); }
        public void RemoveFromClassList(string c) => _classes.Remove(c);
        public void EnableInClassList(string c, bool on) { if (on) AddToClassList(c); else RemoveFromClassList(c); }
        public bool ClassListContains(string c) => _classes.Contains(c);
        public IEnumerable<string> GetClasses() => _classes;

        // ---- Tree
        public int childCount => Content.Kids.Count;
        public IEnumerable<VisualElement> Children() => Content.Kids;
        public void Add(VisualElement child) => Insert(childCount, child);

        public void Insert(int index, VisualElement child)
        {
            if (child == null) return;
            if (child == this) throw new ArgumentException("Cannot insert element as its own child");
            child.RemoveFromHierarchy();
            if (index > Content.Kids.Count) throw new ArgumentOutOfRangeException("Index out of range: " + index);
            Content.Kids.Insert(index, child);
            child.Up = Content;
            foreach (var e in child.All()) e.LostRing = true;
            if (panel is Panel p)
                foreach (var e in child.All().Where(e => e.Listens<AttachToPanelEvent>()).ToList()) p.Now(new AttachToPanelEvent { target = e, destinationPanel = p });
        }

        public void RemoveFromHierarchy()
        {
            if (Up == null) return;
            var focus = focusController;
            if (panel is Panel p)
                foreach (var e in All().Where(e => e.Listens<DetachFromPanelEvent>()).ToList()) p.Now(new DetachFromPanelEvent { target = e, originPanel = p });
            Up.Kids.Remove(this);
            Up = null;
            focus?.ForgetIfInside(this);
        }

        public void Clear() { foreach (var kid in Content.Kids.ToList()) kid.RemoveFromHierarchy(); }
        public bool Contains(VisualElement e) { for (; e != null; e = e.Up) if (e == this) return true; return false; }
        internal IEnumerable<VisualElement> All() { yield return this; foreach (var kid in Kids) foreach (var e in kid.All()) yield return e; }

        public T Q<T>(string name = null, string className = null) where T : VisualElement =>
            All().OfType<T>().FirstOrDefault(e => (name == null || e.name == name) && (className == null || e.ClassListContains(className)));
        public VisualElement Q(string name = null, string className = null) => Q<VisualElement>(name, className);

        public void SetEnabled(bool on)
        {
            if (enabledSelf == on) return;
            enabledSelf = on;
            if (!on && focusController?.focusedElement is VisualElement f && Contains(f)) focusController.LoseFocusNow();
        }

        // ---- Events
        public void RegisterCallback<T>(Action<T> call, TrickleDown when = TrickleDown.NoTrickleDown) where T : EventBase =>
            _callbacks.Add((typeof(T), call, when == TrickleDown.TrickleDown));

        public void UnregisterCallback<T>(Action<T> call, TrickleDown when = TrickleDown.NoTrickleDown) where T : EventBase =>
            _callbacks.RemoveAll(c => c.type == typeof(T) && c.call.Equals(call) && c.down == (when == TrickleDown.TrickleDown));

        internal bool Listens<T>() => _callbacks.Any(c => c.type == typeof(T));

        internal void Handle(EventBase e, bool down)
        {
            if (e.SkipsDisabled && !EnabledHere) return;
            e.currentTarget = this;
            foreach (var (type, call, onWayDown) in _callbacks.ToList())
                if (type == e.GetType() && onWayDown == down && !e.StoppedAtOnce) call.DynamicInvoke(e);
        }

        /// <summary>What the element does by itself at the end, if nobody stopped the event before.</summary>
        internal virtual void AfterCallbacks(EventBase e) { }

        public void Blur() => focusController?.Leave(this);

        public void Focus()
        {
            if (!CanGrabFocus && Up != null) Up.Focus();
            else focusController?.Switch(CanGrabFocus ? this : null);
        }

        public void MarkDirtyRepaint() { }
    }

    public class TextElement : VisualElement
    {
        public virtual string text { get; set; } = "";
        public bool enableRichText { get; set; } = true;
        public TextElement() { AddToClassList("unity-text-element"); }
    }

    public class Label : TextElement
    {
        public Label(string text = "") { this.text = text; AddToClassList("unity-label"); }
    }

    public class Button : TextElement
    {
        public static readonly string ussClassName = "unity-button";
        private readonly Action _clicked;
        private bool _pressed;

        public Button(Action clicked = null)
        {
            _clicked = clicked;
            AddToClassList(ussClassName);
            focusable = true;
            RegisterCallback<NavigationSubmitEvent>(e => { _clicked?.Invoke(); e.StopPropagation(); });
            RegisterCallback<PointerDownEvent>(e => { _pressed = true; e.StopImmediatePropagation(); });
            RegisterCallback<MouseUpEvent>(e =>
            {
                if (!_pressed) return;
                _pressed = false;
                _clicked?.Invoke();
                e.StopPropagation();
            });
        }
    }

    public class TextField : VisualElement
    {
        internal readonly TextElement Shown = new TextElement();
        private string _value = "";
        public bool selectAllOnMouseUp = true;

        public TextField()
        {
            foreach (string c in "unity-base-field unity-base-text-field unity-text-field".Split(' ')) AddToClassList(c);
            var input = new VisualElement { name = "unity-text-input" };
            foreach (string c in "unity-base-text-field__input unity-base-text-field__input--single-line unity-base-field__input".Split(' ')) input.AddToClassList(c);
            input.Kids.Add(Shown);
            Shown.Up = input;
            Kids.Add(input);
            input.Up = this;
            focusable = true;
            RegisterCallback<NavigationSubmitEvent>(e => e.StopPropagation());
        }

        public string value
        {
            get => _value;
            set
            {
                if (_value == value) return;
                string before = _value;
                SetValueWithoutNotify(value);
                if (panel != null) panel.Send(new ChangeEvent<string> { target = this, previousValue = before, newValue = value });
            }
        }

        public void SetValueWithoutNotify(string text) { _value = text ?? ""; Shown.text = _value; }
        public void RegisterValueChangedCallback(Action<ChangeEvent<string>> call) => RegisterCallback(call);

        // Its own handling of keys comes at the target, after the callbacks on the way down.
        internal override void AfterCallbacks(EventBase e)
        {
            if (!(e is KeyDownEvent key) || !EnabledHere) return;
            if (key.keyCode == KeyCode.Tab) { focusController.Next(key.shiftKey); key.StopPropagation(); return; }
            key.StopPropagation();
            if (key.keyCode == KeyCode.Backspace && _value.Length > 0) value = _value.Substring(0, _value.Length - 1);
            if (key.character >= ' ') value = _value + key.character;
        }
    }

    public sealed class Scroller : VisualElement
    {
        internal readonly VisualElement Slider = Part("unity-base-field unity-base-slider unity-base-slider--vertical unity-slider unity-scroller__slider");
        internal readonly VisualElement Track = Part("unity-base-slider__drag-container");
        internal readonly VisualElement Dragger = Part("unity-base-slider__dragger");
        private float _value, _high = int.MaxValue;
        public event Action<float> valueChanged;

        internal Scroller()
        {
            foreach (string c in "unity-scroller unity-scroller--vertical unity-scroll-view__vertical-scroller".Split(' ')) AddToClassList(c);
            Add(Part("unity-scroller__low-button"));
            Add(Part("unity-scroller__high-button"));
            Add(Slider);
            var input = Part("unity-base-field__input unity-base-slider__input");
            Slider.Add(input);
            input.Add(Track);
            Track.Add(Part("unity-base-slider__tracker"));
            Track.Add(Part("unity-base-slider__dragger-border"));
            Track.Add(Dragger);
            style.display = DisplayStyle.None;
        }

        private static VisualElement Part(string classes)
        {
            var e = new VisualElement();
            foreach (string c in classes.Split(' ')) e.AddToClassList(c);
            return e;
        }

        public float value
        {
            get => _value;
            set
            {
                float now = Math.Max(0, Math.Min(_high, value));
                if (now == _value) return;
                _value = now;
                valueChanged?.Invoke(now);
            }
        }

        internal float High { get => _high; set { _high = Math.Max(0, value); this.value = _value; } }
    }

    public sealed class WheelEvent : EventBase { }

    public class ScrollView : VisualElement
    {
        private readonly VisualElement _inner = new VisualElement { name = "unity-content-and-vertical-scroll-container" };
        public VisualElement contentViewport { get; } = new VisualElement { name = "unity-content-viewport", pickingMode = PickingMode.Ignore };
        public VisualElement contentContainer { get; } = new VisualElement { name = "unity-content-container" };
        public Scroller verticalScroller { get; } = new Scroller();
        public ScrollerVisibility horizontalScrollerVisibility { get; set; }   // there is none, see standsOut in view.js
        public float mouseWheelScrollSize = 18;

        public ScrollView(ScrollViewMode mode)
        {
            foreach (string c in "unity-scroll-view unity-scroll-view--scroll unity-scroll-view--vertical".Split(' ')) AddToClassList(c);
            _inner.AddToClassList("unity-scroll-view__content-and-vertical-scroll-container");
            contentViewport.AddToClassList("unity-scroll-view__content-viewport");
            contentViewport.AddToClassList("unity-scroll-view__content-viewport--vertical");
            contentContainer.AddToClassList("unity-scroll-view__content-container");
            contentContainer.AddToClassList("unity-scroll-view__content-container--vertical");
            Kids.Add(_inner);
            _inner.Up = this;
            _inner.Add(contentViewport);
            contentViewport.Add(contentContainer);
            _inner.Add(verticalScroller);
            contentViewport.RegisterCallback<GeometryChangedEvent>(Fit);
            contentContainer.RegisterCallback<GeometryChangedEvent>(Fit);
            verticalScroller.valueChanged += v => Move();
        }

        protected override VisualElement Content => contentContainer;
        internal float Hidden => contentContainer.World.height - contentViewport.World.height;

        public Vector2 scrollOffset
        {
            get => new Vector2(0, verticalScroller.value);
            set { verticalScroller.value = value.y; Move(); }
        }

        private void Fit(GeometryChangedEvent e)
        {
            if (e.oldRect.size == e.newRect.size) return;
            verticalScroller.SetEnabled(Hidden > 0);
            verticalScroller.style.display = Hidden > 0.001f ? DisplayStyle.Flex : DisplayStyle.None;
            verticalScroller.High = Hidden;
            Move();
        }

        private void Move() => contentContainer.ExtraCss = $"transform:translateY({(-Math.Round(scrollOffset.y)).ToString(CultureInfo.InvariantCulture)}px);";

        /// <summary>Size and place of the handle, once the track has a size.</summary>
        internal void PlaceDragger()
        {
            float track = verticalScroller.Track.World.height;
            if (track <= 0 || contentContainer.World.height <= 0) return;
            float handle = (float)Math.Round(track * contentViewport.World.height / contentContainer.World.height);
            verticalScroller.Dragger.style.height = handle;
            float real = Math.Max(32, handle);   // min-height in the style sheet
            float top = Hidden <= 0 ? 0 : verticalScroller.value / Hidden * (track - real);
            verticalScroller.Dragger.ExtraCss = $"transform:translateY({top.ToString("0.#", CultureInfo.InvariantCulture)}px);";
        }

        public void ScrollTo(VisualElement child)
        {
            if (child == null) throw new ArgumentNullException(nameof(child));
            if (!contentContainer.Contains(child)) throw new ArgumentException("Cannot scroll to a VisualElement that's not a child of the ScrollView content-container.");
            if (Hidden <= 0) return;
            Rect view = contentViewport.World, at = child.World;
            if (at.yMin >= view.yMin && at.yMax <= view.yMax) return;
            float move;
            if (at.height > view.height)
            {
                if (view.yMin > at.yMin && at.yMax > view.yMax) return;
                move = at.yMin > view.yMin ? at.yMin - view.yMin : at.yMax - view.yMax;
            }
            else
            {
                move = at.yMax - view.yMax;
                if (move < -1) move = at.yMin - view.yMin;
            }
            verticalScroller.value += move;
            Move();
        }
    }

    // ---- Focus ----------------------------------------------------------------------------------

    public sealed class FocusController
    {
        private readonly Panel _panel;
        private VisualElement _now, _pending;
        private int _changes;
        internal FocusController(Panel panel) { _panel = panel; }

        public VisualElement focusedElement => _now?.panel == _panel ? _now : null;

        // The change only counts once its events have been handled, like in Unity.
        internal void Switch(VisualElement to)
        {
            var from = _changes > 0 ? _pending : focusedElement;
            if (from == to) return;
            _pending = to;
            _changes++;
            if (from != null) _panel.Send(new FocusOutEvent { target = from });
            if (to != null)   _panel.Send(new FocusInEvent { target = to });
            if (from != null) _panel.Send(new BlurEvent { target = from, ToNobody = to == null });
            if (to != null)   _panel.Send(new FocusEvent { target = to });
        }

        internal void Leave(VisualElement e) { if ((_changes > 0 ? _pending : focusedElement) == e) Switch(null); }
        internal void Settle(VisualElement on) { _changes--; _now = on; if (_changes == 0) _pending = null; if (on != null) on.LostRing = false; }
        internal void ForgetIfInside(VisualElement removed) { }   // focusedElement no longer returns it; coming back restores it

        internal void LoseFocusNow()
        {
            var from = focusedElement;
            _now = null;
            _panel.Now(new FocusOutEvent { target = from });
            _panel.Now(new BlurEvent { target = from });
        }

        internal List<VisualElement> Ring => _panel.Root.All().Where(e => e.CanGrabFocus && e.Displayed && e.tabIndex >= 0).ToList();

        internal void Next(bool back)
        {
            var ring = Ring;
            if (ring.Count == 0) return;
            int at = ring.IndexOf(focusedElement);
            if (at < 0 && focusedElement != null)
            {
                // Not in the ring itself: the nearest one after or before it in the tree.
                var all = _panel.Root.All().ToList();
                int here = all.IndexOf(focusedElement);
                var next = back ? ring.LastOrDefault(e => all.IndexOf(e) < here) ?? ring.Last() : ring.FirstOrDefault(e => all.IndexOf(e) > here) ?? ring.First();
                Switch(next);
                return;
            }
            Switch(ring[at < 0 ? (back ? ring.Count - 1 : 0) : (at + (back ? ring.Count - 1 : 1)) % ring.Count]);
        }
    }

    public sealed class Panel
    {
        internal static readonly List<Scheduler.Item> Scheduled = new List<Scheduler.Item>();
        public readonly VisualElement Root = new VisualElement();
        internal Action LayOutNow;
        public VisualElement visualTree => Root;
        internal readonly FocusController Focus;
        private readonly Queue<EventBase> _waiting = new Queue<EventBase>();
        private bool _dispatching;

        public Panel()
        {
            Root.RootOf = this;
            Focus = new FocusController(this);
            Root.AddToClassList("unity-imgui-container-root");
        }

        /// <summary>Like Unity, it brings the layout up to date first. Nobody asks for what is found.</summary>
        public VisualElement Pick(Vector2 point)
        {
            LayOutNow();
            return null;
        }

        internal void Send(EventBase e)
        {
            _waiting.Enqueue(e);
            if (_dispatching) return;
            _dispatching = true;
            try { while (_waiting.Count > 0) Now(_waiting.Dequeue()); }
            finally { _dispatching = false; }
        }

        internal void Now(EventBase e)
        {
            if (e is FocusEvent) Focus.Settle(e.target);
            if (e is BlurEvent blur && blur.ToNobody) Focus.Settle(null);
            var path = new List<VisualElement>();
            if (e.Travels) for (var v = e.target.Up; v != null; v = v.Up) path.Insert(0, v);
            foreach (var v in path) if (!e.Stopped) v.Handle(e, true);
            if (!e.Stopped) e.target.Handle(e, true);
            if (!e.Stopped) e.target.Handle(e, false);
            if (!e.Stopped) e.target.AfterCallbacks(e);
            path.Reverse();
            foreach (var v in path) if (!e.Stopped) v.Handle(e, false);

            if (e is PointerDownEvent) e.target.Focus();
            if (e is KeyDownEvent key)   // sent even if somebody stopped the key itself
            {
                if (key.character == '\n' || key.character == ' ') Send(new NavigationSubmitEvent { target = e.target });
                else if (key.keyCode == KeyCode.Tab && !(e.target is TextField)) Focus.Next(key.shiftKey);
            }
        }

        // ---- What a person does -----------------------------------------------------------------

        public void Click(VisualElement on)
        {
            Send(new PointerDownEvent { target = on });
            if (on.panel != this) return;   // replaced meanwhile
            Send(new MouseUpEvent { target = on });
            if (on.panel == this) Send(new ClickEvent { target = on });
        }

        /// <summary>The system sends the key first and what it types as a second event.</summary>
        public void Key(KeyCode code, char types = '\0', bool shift = false)
        {
            Send(new KeyDownEvent { target = Focus.focusedElement ?? Root, keyCode = code, shiftKey = shift });
            if (types != '\0') Send(new KeyDownEvent { target = Focus.focusedElement ?? Root, character = types, shiftKey = shift });
        }

        public void Wheel(VisualElement over, float lines)
        {
            for (var e = over; e != null; e = e.Up)
                if (e is ScrollView view && view.Hidden > 0)
                {
                    float before = view.verticalScroller.value;
                    Send(new WheelEvent { target = over });
                    view.verticalScroller.value += lines * view.mouseWheelScrollSize;
                    if (view.verticalScroller.value != before) return;
                }
        }

        public void RunScheduled(long now)
        {
            foreach (var item in Scheduled.Where(i => IsDue(i, now)).ToList())
            {
                Scheduled.Remove(item);
                item.Run();
            }
        }

        public bool SomethingIsDue(long now) => Scheduled.Any(i => IsDue(i, now));

        private static bool IsDue(Scheduler.Item item, long now)
        {
            if (item.Of.panel == null) { item.Due = null; return false; }   // waits until it is part of the window again
            item.Due = item.Due ?? now + item.Delay;
            return item.Due <= now;
        }

        // ---- Exchange with the browser ----------------------------------------------------------

        public VisualElement Find(int id) => Root.All().FirstOrDefault(e => e.Id == id);

        /// <summary>Takes the places the browser worked out and tells everybody who wants to know about a change.</summary>
        public void Boxes(Dictionary<int, float[]> boxes)
        {
            foreach (var e in Root.All().ToList())
            {
                if (!boxes.TryGetValue(e.Id, out var b)) continue;
                e.HiddenByStyle = b.Length == 0 && e.style.display != DisplayStyle.None;
                if (b.Length == 0) b = new float[4];
                var old = e.Placed ? e.layout : default;
                e.World = new Rect(b[0], b[1], b[2], b[3]);
                if (b.Length > 4) e.Inset = new[] { b[4], b[5], b[6], b[7] };
                bool first = !e.Placed;
                e.Placed = true;
                e.Moved = first || Math.Abs(old.width - b[2]) > 0.01 || Math.Abs(old.height - b[3]) > 0.01;
                e.OldRect = old;
            }
            foreach (var e in Root.All().ToList())
            {
                if (!e.Moved) continue;
                e.Moved = false;
                if (!e.Listens<GeometryChangedEvent>()) continue;
                Send(new GeometryChangedEvent { target = e, oldRect = e.OldRect, newRect = e.layout });
            }
            foreach (var view in Root.All().OfType<ScrollView>()) view.PlaceDragger();
        }

        public string Html()
        {
            var html = new StringBuilder();
            Write(Root, html);
            return html.ToString();
        }

        private void Write(VisualElement e, StringBuilder to)
        {
            var css = new StringBuilder(e.ExtraCss);
            if (e.style.display == DisplayStyle.None) css.Append("display:none;");
            if (e.style.width.Css != null) css.Append("width:" + e.style.width.Css + ";");
            if (e.style.height.Css != null) css.Append("height:" + e.style.height.Css + ";");
            if (e.style.marginRight.Css != null) css.Append("margin-right:" + e.style.marginRight.Css + ";");
            if (e.style.marginBottom.Css != null) css.Append("margin-bottom:" + e.style.marginBottom.Css + ";");
            if (e.style.backgroundImage.Texture != null) css.Append("background-image:url(&quot;" + e.style.backgroundImage.Texture.Url + "&quot;);");
            string classes = string.Join(" ", e.GetClasses());
            if (!e.EnabledHere) classes += " _disabled" + (e.enabledSelf || !(e.Up?.EnabledHere ?? true) ? "" : " unity-disabled");
            if (Focus.focusedElement is VisualElement f && !f.LostRing && (f == e || f is TextField && f.Contains(e) && e is TextElement)) classes += " _focus";
            bool text = e is TextElement && e.Kids.Count == 0;
            to.Append($"<v- data-id=\"{e.Id}\" data-type=\"{e.GetType().Name}\" class=\"{(text ? "_text " : "")}{classes}\"");
            if (!string.IsNullOrEmpty(e.name)) to.Append($" data-name=\"{Escape(e.name)}\"");
            if (!string.IsNullOrEmpty(e.tooltip)) to.Append($" title=\"{Escape(e.tooltip)}\"");
            if (e.pickingMode == PickingMode.Ignore) css.Append("pointer-events:none;");
            else if (e.Up != null) css.Append("pointer-events:auto;");
            if (css.Length > 0) to.Append($" style=\"{css}\"");
            if (e.generateVisualContent != null) to.Append(" data-draw");
            to.Append('>');
            if (e.generateVisualContent != null && e.Placed)
            {
                var context = new MeshGenerationContext();
                e.generateVisualContent(context);
                to.Append($"<svg width=\"{N(e.World.width)}\" height=\"{N(e.World.height)}\">{context.painter2D.Svg}</svg>");
            }
            if (text) to.Append(Escape(((TextElement)e).text));
            foreach (var kid in e.Kids) Write(kid, to);
            to.Append("</v->");
        }

        internal static string N(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);
        private static string Escape(string s) => System.Net.WebUtility.HtmlEncode(s);
    }

    // ---- Drawing --------------------------------------------------------------------------------

    public sealed class MeshGenerationContext { public readonly Painter2D painter2D = new Painter2D(); }

    public sealed class Painter2D
    {
        private readonly StringBuilder _path = new StringBuilder();
        internal readonly StringBuilder Svg = new StringBuilder();
        public Color fillColor, strokeColor;
        public float lineWidth = 1;
        public LineCap lineCap;
        public LineJoin lineJoin;

        private static string P(Vector2 p) => Panel.N(p.x) + " " + Panel.N(p.y) + " ";
        public void BeginPath() => _path.Clear();
        public void ClosePath() => _path.Append("Z ");
        public void MoveTo(Vector2 p) => _path.Append("M" + P(p));
        public void LineTo(Vector2 p) => _path.Append("L" + P(p));
        public void BezierCurveTo(Vector2 a, Vector2 b, Vector2 to) => _path.Append("C" + P(a) + P(b) + P(to));
        public void QuadraticCurveTo(Vector2 a, Vector2 to) => _path.Append("Q" + P(a) + P(to));

        /// <summary>Only full circles are used.</summary>
        public void Arc(Vector2 c, float r, Angle from, Angle to)
        {
            string arc = $"A{Panel.N(r)} {Panel.N(r)} 0 1 1 ";
            _path.Append(arc + P(new Vector2(c.x - r, c.y)) + arc + P(new Vector2(c.x + r, c.y)));
        }

        public void Fill(FillRule rule) => Svg.Append($"<path d=\"{_path}\" fill=\"{fillColor.Css}\" fill-rule=\"{(rule == FillRule.OddEven ? "evenodd" : "nonzero")}\"/>");
        public void Stroke() => Svg.Append($"<path d=\"{_path}\" fill=\"none\" stroke=\"{strokeColor.Css}\" stroke-width=\"{Panel.N(lineWidth)}\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>");
    }
}
