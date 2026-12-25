// Petit outil de dessin du banc d'essai : formes pleines, contours et façades, avec bords lissés.
// Tous les dessins de la carte d'essai (Carte.cs) sont faits ici, par le calcul : aucune image du jeu.
using System;
using System.Threading.Tasks;
using UnityEngine;

namespace Banc
{
    internal sealed class Toile
    {
        public const float Ppu = 100f; // comme les dessins du jeu
        public readonly int W, H;
        public readonly float X0, Y0;
        private readonly float[] _c; // couleur (déjà multipliée par l'opacité) et opacité
        public const uint Noir = 0x0A0C10;
        public const float Trait = 0.045f;

        public Toile(float x0, float y0, float x1, float y1)
        {
            X0 = x0; Y0 = y0;
            W = (int)MathF.Ceiling((x1 - x0) * Ppu);
            H = (int)MathF.Ceiling((y1 - y0) * Ppu);
            _c = new float[W * H * 4];
        }

        public static uint Melange(uint a, uint b, float t)
        {
            float r = ((a >> 16) & 255) * (1 - t) + ((b >> 16) & 255) * t, g = ((a >> 8) & 255) * (1 - t) + ((b >> 8) & 255) * t,
                  l = (a & 255) * (1 - t) + (b & 255) * t;
            return ((uint)r << 16) | ((uint)g << 8) | (uint)l;
        }

        /// <summary>Peint tous les points à distance négative de la forme (distance signée, en unités de la carte).</summary>
        public void Forme(float bx0, float by0, float bx1, float by1, Func<float, float, float> dist, Func<float, float, uint> couleur, float opacite = 1f)
        {
            int x0 = Math.Max(0, (int)((bx0 - X0) * Ppu) - 2), x1 = Math.Min(W - 1, (int)((bx1 - X0) * Ppu) + 2);
            int y0 = Math.Max(0, (int)((by0 - Y0) * Ppu) - 2), y1 = Math.Min(H - 1, (int)((by1 - Y0) * Ppu) + 2);
            if (y0 > y1) return;
            Parallel.For(y0, y1 + 1, j =>
            {
                float y = Y0 + (j + 0.5f) / Ppu;
                for (int i = x0; i <= x1; i++)
                {
                    float x = X0 + (i + 0.5f) / Ppu, a = Math.Clamp(0.5f - dist(x, y) * Ppu, 0f, 1f) * opacite;
                    if (a <= 0f) continue;
                    uint c = couleur(x, y);
                    int k = 4 * (j * W + i);
                    _c[k] = ((c >> 16) & 255) / 255f * a + _c[k] * (1 - a);
                    _c[k + 1] = ((c >> 8) & 255) / 255f * a + _c[k + 1] * (1 - a);
                    _c[k + 2] = (c & 255) / 255f * a + _c[k + 2] * (1 - a);
                    _c[k + 3] = a + _c[k + 3] * (1 - a);
                }
            });
        }

        private static float DistPoly(float[] p, float x, float y)
        {
            int n = p.Length / 2;
            float best = float.MaxValue;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float ax = p[2 * i], ay = p[2 * i + 1], bx = p[2 * j], by = p[2 * j + 1];
                best = MathF.Min(best, AmongUs3D.Geo.DistPointSeg(x, y, ax, ay, bx, by));
                if (ay > y != by > y && x < (bx - ax) * (y - ay) / (by - ay) + ax) inside = !inside;
            }
            return inside ? -best : best;
        }

        public void Poly(uint c, float gonfle, params float[] p) => Poly((x, y) => c, gonfle, p);

        public void Poly(Func<float, float, uint> c, float gonfle, params float[] p)
        {
            float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f;
            for (int i = 0; i < p.Length; i += 2)
            {
                x0 = MathF.Min(x0, p[i]); x1 = MathF.Max(x1, p[i]); y0 = MathF.Min(y0, p[i + 1]); y1 = MathF.Max(y1, p[i + 1]);
            }
            float g = MathF.Max(gonfle, 0f);
            Forme(x0 - g, y0 - g, x1 + g, y1 + g, (x, y) => DistPoly(p, x, y) - gonfle, c);
        }

        /// <summary>Polygone plein bordé de noir (le trait est centré sur le bord).</summary>
        public void PolyT(uint c, params float[] p) { Poly(Noir, Trait * 0.5f, p); Poly(c, -Trait * 0.5f, p); }

        public void Rect(uint c, float x0, float y0, float x1, float y1) => Poly(c, 0f, x0, y0, x1, y0, x1, y1, x0, y1);
        public void RectT(uint c, float x0, float y0, float x1, float y1) => PolyT(c, x0, y0, x1, y0, x1, y1, x0, y1);

        public void Ell(uint c, float cx, float cy, float rx, float ry, float opacite = 1f) =>
            Forme(cx - rx, cy - ry, cx + rx, cy + ry, (x, y) =>
            {
                float px = x - cx, py = y - cy, k0 = MathF.Sqrt(px * px / (rx * rx) + py * py / (ry * ry));
                float k1 = MathF.Sqrt(px * px / (rx * rx * rx * rx) + py * py / (ry * ry * ry * ry));
                return k1 < 1e-6f ? -MathF.Min(rx, ry) : k0 * (k0 - 1f) / k1;
            }, (x, y) => c, opacite);

        public void EllT(uint c, float cx, float cy, float rx, float ry)
        {
            Ell(Noir, cx, cy, rx + Trait * 0.5f, ry + Trait * 0.5f);
            Ell(c, cx, cy, rx - Trait * 0.5f, ry - Trait * 0.5f);
        }

        public void Ligne(uint c, float l, float ax, float ay, float bx, float by, float opacite = 1f) =>
            Forme(MathF.Min(ax, bx) - l, MathF.Min(ay, by) - l, MathF.Max(ax, bx) + l, MathF.Max(ay, by) + l,
                  (x, y) => AmongUs3D.Geo.DistPointSeg(x, y, ax, ay, bx, by) - l * 0.5f, (x, y) => c, opacite);

        /// <summary>
        /// Façade d'un mur vu de face, dressée au-dessus du bord (ax, ay)-(bx, by) sur la hauteur d :
        /// motif(u, v) donne la couleur à la distance u le long de l'axe est-ouest et à la hauteur v.
        /// </summary>
        public void Facade(float ax, float ay, float bx, float by, float d, Func<float, float, uint> motif)
        {
            if (ax > bx) { (ax, bx) = (bx, ax); (ay, by) = (by, ay); }
            float pente = (by - ay) / (bx - ax);
            int x0 = Math.Max(0, (int)((ax - X0) * Ppu)), x1 = Math.Min(W, (int)((bx - X0) * Ppu + 0.5f));
            Parallel.For(x0, x1, i =>
            {
                float x = X0 + (i + 0.5f) / Ppu, bas = ay + (x - ax) * pente;
                int y0 = Math.Max(0, (int)((bas - Y0) * Ppu)), y1 = Math.Min(H, (int)((bas + d - Y0) * Ppu + 1f));
                for (int j = y0; j < y1; j++)
                {
                    float r = 0, g = 0, b = 0;
                    for (int s = 0; s < 9; s++)
                    {
                        float sx = x + (s % 3 - 1) / (3f * Ppu), sy = Y0 + (j + 0.5f + (s / 3 - 1) / 3f) / Ppu;
                        uint c = motif(sx, Math.Clamp(sy - (ay + (sx - ax) * pente), 0f, d));
                        r += (c >> 16) & 255; g += (c >> 8) & 255; b += c & 255;
                    }
                    int k = 4 * (j * W + i);
                    _c[k] = r / (9 * 255f); _c[k + 1] = g / (9 * 255f); _c[k + 2] = b / (9 * 255f); _c[k + 3] = 1f;
                }
            });
        }

        public Texture2D Texture()
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[W * H];
            for (int i = 0; i < px.Length; i++)
            {
                float a = _c[4 * i + 3], k = a > 1e-4f ? 255f / a : 0f;
                px[i] = new Color32
                {
                    r = (byte)Math.Clamp(_c[4 * i] * k + 0.5f, 0f, 255f), g = (byte)Math.Clamp(_c[4 * i + 1] * k + 0.5f, 0f, 255f),
                    b = (byte)Math.Clamp(_c[4 * i + 2] * k + 0.5f, 0f, 255f), a = (byte)Math.Clamp(a * 255f + 0.5f, 0f, 255f),
                };
            }
            t.SetPixels32(px);
            t.Apply(true);
            return t;
        }
    }
}
