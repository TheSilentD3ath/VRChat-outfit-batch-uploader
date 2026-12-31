// ============================================================
//  VRC Outfit Batch Uploader — takes the background out of a preview
//  (Editor/Core: no Unity types, tested outside Unity)
//
//  Unity draws every prefab on the same plain grey. Without it the
//  outfit stands on the colour of its tile, not in a grey square.
//  Clothes in that very grey cannot be told from the background.
//  Their picture stays as Unity made it instead of getting holes.
// ============================================================

using System;
using System.Collections.Generic;

namespace ShiroTools
{
    internal static class Cutout
    {
        private const int SAME = 3;     // how far a channel may be off and still be the background
        private const int CLEAR = 10;   // from here on, cloth and background can be told apart for sure

        /// <summary>Makes the background transparent. A pixel is four bytes: red, green, blue, alpha.</summary>
        /// <returns>False when it is not certain what the background is. Nothing is changed then.</returns>
        public static bool ClearBackground(byte[] rgba, int width)
        {
            int height = width > 0 ? rgba.Length / 4 / width : 0;
            if (width < 3 || height < 3) return false;

            // With a frame of background around it, every pixel has eight neighbours.
            int w = width + 2, all = w * (height + 2);
            int[] around = { -w - 1, -w, -w + 1, -1, 1, w - 1, w, w + 1 };
            bool IsFrame(int i) => i < w || i >= all - w || i % w == 0 || i % w == w - 1;
            int At(int i) => ((i / w - 1) * width + i % w - 1) * 4;

            var off = new int[all];   // how much a pixel differs from the grey
            for (int i = 0; i < all; i++)
                if (!IsFrame(i))
                    for (int c = 0; c < 3; c++) off[i] = Math.Max(off[i], Math.Abs(rgba[At(i) + c] - rgba[c]));
            if (off[w + width] > SAME || off[height * w + 1] > SAME || off[height * w + width] > SAME) return false;

            // The background only goes on where a whole neighbourhood is that one grey. Shaded cloth hardly ever is.
            var plain = new bool[all];
            for (int i = 0; i < all; i++)
            {
                plain[i] = off[i] <= SAME;
                if (IsFrame(i) || !plain[i]) continue;
                foreach (int d in around)
                    if (off[i + d] > SAME) { plain[i] = false; break; }
            }
            var gone = new bool[all];
            Clear(new List<int> { 0 });
            for (int step = 0; step < 4; step++)   // the last grey pixels before the cloth, and gaps too narrow for a neighbourhood
            {
                var last = new List<int>();
                for (int i = 0; i < all; i++)
                    if (!gone[i] && off[i] <= SAME && TouchesBackground(i)) last.Add(i);
                Clear(last);
            }

            // The outline is a mixture of cloth and grey. The cloth's own colour is one step further in. There
            // always is some: a pixel without any next to it is plain, and those are gone by now.
            var outline = new List<(int at, int inner)>();
            int doubtful = 0;
            for (int i = 0; i < all; i++)
            {
                if (gone[i] || !TouchesBackground(i)) continue;
                int inner = i;
                foreach (int d in around)
                    if (!gone[i + d] && off[i + d] > off[inner]) inner = i + d;
                outline.Add((i, inner));
                if (off[inner] < CLEAR) doubtful++;
            }
            if (outline.Count == 0 || doubtful > outline.Count / 32) return false;

            var before = (byte[])rgba.Clone();
            for (int i = 0; i < all; i++)
                if (gone[i] && !IsFrame(i)) rgba[At(i) + 3] = 0;
            foreach (var (at, inner) in outline)
            {
                Buffer.BlockCopy(before, At(inner), rgba, At(at), 3);
                rgba[At(at) + 3] = (byte)(255 * off[at] / off[inner]);
            }
            return true;

            // Clears these pixels and all the plain background they lead to, also behind a gap.
            void Clear(List<int> pixels)
            {
                var next = new Stack<int>(pixels);
                foreach (int i in pixels) gone[i] = true;
                while (next.Count > 0)
                {
                    int i = next.Pop();
                    foreach (int d in around)
                    {
                        int n = i + d;
                        if (n < 0 || n >= all || gone[n] || !plain[n]) continue;
                        gone[n] = true;
                        next.Push(n);
                    }
                }
            }

            bool TouchesBackground(int i)
            {
                if (IsFrame(i)) return false;
                foreach (int d in around)
                    if (gone[i + d]) return true;
                return false;
            }
        }
    }
}
