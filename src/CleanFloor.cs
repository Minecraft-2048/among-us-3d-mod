using System;
using System.Collections.Generic;

namespace AmongUs3D
{
    /// <summary>
    /// Sol propre sous les meubles : un meuble dessiné dans l'image même de la pièce resterait visible à plat autour de son
    /// volume 3D. Les sols du jeu sont faits de motifs qui se répètent (carrelage, plaques) : on cherche de combien décaler
    /// l'image pour que le sol retombe exactement sur lui-même, puis on recopie des morceaux dégagés par-dessus le dessin.
    /// Calculs purs, testables hors du jeu.
    /// </summary>
    internal sealed class CleanFloor
    {
        /// <summary>Morceaux trouvés pour un meuble : une grille de cases, chacune avec le décalage où prendre son sol.</summary>
        public sealed class Patch
        {
            public float X0, Y0, Cost;
            public int W, H, Pieces;
            public float[] Dx, Dy;      // NaN : case laissée telle quelle
            public bool[] Core;         // cases du dessin à cacher ; les autres ne servent qu'au fondu autour
            public Shape Standing;      // ce que le dessin montre au-dessus de l'emprise (feuilles...) ; null : rien
        }

        /// <summary>Morceau de dessin découpé : des triangles, en coordonnées de la carte.</summary>
        public sealed class Shape { public readonly List<float> X = new List<float>(), Y = new List<float>(); public readonly List<int> Tris = new List<int>(); }

        public const float Cell = 0.12f;
        /// <summary>Écart de couleur toléré entre le sol et le même sol décalé (moyenne quadratique, somme des trois canaux).</summary>
        public const float Tolerance = 42f;
        private const float Around = 1.3f;   // largeur du sol examiné autour du dessin
        private const float Grow = 0.9f;     // jusqu'où le dessin peut dépasser de la zone annoncée (feuilles d'une plante...)
        private const int Kept = 60;

        private readonly MapPhoto _map;
        private readonly WalkGrid _plan;
        private readonly bool[] _free;       // case de sol nu : on y marche, et aucun meuble n'y est dessiné

        /// <param name="drawn">vrai là où l'image de la carte montre un meuble</param>
        public CleanFloor(MapPhoto map, WalkGrid plan, Func<float, float, bool> drawn)
        {
            _map = map; _plan = plan;
            _free = new bool[plan.W * plan.H];
            for (int j = 0; j < plan.H; j++)
            for (int i = 0; i < plan.W; i++)
            {
                int k = j * plan.W + i;
                _free[k] = plan.Open[k] && plan.Height[k] <= 0f && !drawn(plan.X(i), plan.Y(j));
            }
        }

        private bool Free(float x, float y)
        {
            int i = _plan.Col(x), j = _plan.Row(y);
            return _plan.Inside(i, j) && _free[j * _plan.W + i];
        }

        /// <summary>
        /// Vrai si le dessin d'un objet dont l'emprise au sol est (xs, ys) passe par (x, y), à « margin » près : le jeu dessine un
        /// point à la hauteur z décalé de z vers le nord, donc l'emprise balaie h unités vers le nord.
        /// </summary>
        public static bool Swept(IList<float> xs, IList<float> ys, float h, float margin, float x, float y)
        {
            Span<float> cuts = stackalloc float[16];
            for (int s = -1; s <= 1; s++)
            {
                float px = x + s * margin;
                int n = 0;
                for (int i = 0, j = xs.Count - 1; i < xs.Count; j = i++)
                {
                    if ((xs[j] > px) == (xs[i] > px) || n == cuts.Length) continue;
                    cuts[n++] = ys[j] + (ys[i] - ys[j]) * (px - xs[j]) / (xs[i] - xs[j]);
                }
                cuts.Slice(0, n).Sort();
                for (int k = 0; k + 1 < n; k += 2)
                    if (y >= cuts[k] - margin && y <= cuts[k + 1] + h + margin) return true;
            }
            return false;
        }

        /// <param name="covered">vrai sur le dessin à cacher</param>
        /// <param name="reach">distance maximale où prendre du sol</param>
        /// <returns>null si le sol alentour n'a pas de motif reconnaissable, ou pas assez de place dégagée</returns>
        public Patch Find(float x0, float y0, float x1, float y1, Func<float, float, bool> covered, float reach)
        {
            float room = Around + 2f * Cell;
            var p = new Patch { X0 = x0 - room, Y0 = y0 - room };
            p.W = (int)MathF.Ceiling((x1 - x0 + 2f * room) / Cell); p.H = (int)MathF.Ceiling((y1 - y0 + 2f * room) / Cell);
            int count = p.W * p.H;
            p.Core = new bool[count];
            p.Dx = new float[count]; p.Dy = new float[count];
            Array.Fill(p.Dx, float.NaN); Array.Fill(p.Dy, float.NaN);
            var core = new List<int>();
            for (int k = 0; k < count; k++)
            {
                float x = X(p, k), y = Y(p, k), e = 0.45f * Cell;
                if (!covered(x, y) && !covered(x - e, y - e) && !covered(x + e, y - e) && !covered(x - e, y + e) && !covered(x + e, y + e)) continue;
                p.Core[k] = true;
                if (_plan.InRoom(x, y)) core.Add(k);
            }
            if (core.Count == 0) return null;

            // le sol alentour : ce qui doit retomber sur lui-même
            int[] away = Steps(p, (int)MathF.Ceiling(Around / Cell));
            var all = new List<(float X, float Y, uint Rgb)>();
            for (int k = 0; k < count; k++)
            {
                if (p.Core[k] || away[k] < 0) continue;
                for (int s = 0; s < 2; s++)
                {
                    float x = X(p, k) + 0.47f * Cell * s, y = Y(p, k) + 0.47f * Cell * s;
                    if (Free(x, y) && _map.Contains(x, y)) all.Add((x, y, _map.At(x, y)));
                }
            }
            if (all.Count < 80) return null;
            var few = Every(all, 170);
            var fine = Every(all, 1200);
            var probe = new List<(float X, float Y)>();
            for (int k = 0; k < core.Count; k += Math.Max(1, core.Count / 60)) probe.Add((X(p, core[k]), Y(p, core[k])));

            // tous les décalages possibles, puis les meilleurs au pixel près
            float step = MathF.Max(0.05f, 1f / _map.Ppu);
            int n = (int)(reach / step);
            var best = new List<(float Cost, float X, float Y)>();
            for (int j = -n; j <= n; j++)
            for (int i = -n; i <= n; i++)
            {
                float ox = i * step, oy = j * step, limit = best.Count < Kept ? 75f : best[best.Count - 1].Cost;
                if (ox * ox + oy * oy > reach * reach) continue;
                int hits = 0;
                foreach ((float x, float y) in probe) if (Free(x + ox, y + oy)) hits++;
                if (hits < 0.12f * probe.Count) continue;
                float c = Cost(few, ox, oy, limit);
                if (c < limit) Keep(best, c, ox, oy);
            }
            var offers = new List<(float Cost, float X, float Y)>();
            foreach ((float _, float bx, float by) in best)
            {
                float cost = float.MaxValue, fx = 0f, fy = 0f;
                for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    float ox = bx + 0.4f * i * step, oy = by + 0.4f * j * step, c = Cost(fine, ox, oy, cost);
                    if (c < cost) { cost = c; fx = ox; fy = oy; }
                }
                if (cost <= 1.5f * Tolerance) offers.Add((cost, fx, fy));
            }
            // ce qui ne retombe presque jamais sur du sol n'en est pas (feuille d'une plante, papier) : mis de côté
            var floor = Alike(all, offers);
            if (floor.Count < 80) return null;
            fine = Every(floor, 1200);
            for (int o = offers.Count - 1; o >= 0; o--)
            {
                float cost = Cost(fine, offers[o].X, offers[o].Y, Tolerance);
                if (cost <= Tolerance) offers[o] = (cost, offers[o].X, offers[o].Y);
                else offers.RemoveAt(o);
            }
            if (offers.Count == 0) return null;
            offers.Sort((a, b) => a.Cost.CompareTo(b.Cost));
            p.Cost = offers[0].Cost;
            List<uint> palette = Palette(floor);

            // d'abord les décalages qui tombent juste, chacun là où il couvre le plus ; les autres seulement s'il reste des trous
            var usable = new bool[offers.Count][];
            foreach (float limit in new[] { p.Cost + 4f, Tolerance })
                while (true)
                {
                    int pick = -1, most = Math.Max(3, core.Count / 60);
                    for (int o = 0; o < offers.Count && offers[o].Cost <= limit; o++)
                    {
                        usable[o] ??= Usable(p, core, offers[o].X, offers[o].Y, palette);
                        int hits = 0;
                        foreach (int k in core) if (float.IsNaN(p.Dx[k]) && usable[o][k]) hits++;
                        if (hits > most) { most = hits; pick = o; }
                    }
                    if (pick < 0) break;
                    foreach (int k in core)
                        if (float.IsNaN(p.Dx[k]) && usable[pick][k]) { p.Dx[k] = offers[pick].X; p.Dy[k] = offers[pick].Y; }
                    p.Pieces++;
                }

            int missing = 0;
            foreach (int k in core) if (float.IsNaN(p.Dx[k])) missing++;
            if (missing > 0.12f * core.Count) return null;
            Overflow(p, offers, palette);
            Spread(p);
            return p;
        }

        private static float X(Patch p, int k) => p.X0 + (k % p.W + 0.5f) * Cell;
        private static float Y(Patch p, int k) => p.Y0 + (k / p.W + 0.5f) * Cell;

        /// <summary>Nombre de cases jusqu'au dessin (0 dessus), -1 au-delà de « most ».</summary>
        private static int[] Steps(Patch p, int most)
        {
            var d = new int[p.W * p.H];
            var queue = new Queue<int>();
            for (int k = 0; k < d.Length; k++) { d[k] = p.Core[k] ? 0 : -1; if (p.Core[k]) queue.Enqueue(k); }
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                if (d[k] >= most) continue;
                foreach (int n in Neighbours(p, k)) if (d[n] < 0) { d[n] = d[k] + 1; queue.Enqueue(n); }
            }
            return d;
        }

        private static IEnumerable<int> Neighbours(Patch p, int k)
        {
            int i = k % p.W, j = k / p.W;
            for (int b = -1; b <= 1; b++)
            for (int a = -1; a <= 1; a++)
                if ((a != 0 || b != 0) && i + a >= 0 && j + b >= 0 && i + a < p.W && j + b < p.H) yield return (j + b) * p.W + i + a;
        }

        private static List<(float X, float Y, uint Rgb)> Every(List<(float X, float Y, uint Rgb)> all, int most)
        {
            if (all.Count <= most) return all;
            var some = new List<(float, float, uint)>(most);
            for (int k = 0; k < most; k++) some.Add(all[(int)((long)k * all.Count / most)]);
            return some;
        }

        /// <summary>Points du sol qui se retrouvent à l'identique avec au moins un tiers des décalages possibles.</summary>
        private List<(float X, float Y, uint Rgb)> Alike(List<(float X, float Y, uint Rgb)> all, List<(float Cost, float X, float Y)> offers)
        {
            var kept = new List<(float, float, uint)>(all.Count);
            foreach ((float x, float y, uint rgb) in all)
            {
                int seen = 0, odd = 0;
                foreach ((float _, float ox, float oy) in offers)
                {
                    if (!Free(x + ox, y + oy)) continue;
                    seen++;
                    if (MapPhoto.Distance(rgb, _map.At(x + ox, y + oy)) > 60) odd++;
                }
                if (seen < 3 || 3 * odd <= 2 * seen) kept.Add((x, y, rgb));
            }
            return kept;
        }

        /// <summary>Couleurs courantes de ce sol (dalles, joints), sans les détails isolés.</summary>
        private static List<uint> Palette(List<(float X, float Y, uint Rgb)> all)
        {
            var bins = new Dictionary<uint, (int N, uint Rgb)>();
            foreach ((float _, float _, uint c) in all)
            {
                uint key = ((c >> 20) & 0xF) << 8 | ((c >> 12) & 0xF) << 4 | ((c >> 4) & 0xF);
                bins.TryGetValue(key, out (int N, uint Rgb) b);
                bins[key] = (b.N + 1, c);
            }
            var list = new List<uint>();
            foreach ((int n, uint rgb) in bins.Values) if (n >= 0.01f * all.Count) list.Add(rgb);
            return list;
        }

        /// <summary>
        /// Écart entre le sol et le même sol décalé, là où les deux sont dégagés. Un point très différent (détail, feuille d'une
        /// plante) ne compte pas plus qu'un joint mal placé. Infini s'il n'y a pas assez de points communs.
        /// </summary>
        private float Cost(List<(float X, float Y, uint Rgb)> floor, float ox, float oy, float limit)
        {
            if (limit > 1e4f) limit = 1e4f;
            float sum = 0f, stop = limit * limit * floor.Count;
            int n = 0;
            foreach ((float x, float y, uint rgb) in floor)
            {
                if (!Free(x + ox, y + oy)) continue;
                float d = Math.Min(75, MapPhoto.Distance(rgb, _map.At(x + ox, y + oy)));
                sum += d * d;
                n++;
                if (sum > stop) return float.MaxValue;
            }
            return n < 0.4f * floor.Count ? float.MaxValue : MathF.Sqrt(sum / n);
        }

        /// <summary>Cases que ce décalage peut couvrir : du sol dégagé, sans rien d'étranger dessus (grille, trappe, papier).</summary>
        private bool[] Usable(Patch p, List<int> cells, float ox, float oy, List<uint> palette)
        {
            var ok = new bool[p.W * p.H];
            foreach (int k in cells) ok[k] = Clean(X(p, k) + ox, Y(p, k) + oy, palette);
            return ok;
        }

        private bool Clean(float x, float y, List<uint> palette)
        {
            const float e = 0.42f * Cell;
            for (int b = -1; b <= 1; b++)
            for (int a = -1; a <= 1; a++)
            {
                float px = x + a * e, py = y + b * e;
                if (!Free(px, py) || !_map.Contains(px, py)) return false;
                uint c = _map.At(px, py);
                bool known = false;
                foreach (uint q in palette) if (MapPhoto.Distance(c, q) < 60) { known = true; break; }
                if (!known) return false;
            }
            return true;
        }

        /// <summary>Le dessin dépasse parfois de la zone annoncée : on l'agrandit tant que l'image ne montre pas le sol attendu.</summary>
        private void Overflow(Patch p, List<(float Cost, float X, float Y)> offers, List<uint> palette)
        {
            var depth = new int[p.W * p.H];
            var queue = new Queue<int>();
            for (int k = 0; k < depth.Length; k++) if (p.Core[k]) queue.Enqueue(k);
            int most = (int)(Grow / Cell);
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                if (depth[k] >= most) continue;
                foreach (int n in Neighbours(p, k))
                {
                    if (p.Core[n]) continue;
                    float x = X(p, n), y = Y(p, n);
                    if (!Free(x, y) || !Source(p, n, k, offers, palette, out float dx, out float dy)) continue;
                    int odd = 0;
                    const float e = 0.33f * Cell;
                    for (int b = -1; b <= 1; b++)
                    for (int a = -1; a <= 1; a++)
                        if (MapPhoto.Distance(_map.At(x + a * e, y + b * e), _map.At(x + a * e + dx, y + b * e + dy)) > 70) odd++;
                    if (odd < 2) continue;
                    p.Core[n] = true; p.Dx[n] = dx; p.Dy[n] = dy;
                    depth[n] = depth[k] + 1;
                    queue.Enqueue(n);
                }
            }
            // une case de fondu tout autour
            var rim = new List<(int K, float Dx, float Dy)>();
            for (int k = 0; k < depth.Length; k++)
            {
                if (p.Core[k] || !_plan.InRoom(X(p, k), Y(p, k))) continue;
                int near = -1;
                foreach (int n in Neighbours(p, k)) if (p.Core[n] && !float.IsNaN(p.Dx[n])) { near = n; break; }
                if (near >= 0 && Source(p, k, near, offers, palette, out float dx, out float dy)) rim.Add((k, dx, dy));
            }
            foreach ((int k, float dx, float dy) in rim) { p.Dx[k] = dx; p.Dy[k] = dy; }
        }

        /// <summary>
        /// Ce qui, dans le dessin, dépasse au nord de l'emprise d'un objet : les feuilles d'une plante, un écran posé sur un
        /// pupitre. Le volume 3D ne le montre pas ; découpé le long de son contour (tout ce qui n'est ni le sol ni une ombre), il
        /// pourra être dressé debout. Null si ce n'est que des détails, ou si c'est plutôt à côté de l'objet (un dessin au sol).
        /// </summary>
        /// <param name="solid">vrai sur la partie du dessin que montre déjà le volume 3D</param>
        /// <param name="foot">où le sol touche la découpe (y) : rien n'est pris plus bas</param>
        /// <param name="top">haut (y) de la partie du dessin que montre le volume 3D</param>
        public Shape CutOut(Patch p, Func<float, float, bool> solid, float foot, float top)
        {
            int x0 = _map.Px(p.X0), y0 = _map.Py(MathF.Max(foot, p.Y0)), w = _map.Px(p.X0 + p.W * Cell) - x0 + 1, h = _map.Py(p.Y0 + p.H * Cell) - y0 + 1;
            if (w < 3 || h < 3) return null;
            float px = 1f / _map.Ppu;
            var ink = new float[w * h];
            bool any = false;
            for (int j = 1; j < h - 1; j++)
            for (int i = 1; i < w - 1; i++)
            {
                float x = _map.X0 + (x0 + i + 0.5f) * px, y = _map.Y0 + (y0 + j + 0.5f) * px;
                int a = (int)MathF.Floor((x - p.X0) / Cell), b = (int)MathF.Floor((y - p.Y0) / Cell);
                if (a < 0 || b < 0 || a >= p.W || b >= p.H) continue;
                int k = b * p.W + a;
                if (!p.Core[k] || float.IsNaN(p.Dx[k]) || solid(x, y)) continue;
                ink[j * w + i] = Drawn(_map.At(x, y), _map.At(x + p.Dx[k], y + p.Dy[k]));
                any |= ink[j * w + i] >= 0.5f;
            }
            if (!any) return null;
            DropSpecks(ink, w, h, 14);

            float above = 0f, below = 0f;
            for (int k = 0; k < ink.Length; k++)
                if (ink[k] >= 0.5f) { if (_map.Y0 + (y0 + k / w + 0.5f) * px > top) above += px * px; else below += px * px; }
            if (above < 0.06f || above < 1.5f * below) return null;

            // contour lissé entre les pixels (« marching squares ») ; l'intérieur, plein, en longues bandes
            var s = new Shape();
            Span<float> qx = stackalloc float[8], qy = stackalloc float[8], v = stackalloc float[4];
            for (int j = 0; j + 1 < h; j++)
            {
                int from = -1;
                for (int i = 0; i + 1 < w; i++)
                {
                    v[0] = ink[j * w + i]; v[1] = ink[(j + 1) * w + i]; v[2] = ink[(j + 1) * w + i + 1]; v[3] = ink[j * w + i + 1];
                    bool full = v[0] >= 0.5f && v[1] >= 0.5f && v[2] >= 0.5f && v[3] >= 0.5f;
                    if (full) { if (from < 0) from = i; if (i + 2 < w) continue; }
                    if (from >= 0)
                    {
                        qx[0] = qx[1] = from; qx[2] = qx[3] = full ? i + 1 : i;
                        qy[0] = qy[3] = j; qy[1] = qy[2] = j + 1;
                        Fan(qx, qy, 4);
                        from = -1;
                        if (full) continue;
                    }
                    int n = 0;
                    for (int c = 0; c < 4; c++)
                    {
                        int d = (c + 1) & 3;
                        float ax = i + (c >= 2 ? 1 : 0), ay = j + (c == 1 || c == 2 ? 1 : 0), bx = i + (d >= 2 ? 1 : 0), by = j + (d == 1 || d == 2 ? 1 : 0);
                        if (v[c] >= 0.5f) { qx[n] = ax; qy[n++] = ay; }
                        if ((v[c] >= 0.5f) == (v[d] >= 0.5f)) continue;
                        float t = (0.5f - v[c]) / (v[d] - v[c]);
                        qx[n] = ax + (bx - ax) * t; qy[n++] = ay + (by - ay) * t;
                    }
                    if (n >= 3) Fan(qx, qy, n);
                }
            }
            return s;

            void Fan(Span<float> fx, Span<float> fy, int n)
            {
                int first = s.X.Count;
                for (int k = 0; k < n; k++) { s.X.Add(_map.X0 + (x0 + fx[k] + 0.5f) * px); s.Y.Add(_map.Y0 + (y0 + fy[k] + 0.5f) * px); }
                for (int k = 1; k + 1 < n; k++) { s.Tris.Add(first); s.Tris.Add(first + k); s.Tris.Add(first + k + 1); }
            }
        }

        /// <summary>1 si ce pixel est un dessin, 0 si c'est le sol attendu ou une ombre ; entre les deux sur un bord adouci.</summary>
        private static float Drawn(uint here, uint floor)
        {
            float kr = (((here >> 16) & 0xFF) + 4f) / (((floor >> 16) & 0xFF) + 4f), kg = (((here >> 8) & 0xFF) + 4f) / (((floor >> 8) & 0xFF) + 4f), kb = ((here & 0xFF) + 4f) / ((floor & 0xFF) + 4f);
            float mn = MathF.Min(kr, MathF.Min(kg, kb)), mx = MathF.Max(kr, MathF.Max(kg, kb));
            if (mx < 0.97f && mx - mn < 0.08f) return M.Clamp01((0.75f - 0.5f * (mn + mx)) / 0.5f); // seulement plus sombre : une ombre, ou le bord d'un trait noir
            return M.Clamp01((MapPhoto.Distance(here, floor) - 15f) / 75f);
        }

        /// <summary>Efface les petites taches isolées.</summary>
        private static void DropSpecks(float[] ink, int w, int h, int least)
        {
            var seen = new bool[ink.Length];
            var part = new List<int>();
            for (int s = 0; s < ink.Length; s++)
            {
                if (seen[s] || ink[s] < 0.5f) continue;
                part.Clear();
                part.Add(s);
                seen[s] = true;
                for (int q = 0; q < part.Count; q++)
                {
                    int k = part[q], i = k % w, j = k / w;
                    for (int b = -1; b <= 1; b++)
                    for (int a = -1; a <= 1; a++)
                    {
                        int n = (j + b) * w + i + a;
                        if (i + a < 0 || j + b < 0 || i + a >= w || j + b >= h || seen[n] || ink[n] < 0.5f) continue;
                        seen[n] = true;
                        part.Add(n);
                    }
                }
                if (part.Count < least) foreach (int k in part) ink[k] = 0f;
            }
        }

        /// <summary>D'où prendre le sol d'une case : comme sa voisine si possible, sinon du meilleur décalage qui convient.</summary>
        private bool Source(Patch p, int k, int near, List<(float Cost, float X, float Y)> offers, List<uint> palette, out float dx, out float dy)
        {
            float x = X(p, k), y = Y(p, k);
            dx = p.Dx[near]; dy = p.Dy[near];
            if (!float.IsNaN(dx) && Clean(x + dx, y + dy, palette)) return true;
            foreach ((float cost, float ox, float oy) in offers)
            {
                if (cost > p.Cost + 4f) break;
                if (!Clean(x + ox, y + oy, palette)) continue;
                dx = ox; dy = oy;
                return true;
            }
            return false;
        }

        /// <summary>Les derniers trous (au milieu, sous le meuble) répètent la case voisine.</summary>
        private void Spread(Patch p)
        {
            var queue = new Queue<int>();
            for (int k = 0; k < p.Core.Length; k++) if (p.Core[k] && !float.IsNaN(p.Dx[k])) queue.Enqueue(k);
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                foreach (int n in Neighbours(p, k))
                {
                    if (!p.Core[n] || !float.IsNaN(p.Dx[n]) || !_plan.InRoom(X(p, n), Y(p, n))) continue;
                    p.Dx[n] = p.Dx[k] + X(p, k) - X(p, n); p.Dy[n] = p.Dy[k] + Y(p, k) - Y(p, n);
                    queue.Enqueue(n);
                }
            }
        }

        private static void Keep(List<(float Cost, float X, float Y)> best, float cost, float x, float y)
        {
            for (int k = 0; k < best.Count; k++)
            {
                if (MathF.Abs(best[k].X - x) + MathF.Abs(best[k].Y - y) > 0.25f) continue;
                if (best[k].Cost <= cost) return; // un voisin fait déjà mieux
                best.RemoveAt(k);
                break;
            }
            int at = best.Count;
            while (at > 0 && best[at - 1].Cost > cost) at--;
            best.Insert(at, (cost, x, y));
            if (best.Count > Kept) best.RemoveAt(best.Count - 1);
        }
    }
}
