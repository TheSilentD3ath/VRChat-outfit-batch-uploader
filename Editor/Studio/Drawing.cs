// ============================================================
//  VRC Outfit Batch Uploader — drawing shapes and icons
//
//  Shapes are written as path text, the way SVG does it, and drawn
//  as vectors. They stay sharp at any editor scaling, and icons
//  take the text colour of their surroundings, so one drawing works
//  in both themes and all states.
// ============================================================

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools
{
    /// <summary>Where a drawing goes: its own coordinates, turned, scaled and moved into the element.</summary>
    internal readonly struct Placement
    {
        public readonly float Scale;
        private readonly Vector2 _at, _pivot;
        private readonly float _cos, _sin;

        public Placement(Vector2 at, float scale, float degrees = 0, Vector2 pivot = default)
        {
            _at = at;
            Scale = scale;
            _pivot = pivot;
            _cos = Mathf.Cos(degrees * Mathf.Deg2Rad);
            _sin = Mathf.Sin(degrees * Mathf.Deg2Rad);
        }

        public Vector2 Point(float x, float y)
        {
            x -= _pivot.x;
            y -= _pivot.y;
            return _at + new Vector2(_pivot.x + x * _cos - y * _sin, _pivot.y + x * _sin + y * _cos) * Scale;
        }
    }

    /// <summary>Commands, all with absolute coordinates: M x y · L x y · C x1 y1 x2 y2 x y · Q x1 y1 x y ·
    /// O x y r (a circle) · Z.</summary>
    internal static class PathDrawing
    {
        private static readonly Dictionary<string, List<(char command, float[] n)>> _parsed =
            new Dictionary<string, List<(char, float[])>>();

        public static void Fill(Painter2D p, string path, Color color, Placement place)
        {
            p.fillColor = color;
            Trace(p, path, place);
            p.Fill(FillRule.OddEven);
        }

        public static void Stroke(Painter2D p, string path, Color color, float width, Placement place)
        {
            p.strokeColor = color;
            p.lineWidth = width * place.Scale;
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            Trace(p, path, place);
            p.Stroke();
        }

        private static void Trace(Painter2D p, string path, Placement place)
        {
            p.BeginPath();
            foreach (var (command, n) in Parse(path))
            {
                Vector2 Point(int i) => place.Point(n[i], n[i + 1]);
                switch (command)
                {
                    case 'M': p.MoveTo(Point(0)); break;
                    case 'L': p.LineTo(Point(0)); break;
                    case 'C': p.BezierCurveTo(Point(0), Point(2), Point(4)); break;
                    case 'Q': p.QuadraticCurveTo(Point(0), Point(2)); break;
                    case 'Z': p.ClosePath(); break;
                    case 'O':
                        p.MoveTo(Point(0) + new Vector2(n[2] * place.Scale, 0));
                        p.Arc(Point(0), n[2] * place.Scale, Angle.Degrees(0), Angle.Degrees(360));
                        p.ClosePath();
                        break;
                }
            }
        }

        private static List<(char command, float[] n)> Parse(string path)
        {
            if (_parsed.TryGetValue(path, out var steps)) return steps;

            steps = new List<(char, float[])>();
            var parts = path.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length;)
            {
                char command = parts[i++][0];
                var numbers = parts.Skip(i).TakeWhile(x => !char.IsLetter(x[0]))
                    .Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
                i += numbers.Length;
                steps.Add((command, numbers));
            }
            return _parsed[path] = steps;
        }
    }

    internal enum Glyph
    {
        Check, Warning, Problem, Unchecked, OutOfDate, Info,        // states: each has its own outline
        Waiting, Swimming, Skipped, Unclear,
        Search, Plus, Close, Down, Up, Left, Right, More, Grid, List, Locate, Hanger
    }

    internal sealed class Icon : VisualElement, IShowsMore
    {
        private const string OCTAGON = "M 5.2 1.5 L 10.8 1.5 L 14.5 5.2 L 14.5 10.8 L 10.8 14.5 L 5.2 14.5 L 1.5 10.8 L 1.5 5.2 Z ";

        private static readonly Dictionary<Glyph, (string fill, string stroke)> SHAPES = new Dictionary<Glyph, (string, string)>
        {
            { Glyph.Check,     ("", "M 3 8.6 L 6.4 12 L 13 4.6") },
            { Glyph.Warning,   ("M 8 1.6 L 15.2 14.4 L 0.8 14.4 Z M 7.1 5.8 L 8.9 5.8 L 8.6 10.2 L 7.4 10.2 Z O 8 12.2 1", "") },
            { Glyph.Problem,   (OCTAGON + "M 5.3 6.5 L 6.5 5.3 L 8 6.8 L 9.5 5.3 L 10.7 6.5 L 9.2 8 L 10.7 9.5 L 9.5 10.7 L 8 9.2 L 6.5 10.7 L 5.3 9.5 L 6.8 8 Z", "") },
            { Glyph.Unchecked, ("", "O 8 8 5.4") },
            { Glyph.OutOfDate, ("", "M 13.4 8 C 13.4 11 11 13.4 8 13.4 C 5 13.4 2.6 11 2.6 8 C 2.6 5 5 2.6 8 2.6 C 10 2.6 11.6 3.6 12.6 5.2 M 12.9 2 L 12.9 5.4 L 9.5 5.4") },
            { Glyph.Info,      ("O 8 8 6.6 M 7.1 7 L 8.9 7 L 8.9 11.8 L 7.1 11.8 Z O 8 4.8 1", "") },
            { Glyph.Waiting,   ("", "O 8 8 6 M 8 4.6 L 8 8.2 L 10.6 9.8") },
            { Glyph.Swimming,  ("", "M 1.4 6.4 C 3 4.4 4.6 4.4 6 6.2 C 7.6 8.2 9 8.2 10.4 6.4 C 11.8 4.6 13.2 4.6 14.6 6 M 1.4 11 C 3 9 4.6 9 6 10.8 C 7.6 12.8 9 12.8 10.4 11 C 11.8 9.2 13.2 9.2 14.6 10.6") },
            { Glyph.Skipped,   ("", "O 8 8 6 M 5 8 L 11 8") },
            { Glyph.Unclear,   ("O 8 12.9 1.1", "M 5 5.6 C 5 3.6 6.4 2.4 8.1 2.4 C 9.9 2.4 11.2 3.6 11.2 5.2 C 11.2 7.4 8 7.4 8 9.8") },
            { Glyph.Search,    ("", "O 6.9 6.9 4.7 M 10.4 10.4 L 14.2 14.2") },
            { Glyph.Plus,      ("", "M 8 3 L 8 13 M 3 8 L 13 8") },
            { Glyph.Close,     ("", "M 4 4 L 12 12 M 12 4 L 4 12") },
            { Glyph.Down,      ("", "M 4.4 6.4 L 8 10 L 11.6 6.4") },
            { Glyph.Up,        ("", "M 4.4 9.6 L 8 6 L 11.6 9.6") },
            { Glyph.Left,      ("", "M 13 8 L 3 8 M 7 4 L 3 8 L 7 12") },
            { Glyph.Right,     ("", "M 3 8 L 13 8 M 9 4 L 13 8 L 9 12") },
            { Glyph.More,      ("O 3 8 1.5 O 8 8 1.5 O 13 8 1.5", "") },
            { Glyph.Grid,      ("", "M 2.5 2.5 L 6.7 2.5 L 6.7 6.7 L 2.5 6.7 Z M 9.3 2.5 L 13.5 2.5 L 13.5 6.7 L 9.3 6.7 Z M 2.5 9.3 L 6.7 9.3 L 6.7 13.5 L 2.5 13.5 Z M 9.3 9.3 L 13.5 9.3 L 13.5 13.5 L 9.3 13.5 Z") },
            { Glyph.List,      ("O 2.6 4 1 O 2.6 8 1 O 2.6 12 1", "M 6 4 L 14 4 M 6 8 L 14 8 M 6 12 L 14 12") },
            { Glyph.Locate,    ("O 8 8 1.4", "O 8 8 4.6 M 8 1 L 8 3.4 M 8 12.6 L 8 15 M 1 8 L 3.4 8 M 12.6 8 L 15 8") },
            { Glyph.Hanger,    ("", "M 6.4 4.2 C 6.4 2.2 9.6 2.2 9.6 4.2 C 9.6 5.4 8 5.6 8 7 L 14.4 11.2 C 15.2 11.8 14.8 12.8 14 12.8 L 2 12.8 C 1.2 12.8 0.8 11.8 1.6 11.2 L 8 7") },
        };

        private Glyph _glyph;

        public Icon(Glyph glyph, string extraClass = null)
        {
            _glyph = glyph;
            AddToClassList("icon");
            if (extraClass != null) AddToClassList(extraClass);
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public string Shown => _glyph.ToString();

        public Glyph Glyph
        {
            get => _glyph;
            set { if (_glyph != value) { _glyph = value; MarkDirtyRepaint(); } }
        }

        private void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            float scale = Mathf.Min(area.width, area.height) / 16f;
            if (scale <= 0) return;
            var place = new Placement(area.center - new Vector2(8, 8) * scale, scale);
            var (fill, stroke) = SHAPES[_glyph];
            if (fill.Length > 0)   PathDrawing.Fill(context.painter2D, fill, resolvedStyle.color, place);
            if (stroke.Length > 0) PathDrawing.Stroke(context.painter2D, stroke, resolvedStyle.color, 1.6f, place);
        }
    }
}
