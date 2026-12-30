// ============================================================
//  VRC Outfit Batch Uploader — Sharky
//
//  The plush shark in the header shows how the selected outfit or
//  the running batch is doing. Each state has a pose of its own.
//  Which state applies is decided in Core/WorkspaceStatus.cs, and
//  the line next to Sharky says the same in words, so nothing is
//  lost where the drawing is not seen.
//
//  Original artwork, drawn as vectors. It never moves by itself:
//  a new pose arrives with one short hop, or none with reduced
//  motion.
// ============================================================

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace ShiroTools
{
    internal sealed class Sharky : VisualElement, IShowsMore
    {
        private const float WIDTH = 96, HEIGHT = 52;   // the drawing's own coordinates
        private static readonly Vector2 PIVOT = new Vector2(48, 27);

        // The plush keeps its own colours in both themes.
        private static readonly Color BODY   = Kit.Hex(0x8ABCE0);
        private static readonly Color FIN    = Kit.Hex(0x5E97C3);
        private static readonly Color BELLY  = Kit.Hex(0xF8F4EC);
        private static readonly Color SEAM   = Kit.Hex(0x2F5C84);
        private static readonly Color INK    = Kit.Hex(0x1C334D);
        private static readonly Color CHEEK  = Kit.Hex(0xF3B4D3);
        private static readonly Color WHITE  = Kit.Hex(0xFFFFFF);
        private static readonly Color DROP   = Kit.Hex(0xA9DDF2);
        private static readonly Color SPARK  = Kit.Hex(0xF0C48C);
        private static readonly Color AROUND = Color.clear;   // takes the text colour of the header

        private const string TORSO   = "M 6 30 C 5 21 15 13 33 12.6 C 51 12.2 65 19.4 78 25 C 80 26 80 29 78 30 C 65 36.6 51 43.4 33 43.4 C 16 43.4 7 38 6 30 Z";
        private const string STOMACH = "M 7 33.4 C 15 37.2 25 35.4 36 35.8 C 46 36.2 57 35.6 65.5 35.6 C 55 40.6 45 43.4 33 43.4 C 18.5 43.4 9 39 7 33.4 Z";
        private const string DORSAL  = "M 37 14 C 38.6 7.6 42.6 3.4 46.4 2.8 C 48 2.6 48.4 4 48 5.6 C 47.4 9.4 49.4 13.2 53 16.4 Z";
        private const string GILLS   = "M 34.6 23.6 Q 36.4 27.2 34.6 30.8 M 38.8 23.4 Q 40.6 27.2 38.8 31";

        private const string TAIL      = "M 75 25 C 80 22.4 83.6 13.6 89.6 11 C 92.6 9.8 93.8 12 92.8 15 C 91.2 19.8 88.8 23.6 88.2 27.2 C 88.8 30.8 91.2 33.8 92.2 37.6 C 93 40.6 91 42.2 88.4 41 C 82.8 38.4 79.6 32.4 75 30 Z";
        private const string TAIL_UP   = "M 74 24.6 C 78 20 78.6 11.6 83.6 7.2 C 86.2 5 88.4 6.6 88.2 9.8 C 88 14.6 86.6 18.6 87.4 22 C 89.6 24.6 93 26 95 29 C 96.4 31.4 95 33.6 92.2 33.4 C 86 33 79.6 31.4 74 30 Z";
        private const string TAIL_DOWN = "M 75 25.4 C 80.6 24.6 87 19.8 92 20.6 C 94.6 21.2 94.8 23.6 93 25.8 C 90.6 28.8 87.6 30.6 86.4 33.4 C 86.4 37 87.6 40.6 87 44.2 C 86.4 47 84 47.6 82 45.6 C 78 41.6 78 34.6 74.6 30.4 Z";

        private const string FIN_DOWN = "M 38 34 C 43.4 36 49 41.4 49.6 46.8 C 49.8 48.8 48 49.4 46.2 48.6 C 40.4 46.4 34.4 41.4 32.2 36.2 Z";
        private const string FIN_BACK = "M 36 34 C 43 34 52 37 55.4 41.4 C 56.6 43.2 55.4 44.6 53.4 44.6 C 46.6 44.8 38 42 32.4 37 Z";
        private const string FIN_UP   = "M 32 35 C 26.6 34 21.4 37.4 18.6 42 C 17.6 43.8 18.8 45.4 20.8 45.2 C 27 44.6 34.4 41 38 36.4 Z";

        private const string SMILE = "M 8.6 31.2 C 11 34.8 16 35.4 20 32.8";
        private const string TEAR  = "M 7 9 C 9.6 12.4 10.6 14 10.6 15.6 C 10.6 17.6 9 19 7 19 C 5 19 3.4 17.6 3.4 15.6 C 3.4 14 4.4 12.4 7 9 Z";

        /// <summary>A filled shape, or a line when it has a width.</summary>
        private readonly struct Layer
        {
            public readonly string Path;
            public readonly Color Color;
            public readonly float Width;
            public Layer(string path, Color color, float width = 0) { Path = path; Color = color; Width = width; }
        }

        private sealed class Drawing
        {
            public string Tail = TAIL, Fin = FIN_DOWN;
            public float Tilt;
            public Layer[] Face = { };     // turns with the body
            public Layer[] Around = { };   // does not
        }

        private static Layer Line(string path, float width = 1.9f) => new Layer(path, INK, width);

        private static readonly Dictionary<SharkyPose, Drawing> POSES = new Dictionary<SharkyPose, Drawing>
        {
            { SharkyPose.Resting, new Drawing
            {
                Tail = TAIL_DOWN, Fin = FIN_BACK,
                Face = new[] { Line("M 16.4 24.4 Q 20 28 23.6 24.4", 2.1f), Line("M 9.4 32.2 Q 12.8 34 16.2 32.4") },
                Around = new[] { new Layer("M 4 9 L 10 9 L 4 15.6 L 10 15.6", AROUND, 1.9f), new Layer("M 14 1.6 L 18.4 1.6 L 14 6.4 L 18.4 6.4", AROUND, 1.7f) }
            } },
            { SharkyPose.Curious, new Drawing
            {
                Tilt = -7,
                Face = new[] { new Layer("O 20 24.4 3.9", INK), new Layer("O 18.7 22.9 1.4", WHITE),
                               Line("M 15.6 17.4 Q 19.4 14.8 23.8 16.8"), new Layer("O 11.6 32.6 1.9", INK) }
            } },
            { SharkyPose.LookingClosely, new Drawing
            {
                Fin = FIN_UP,
                Face = new[] { new Layer("O 17.4 23.4 9.6", WHITE), new Layer("O 17.4 23.4 5.2", INK), new Layer("O 15.7 21.5 1.9", WHITE),
                               Line("M 10 35.4 Q 13.4 36.8 17 35.6") },
                Around = new[] { new Layer("O 17.4 23.4 9.6", SEAM, 2.6f), new Layer("M 24.4 30.6 L 30.6 37.6", SEAM, 3.6f) }
            } },
            { SharkyPose.Alert, new Drawing
            {
                Face = new[] { new Layer("O 20 24.2 3.4", INK), new Layer("O 18.9 23 1.2", WHITE), Line(SMILE) }
            } },
            { SharkyPose.Tilted, new Drawing
            {
                Tail = TAIL_UP, Tilt = 9,
                Face = new[] { new Layer("O 20 24.6 3.4", INK), new Layer("O 18.9 23.4 1.2", WHITE),
                               Line("M 15.8 17.8 Q 19.6 15.8 23.8 17.6"), Line("M 8.8 32.8 Q 11.4 30.8 14 32.8 Q 16.6 34.6 19.2 32.8") }
            } },
            { SharkyPose.Concerned, new Drawing
            {
                Tail = TAIL_DOWN,
                Face = new[] { new Layer("O 20 25 3.3", INK), new Layer("O 19 23.9 1.2", WHITE),
                               Line("M 14.4 20.2 Q 18.4 17 24 16.8", 2.1f), Line("M 8.8 34.8 C 11.6 31.2 16 31 19.4 33.4") },
                Around = new[] { new Layer(TEAR, DROP), new Layer(TEAR, SEAM, 1.2f) }
            } },
            { SharkyPose.Waiting, new Drawing
            {
                Fin = FIN_UP,
                Face = new[] { new Layer("O 20 24.2 3.5", INK), new Layer("O 19.8 22.5 1.3", WHITE), Line("M 9.2 32.8 L 16.6 33") },
                Around = new[] { new Layer("O 4 10 2 O 10.6 7 2 O 17.4 4.4 2", AROUND) }
            } },
            { SharkyPose.Swimming, new Drawing
            {
                Tail = TAIL_UP, Fin = FIN_BACK, Tilt = -3,
                Face = new[] { new Layer("O 19.4 24.4 3.4", INK), new Layer("O 18 23.5 1.2", WHITE), Line(SMILE) },
                Around = new[] { new Layer("M 56 9.4 C 59 7 61.6 7 64.6 9.4 C 67.6 11.8 70.2 11.8 73.2 9.4", AROUND, 1.9f),
                                 new Layer("M 60 45.6 C 63 43.2 65.6 43.2 68.6 45.6 C 71.6 48 74.2 48 77.2 45.6", AROUND, 1.9f) }
            } },
            { SharkyPose.Happy, new Drawing
            {
                Tail = TAIL_UP, Fin = FIN_UP, Tilt = -4,
                Face = new[] { Line("M 16 26 Q 20 20.4 24 26", 2.2f),
                               new Layer("M 8.6 31.4 C 11.4 33.4 15.4 33.4 18.8 31.8 C 18.6 36 15.6 38.2 12.8 37.6 C 10.2 37 8.8 34.4 8.6 31.4 Z", INK),
                               new Layer("M 11 35.4 C 12.4 34.2 15 34.2 16.4 35.2 C 15.4 37 14 37.9 12.8 37.6 C 12 37.4 11.4 36.6 11 35.4 Z", CHEEK) },
                Around = new[] { new Layer("M 9 4 C 9.4 7 10.4 8 13.4 8.4 C 10.4 8.8 9.4 9.8 9 12.8 C 8.6 9.8 7.6 8.8 4.6 8.4 C 7.6 8 8.6 7 9 4 Z", SPARK),
                                 new Layer("M 62 5 C 62.3 7.2 63 8 65.2 8.3 C 63 8.6 62.3 9.4 62 11.6 C 61.7 9.4 61 8.6 58.8 8.3 C 61 8 61.7 7.2 62 5 Z", SPARK) }
            } },
        };

        private SharkyPose _pose = SharkyPose.Resting;

        public Sharky()
        {
            this.Class("sharky");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public string Shown => _pose.ToString();

        public SharkyPose Pose
        {
            get => _pose;
            set
            {
                if (_pose == value) return;
                _pose = value;
                MarkDirtyRepaint();
                if (panel == null) return;
                AddToClassList("sharky--hop");   // one small movement, eased by the style sheet
                schedule.Execute(() => RemoveFromClassList("sharky--hop")).StartingIn(150);
            }
        }

        private void Draw(MeshGenerationContext context)
        {
            var area = contentRect;
            float scale = Mathf.Min(area.width / WIDTH, area.height / HEIGHT);
            if (scale <= 0) return;
            var corner = area.center - new Vector2(WIDTH, HEIGHT) * scale / 2;
            var drawing = POSES[_pose];
            var body = new Placement(corner, scale, drawing.Tilt, PIVOT);
            var p = context.painter2D;

            Outlined(p, drawing.Tail, BODY, body);
            Outlined(p, DORSAL, FIN, body);
            PathDrawing.Fill(p, TORSO, BODY, body);
            PathDrawing.Fill(p, STOMACH, BELLY, body);
            PathDrawing.Stroke(p, TORSO, SEAM, 1.5f, body);
            PathDrawing.Stroke(p, GILLS, SEAM, 1.2f, body);
            PathDrawing.Fill(p, "O 27.2 30.6 2.7", CHEEK, body);
            foreach (var layer in drawing.Face) Put(p, layer, body);
            Outlined(p, drawing.Fin, FIN, body);
            foreach (var layer in drawing.Around) Put(p, layer, new Placement(corner, scale));
        }

        private static void Outlined(Painter2D p, string path, Color color, Placement place)
        {
            PathDrawing.Fill(p, path, color, place);
            PathDrawing.Stroke(p, path, SEAM, 1.5f, place);
        }

        private void Put(Painter2D p, Layer layer, Placement place)
        {
            var color = layer.Color == AROUND ? resolvedStyle.color : layer.Color;
            if (layer.Width > 0) PathDrawing.Stroke(p, layer.Path, color, layer.Width, place);
            else                 PathDrawing.Fill(p, layer.Path, color, place);
        }
    }
}
