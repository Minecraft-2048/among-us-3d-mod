using System;
using System.Collections.Generic;

namespace AmongUs3D
{
    /// <summary>
    /// Photo d'un morceau de la carte vue de dessus, prise une seule fois quand la 3D est construite (voir Rig.MapCamera) :
    /// trois octets par pixel, première ligne au sud. Elle sert à mesurer (vraie hauteur d'un meuble, bords de son dessin)
    /// et à relever des couleurs ; elle n'est jamais enregistrée. Aucun type Unity : testable hors du jeu.
    /// </summary>
    internal sealed class MapPhoto
    {
        public readonly float X0, Y0, Ppu;
        public readonly int W, H;
        public readonly byte[] Rgb;

        public MapPhoto(float x0, float y0, float ppu, int w, int h, byte[] rgb)
        {
            X0 = x0; Y0 = y0; Ppu = ppu; W = w; H = h; Rgb = rgb;
        }

        public float X1 => X0 + W / Ppu;
        public float Y1 => Y0 + H / Ppu;

        public bool Contains(float x, float y) => x >= X0 && y >= Y0 && x < X1 && y < Y1;

        public int Px(float x) => Clamp((int)MathF.Floor((x - X0) * Ppu), W);
        public int Py(float y) => Clamp((int)MathF.Floor((y - Y0) * Ppu), H);
        private static int Clamp(int v, int n) => v < 0 ? 0 : v >= n ? n - 1 : v;

        /// <summary>Couleur (0xRRGGBB) du pixel de colonne px et de ligne py (bornés à l'image).</summary>
        public uint Pixel(int px, int py)
        {
            int k = 3 * (Clamp(py, H) * W + Clamp(px, W));
            return ((uint)Rgb[k] << 16) | ((uint)Rgb[k + 1] << 8) | Rgb[k + 2];
        }

        public uint At(float x, float y) => Pixel(Px(x), Py(y));

        /// <summary>Vrai si presque toute la photo a la même couleur : elle n'a rien vu de la carte (écran noir devant elle, caméra muette).</summary>
        public bool Blank
        {
            get
            {
                int step = Math.Max(1, Math.Min(W, H) / 128), n = 0, best = 0;
                var counts = new Dictionary<uint, int>();
                for (int y = step / 2; y < H; y += step)
                for (int x = step / 2; x < W; x += step)
                {
                    uint c = Pixel(x, y) & 0xF8F8F8; // teintes voisines comptées ensemble
                    counts.TryGetValue(c, out int m);
                    counts[c] = ++m;
                    if (m > best) best = m;
                    n++;
                }
                return best > 0.985f * n;
            }
        }

        public static float Luma(uint c) => (0.299f * ((c >> 16) & 0xFF) + 0.587f * ((c >> 8) & 0xFF) + 0.114f * (c & 0xFF)) / 255f;

        /// <summary>1 sur un trait noir du dessin, 0 dès que la couleur est claire.</summary>
        public static float Ink(uint c) => M.Clamp01((0.27f - Luma(c)) / 0.13f);

        public float InkAt(float x, float y) => Contains(x, y) ? Ink(At(x, y)) : 0f;

        /// <summary>Le plus noir des pixels à moins de « r » unités de (x, y) : tolérance quand on cherche un trait.</summary>
        public float InkNear(float x, float y, float r)
        {
            if (!Contains(x, y)) return 0f;
            int d = Math.Max(1, (int)MathF.Round(r * Ppu)), px = Px(x), py = Py(y);
            float best = 0f;
            for (int j = -d; j <= d; j++)
            for (int i = -d; i <= d; i++)
                best = MathF.Max(best, Ink(Pixel(px + i, py + j)));
            return best;
        }

        public static int Distance(uint a, uint b) =>
            Math.Abs((int)((a >> 16) & 0xFF) - (int)((b >> 16) & 0xFF)) + Math.Abs((int)((a >> 8) & 0xFF) - (int)((b >> 8) & 0xFF)) +
            Math.Abs((int)(a & 0xFF) - (int)(b & 0xFF));

        /// <summary>Couleur médiane (canal par canal) : un détail isolé ne la change pas.</summary>
        public static uint Median(List<uint> colors)
        {
            if (colors.Count == 0) return 0;
            uint r = 0;
            var ch = new int[colors.Count];
            for (int s = 16; s >= 0; s -= 8)
            {
                for (int i = 0; i < ch.Length; i++) ch[i] = (int)((colors[i] >> s) & 0xFF);
                Array.Sort(ch);
                r |= (uint)ch[ch.Length / 2] << s;
            }
            return r;
        }
    }

    /// <summary>
    /// Là où le dessin d'un meuble cache vraiment le sol, d'après deux photos (avec et sans lui). Ailleurs, l'image montre le
    /// sol : elle ne doit jamais être recopiée sur le meuble.
    /// </summary>
    internal sealed class ArtMask
    {
        private readonly MapPhoto _with;
        private readonly bool[] _on;

        public ArtMask(MapPhoto with, MapPhoto without)
        {
            _with = with;
            int w = with.W, h = with.H;
            _on = new bool[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
                _on[j * w + i] = ArtReader.Covered(with.Pixel(i, j), without.Pixel(i, j));
            // une partie du dessin peut avoir la couleur du sol : ce qui est entouré par le dessin en fait partie
            var inRow = new bool[w * h];
            for (int j = 0; j < h; j++) Span(j * w, 1, w, inRow);
            var inColumn = new bool[w * h];
            for (int i = 0; i < w; i++) Span(i, w, h, inColumn);
            for (int k = 0; k < _on.Length; k++) _on[k] |= inRow[k] && inColumn[k];
        }

        private void Span(int first, int step, int n, bool[] inside)
        {
            int a = 0, b = n - 1;
            while (a < n && !_on[first + a * step]) a++;
            while (b > a && !_on[first + b * step]) b--;
            for (int k = a; k <= b && k < n; k++) inside[first + k * step] = true;
        }

        public bool At(float x, float y) => _with.Contains(x, y) && _on[_with.Py(y) * _with.W + _with.Px(x)];

        /// <summary>Part (0 à 1) d'un quadrilatère de la carte couverte par le dessin ; a et b : son bas, c et d : son haut.</summary>
        public float Share(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy)
        {
            const int N = 8;
            int on = 0;
            for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                float u = 0.1f + 0.8f * (i + 0.5f) / N, t = 0.1f + 0.8f * (j + 0.5f) / N;
                float lx = ax + (cx - ax) * t, ly = ay + (cy - ay) * t, rx = bx + (dx - bx) * t, ry = by + (dy - by) * t;
                if (At(lx + (rx - lx) * u, ly + (ry - ly) * u)) on++;
            }
            return (float)on / (N * N);
        }
    }

    /// <summary>Ce que le dessin d'un meuble apprend sur lui : les bords de son dessin et sa vraie hauteur.</summary>
    internal struct ArtFit
    {
        public bool Ok;
        public float L, R, B, T; // bords du dessin (ouest, est, sud, nord), dans le monde
        public float H;          // hauteur de sa face avant dans le dessin (= sa hauteur)
        public bool Line;        // bord avant du dessus trouvé sur un trait du dessin (mesure sûre)
    }

    /// <summary>Bande de couleur d'un côté de meuble ou d'un mur, entre deux hauteurs (0 = bas, 1 = haut).</summary>
    internal struct ColorBand
    {
        public float A, B;
        public uint Rgb;
        public ColorBand(float a, float b, uint rgb) { A = a; B = b; Rgb = rgb; }
    }

    /// <summary>Lecture des dessins du jeu : bords, hauteur et couleurs d'un meuble (calculs purs, testables hors du jeu).</summary>
    internal static class ArtReader
    {
        /// <summary>
        /// Pixel couvert par le dessin du meuble : la photo « avec » diffère de la photo « sans », et ce n'est pas seulement
        /// le sol assombri (ombre dessinée autour du meuble).
        /// </summary>
        internal static bool Covered(uint with, uint without)
        {
            if (MapPhoto.Distance(with, without) < 30) return false;
            float r0 = ((without >> 16) & 0xFF) + 4f, g0 = ((without >> 8) & 0xFF) + 4f, b0 = (without & 0xFF) + 4f;
            float kr = (((with >> 16) & 0xFF) + 4f) / r0, kg = (((with >> 8) & 0xFF) + 4f) / g0, kb = ((with & 0xFF) + 4f) / b0;
            float mn = MathF.Min(kr, MathF.Min(kg, kb)), mx = MathF.Max(kr, MathF.Max(kg, kb));
            return !(mx < 0.97f && mn > 0.45f && mx - mn < 0.07f);
        }

        /// <summary>Profondeur (nord-sud) du contour en x : 0 hors du contour.</summary>
        internal static float DepthAt(IList<float> xs, IList<float> ys, float x)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0, j = xs.Count - 1; i < xs.Count; j = i++)
            {
                float a = xs[j], b = xs[i];
                if ((a > x) == (b > x)) continue;
                float y = ys[j] + (ys[i] - ys[j]) * (x - a) / (b - a);
                lo = MathF.Min(lo, y); hi = MathF.Max(hi, y);
            }
            return hi > lo ? hi - lo : 0f;
        }

        /// <summary>
        /// Mesure un meuble qui a son propre dessin, à partir de deux photos du même endroit (avec et sans lui). Dans le
        /// dessin, la colonne d'abscisse x a pour longueur hauteur + profondeur(x) × k : quand la profondeur varie (fût,
        /// caisse de biais) une régression donne la hauteur ; pour un meuble droit c'est le trait noir entre la face avant et
        /// le dessus.
        /// </summary>
        /// <param name="straight">meuble rectangulaire aligné sur la carte</param>
        public static ArtFit Fit(MapPhoto with, MapPhoto without, IList<float> xs, IList<float> ys, bool straight)
        {
            var fit = new ArtFit();
            if (with == null || without == null || with.W != without.W || with.H != without.H) return fit;
            Bounds(xs, ys, out float minX, out float minY, out float maxX, out float maxY);
            float d = maxY - minY, w = maxX - minX;
            if (w < 0.05f || d < 0.02f) return fit;

            // étendue du dessin, colonne par colonne
            int pw = with.W, ph = with.H;
            var lo = new int[pw];
            var hi = new int[pw];
            int left = int.MaxValue, right = -1, minLen = Math.Max(3, (int)(0.10f * with.Ppu));
            for (int px = 0; px < pw; px++)
            {
                lo[px] = -1; hi[px] = -1;
                int count = 0;
                for (int py = 0; py < ph; py++)
                {
                    if (!Covered(with.Pixel(px, py), without.Pixel(px, py))) continue;
                    if (lo[px] < 0) lo[px] = py;
                    hi[px] = py;
                    count++;
                }
                if (count < minLen) { lo[px] = -1; continue; }
                left = Math.Min(left, px); right = Math.Max(right, px);
            }
            if (right < left + 3) return fit;
            float ppu = with.Ppu;
            fit.L = with.X0 + left / ppu;
            fit.R = with.X0 + (right + 1) / ppu;
            // le dessin doit être celui de ce meuble : à peu près sa largeur, au même endroit
            float dw = fit.R - fit.L;
            if (dw < 0.55f * w || dw > 2.2f * w + 0.4f || fit.L > maxX || fit.R < minX) return fit;

            var los = new List<float>();
            var his = new List<float>();
            for (int px = left; px <= right; px++)
            {
                if (lo[px] < 0) continue;
                float u = (px + 0.5f - left) / (right + 1 - left);
                los.Add(with.Y0 + lo[px] / ppu);
                if (!straight || (u > 0.12f && u < 0.88f)) his.Add(with.Y0 + (hi[px] + 1) / ppu); // sauf les coins arrondis du dessin
            }
            if (los.Count < 3 || his.Count < 3) return fit;
            los.Sort(); his.Sort();
            fit.B = los[los.Count / (straight ? 14 : 40)]; // le plus bas (les pieds d'une table), sans un détail isolé
            fit.T = straight ? his[his.Count / 2] : his[his.Count - 1 - his.Count / 40];
            float total = fit.T - fit.B;
            if (total < 0.12f) return fit;

            float ratio = w / dw; // colonne du dessin -> abscisse dans le contour
            if (straight)
            {
                fit.H = LineHeight(with, fit, d, out fit.Line);
            }
            else
            {
                // moindres carrés, puis une seconde passe sans les colonnes aberrantes (objet posé dessus, tuyau...)
                float h = 0f, k = 1f;
                for (int pass = 0; pass < 3; pass++)
                {
                    float n = 0f, sx = 0f, sy = 0f, sxx = 0f, sxy = 0f;
                    for (int px = left; px <= right; px++)
                    {
                        if (lo[px] < 0) continue;
                        float x = minX + (px + 0.5f - left) / ppu * ratio;
                        float dep = DepthAt(xs, ys, x), c = (hi[px] + 1 - lo[px]) / ppu;
                        if (pass > 0 && MathF.Abs(c - h - k * dep) > (pass == 1 ? 0.12f : 0.06f) + 0.05f * total) continue;
                        n += 1f; sx += dep; sy += c; sxx += dep * dep; sxy += dep * c;
                    }
                    float det = n * sxx - sx * sx;
                    if (n < 4f) break;
                    if (det > 1e-3f * n * n * d * d)
                    {
                        k = M.Clamp((n * sxy - sx * sy) / det, 0.3f, 1.3f);
                        h = (sy - k * sx) / n;
                    }
                    else { k = 1f; h = (sy - sx) / n; }
                }
                fit.H = h;
                fit.Line = h > 0.05f;
            }
            fit.H = M.Clamp(fit.H, MathF.Min(0.05f, 0.5f * total), 0.94f * total);
            fit.Ok = true;
            return fit;
        }

        /// <summary>
        /// Hauteur d'un meuble droit : la ligne du dessin la plus noire d'un bord à l'autre, entre le bas et le haut, en
        /// préférant celle qui laisse au dessus la profondeur connue du meuble.
        /// </summary>
        private static float LineHeight(MapPhoto p, in ArtFit f, float depth, out bool found)
        {
            float total = f.T - f.B, guess = M.Clamp(total - depth, 0.05f, 0.9f * total);
            float step = 1f / p.Ppu, x0 = f.L + 0.12f * (f.R - f.L), x1 = f.R - 0.12f * (f.R - f.L);
            float best = 0f, at = guess;
            for (float z = 0.09f; z < total - 0.07f; z += step)
            {
                float line = RowInk(p, x0, x1, f.B + z), around = 0.5f * (RowInk(p, x0, x1, f.B + z - 0.07f) + RowInk(p, x0, x1, f.B + z + 0.07f));
                float s = (line - 0.6f * around) * (1f - 0.55f * M.Clamp01(MathF.Abs(z - guess) / MathF.Max(0.35f, depth)));
                if (s > best) { best = s; at = z; }
            }
            found = best >= 0.3f;
            return found ? at : guess;
        }

        private static float RowInk(MapPhoto p, float x0, float x1, float y)
        {
            float s = 0f;
            const int N = 24;
            for (int i = 0; i < N; i++) s += p.InkAt(x0 + (x1 - x0) * (i + 0.5f) / N, y);
            return s / N;
        }

        /// <summary>
        /// Hauteur d'un meuble dessiné dans l'image même de la pièce : on cherche de combien il faut décaler son contour vers
        /// le haut (et l'agrandir un peu) pour qu'il suive les traits noirs du dessin. H = 0 si rien ne correspond nettement.
        /// </summary>
        public static ArtFit FitPainted(MapPhoto p, IList<float> xs, IList<float> ys, float maxH) => FitPainted(p, xs, ys, 0.06f, maxH, 0.94f, 1.22f);

        public static ArtFit FitPainted(MapPhoto p, IList<float> xs, IList<float> ys, float minH, float maxH, float minS, float maxS)
        {
            var fit = new ArtFit();
            if (p == null) return fit;
            Bounds(xs, ys, out float minX, out float minY, out float maxX, out float maxY);
            if (!p.Contains(minX, minY) || !p.Contains(maxX, maxY + 0.2f)) return fit;
            float cx = (minX + maxX) * 0.5f, cy = (minY + maxY) * 0.5f;
            var scores = new List<float>();
            float best = 0f, bestH = 0f, bestS = 1f;
            float usual = M.Clamp(1f, minS, maxS);
            for (float s = minS; s <= maxS + 1e-4f; s += 0.04f)
            for (float h = minH; h <= maxH; h += 0.02f)
            {
                float v = LoopInk(p, xs, ys, cx, cy, s, h);
                scores.Add(v);
                v -= 0.25f * MathF.Abs(s - usual);
                if (v > best) { best = v; bestH = h; bestS = s; }
            }
            if (scores.Count == 0) return fit;
            scores.Sort();
            if (best < 0.62f || best < scores[scores.Count / 2] + 0.18f) return fit;
            fit.L = cx + (minX - cx) * bestS; fit.R = cx + (maxX - cx) * bestS;
            fit.B = cy + (minY - cy) * bestS; fit.T = cy + (maxY - cy) * bestS + bestH;
            fit.H = bestH;
            fit.Ok = fit.Line = true;
            return fit;
        }

        /// <summary>Part du contour (agrandi de s autour de son centre, décalé de h vers le haut) posée sur un trait noir.</summary>
        private static float LoopInk(MapPhoto p, IList<float> xs, IList<float> ys, float cx, float cy, float s, float h)
        {
            float sum = 0f, n = 0f;
            for (int i = 0; i < xs.Count; i++)
            {
                int j = (i + 1) % xs.Count;
                float ax = cx + (xs[i] - cx) * s, ay = cy + (ys[i] - cy) * s + h, bx = cx + (xs[j] - cx) * s, by = cy + (ys[j] - cy) * s + h;
                float l = MathF.Sqrt((bx - ax) * (bx - ax) + (by - ay) * (by - ay));
                int k = Math.Max(1, (int)(l / 0.07f));
                for (int q = 0; q < k; q++)
                {
                    float t = (q + 0.5f) / k;
                    sum += p.InkNear(ax + (bx - ax) * t, ay + (by - ay) * t, 0.03f);
                    n += 1f;
                }
            }
            return n > 0f ? sum / n : 0f;
        }

        /// <summary>
        /// Couleurs d'une face, de bas en haut, en quelques bandes nettes : la couleur médiane de chaque ligne entre x0 et x1,
        /// puis les lignes voisines de même couleur réunies. Le point (x, z) de la face est dessiné en (x, y + z). Les lignes
        /// que le dessin ne couvre pas (« shown ») prennent la couleur de leurs voisines ; aucune bande si rien n'est couvert.
        /// </summary>
        public static List<ColorBand> Bands(MapPhoto p, float x0, float x1, float yBottom, float yTop, int max = 6, ArtMask shown = null)
        {
            var bands = new List<ColorBand>();
            if (p == null || yTop - yBottom < 0.04f || !p.Contains(x0, yBottom) || !p.Contains(x1, yTop - 1e-3f)) return bands;
            int n = Math.Max(4, Math.Min(96, (int)((yTop - yBottom) * p.Ppu)));
            var row = new List<uint>();
            var sum = new float[3];
            float start = 0f, count = 0f;
            uint mean = 0;
            for (int j = 0; j < n; j++)
            {
                row.Clear();
                float y = yBottom + (yTop - yBottom) * (j + 0.5f) / n;
                for (int i = 0; i < 9; i++)
                {
                    float x = x0 + (x1 - x0) * (i + 0.5f) / 9f;
                    if (shown == null || shown.At(x, y)) row.Add(p.At(x, y));
                }
                if (row.Count < 4) continue;
                uint c = MapPhoto.Median(row);
                if (count > 0f && MapPhoto.Distance(c, mean) > 42)
                {
                    bands.Add(new ColorBand(start, (float)j / n, mean));
                    start = (float)j / n; count = 0f; sum[0] = sum[1] = sum[2] = 0f;
                }
                sum[0] += (c >> 16) & 0xFF; sum[1] += (c >> 8) & 0xFF; sum[2] += c & 0xFF;
                count += 1f;
                mean = ((uint)(sum[0] / count) << 16) | ((uint)(sum[1] / count) << 8) | (uint)(sum[2] / count);
            }
            if (count == 0f) return bands;
            bands.Add(new ColorBand(start, 1f, mean));

            // bandes trop fines (dégradé, détail) : réunies à la voisine la plus proche en couleur
            float thin = 0.035f / (yTop - yBottom);
            while (bands.Count > 1)
            {
                int pick = -1;
                float bestV = float.MaxValue;
                for (int i = 0; i < bands.Count; i++)
                {
                    float size = bands[i].B - bands[i].A;
                    if (size < thin && size < bestV) { bestV = size; pick = i; }
                }
                if (pick < 0)
                {
                    if (bands.Count <= max) break;
                    for (int i = 0; i + 1 < bands.Count; i++)
                    {
                        float v = MapPhoto.Distance(bands[i].Rgb, bands[i + 1].Rgb) * MathF.Min(bands[i].B - bands[i].A, bands[i + 1].B - bands[i + 1].A);
                        if (v < bestV) { bestV = v; pick = i; }
                    }
                    Merge(bands, pick, pick + 1);
                    continue;
                }
                int down = pick > 0 ? MapPhoto.Distance(bands[pick].Rgb, bands[pick - 1].Rgb) : int.MaxValue;
                int up = pick < bands.Count - 1 ? MapPhoto.Distance(bands[pick].Rgb, bands[pick + 1].Rgb) : int.MaxValue;
                if (down <= up) Merge(bands, pick - 1, pick); else Merge(bands, pick, pick + 1);
            }
            return bands;
        }

        /// <summary>Réunit deux bandes voisines ; la plus haute des deux donne sa couleur.</summary>
        private static void Merge(List<ColorBand> bands, int i, int j)
        {
            ColorBand a = bands[i], b = bands[j];
            bands[i] = new ColorBand(a.A, b.B, a.B - a.A >= b.B - b.A ? a.Rgb : b.Rgb);
            bands.RemoveAt(j);
        }

        /// <summary>Couleur dominante d'une zone, sans ses traits noirs (0 si la zone est hors de la photo ou toute noire).</summary>
        public static uint Dominant(MapPhoto p, float x0, float y0, float x1, float y1, MapPhoto without = null)
        {
            if (p == null || !p.Contains(x0, y0)) return 0;
            var hist = new Dictionary<uint, int>();
            var sums = new Dictionary<uint, (int R, int G, int B)>();
            int nx = Math.Max(4, Math.Min(48, (int)((x1 - x0) * p.Ppu * 0.5f))), ny = Math.Max(4, Math.Min(48, (int)((y1 - y0) * p.Ppu * 0.5f)));
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                float x = x0 + (x1 - x0) * (i + 0.5f) / nx, y = y0 + (y1 - y0) * (j + 0.5f) / ny;
                if (!p.Contains(x, y)) continue;
                uint c = p.At(x, y);
                if (MapPhoto.Luma(c) < 0.14f) continue;
                if (without != null && !Covered(c, without.At(x, y))) continue;
                uint key = ((c >> 19) & 0x1F) << 10 | ((c >> 11) & 0x1F) << 5 | ((c >> 3) & 0x1F);
                hist.TryGetValue(key, out int k);
                hist[key] = k + 1;
                sums.TryGetValue(key, out (int R, int G, int B) s);
                sums[key] = (s.R + (int)((c >> 16) & 0xFF), s.G + (int)((c >> 8) & 0xFF), s.B + (int)(c & 0xFF));
            }
            uint best = 0;
            int bestN = 0;
            foreach (KeyValuePair<uint, int> h in hist)
                if (h.Value > bestN) { bestN = h.Value; best = h.Key; }
            if (bestN == 0) return 0;
            (int r, int g, int b) = sums[best];
            return ((uint)(r / bestN) << 16) | ((uint)(g / bestN) << 8) | (uint)(b / bestN);
        }

        internal static void Bounds(IList<float> xs, IList<float> ys, out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = minY = float.MaxValue; maxX = maxY = float.MinValue;
            for (int i = 0; i < xs.Count; i++)
            {
                minX = MathF.Min(minX, xs[i]); maxX = MathF.Max(maxX, xs[i]);
                minY = MathF.Min(minY, ys[i]); maxY = MathF.Max(maxY, ys[i]);
            }
        }
    }
}
