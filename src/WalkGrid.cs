using System;
using System.Collections.Generic;

namespace AmongUs3D
{
    /// <summary>
    /// Plan de la carte en petites cases : où l'on marche, où il y a un meuble (et sa hauteur), où il y a un mur. Il sert à
    /// placer les lampes, à calculer leur lumière et leurs ombres, et à trouver du sol propre. Calculs purs, testables hors du jeu.
    /// </summary>
    internal sealed class WalkGrid
    {
        public readonly float X0, Y0, Cell;
        public readonly int W, H;
        public readonly bool[] Open;     // on y marche
        public readonly float[] Height;  // hauteur de ce qui s'y trouve : 0 = sol libre, sinon un meuble ou un mur
        public readonly float WallHeight;
        private float[] _toWall, _toObstacle;

        private WalkGrid(float x0, float y0, float cell, int w, int h, float wallHeight)
        {
            X0 = x0; Y0 = y0; Cell = cell; W = w; H = h; WallHeight = wallHeight;
            Open = new bool[w * h];
            Height = new float[w * h];
        }

        public float X(int i) => X0 + (i + 0.5f) * Cell;
        public float Y(int j) => Y0 + (j + 0.5f) * Cell;
        public int Col(float x) => (int)MathF.Floor((x - X0) / Cell);
        public int Row(float y) => (int)MathF.Floor((y - Y0) / Cell);
        public bool Inside(int i, int j) => i >= 0 && j >= 0 && i < W && j < H;

        /// <summary>Part des cases où l'on marche : ni presque nulle, ni presque totale quand le plan a été bien lu.</summary>
        public float OpenShare
        {
            get
            {
                int n = 0;
                for (int k = 0; k < Open.Length; k++) if (Open[k]) n++;
                return Open.Length == 0 ? 0f : (float)n / Open.Length;
            }
        }

        public bool IsOpen(float x, float y)
        {
            int i = Col(x), j = Row(y);
            return Inside(i, j) && Open[j * W + i];
        }

        /// <summary>Vrai dans une salle : là où l'on marche ou sur un meuble (il y a un plafond au-dessus).</summary>
        public bool InRoom(float x, float y)
        {
            int i = Col(x), j = Row(y);
            return Inside(i, j) && Height[j * W + i] < WallHeight - 1e-3f;
        }

        public float HeightAt(float x, float y)
        {
            int i = Col(x), j = Row(y);
            return Inside(i, j) ? Height[j * W + i] : WallHeight;
        }

        /// <summary>
        /// Remplit le plan à partir des collisions physiques, frontière de la zone où l'on marche : depuis une case praticable on
        /// en traverse un nombre impair dans chaque direction. Quatre directions votent (une barrière isolée en trompe une).
        /// </summary>
        public static WalkGrid Build(List<WallSeg> physical, float cell, float wallHeight, int maxCells = 1600000)
        {
            if (physical.Count == 0) return null;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (WallSeg s in physical)
            {
                x0 = MathF.Min(x0, MathF.Min(s.ax, s.bx)); x1 = MathF.Max(x1, MathF.Max(s.ax, s.bx));
                y0 = MathF.Min(y0, MathF.Min(s.ay, s.by)); y1 = MathF.Max(y1, MathF.Max(s.ay, s.by));
            }
            x0 -= 2f * cell; y0 -= 2f * cell; x1 += 2f * cell; y1 += 2f * cell;
            float area = (x1 - x0) * (y1 - y0);
            if (area / (cell * cell) > maxCells) cell = MathF.Sqrt(area / maxCells);
            var g = new WalkGrid(x0, y0, cell, (int)MathF.Ceiling((x1 - x0) / cell), (int)MathF.Ceiling((y1 - y0) / cell), wallHeight);
            var votes = new byte[g.W * g.H];
            g.Vote(physical, votes, true);
            g.Vote(physical, votes, false);
            for (int k = 0; k < votes.Length; k++)
            {
                bool open = votes[k] >= 3;
                if (votes[k] == 2) open = WallRules.Walkable(g.X(k % g.W), g.Y(k / g.W), physical);
                g.Open[k] = open;
                g.Height[k] = open ? 0f : wallHeight;
            }
            return g;
        }

        /// <summary>Compte, pour chaque case, les collisions traversées de part et d'autre le long des lignes (ou des colonnes).</summary>
        private void Vote(List<WallSeg> segs, byte[] votes, bool rows)
        {
            int lines = rows ? H : W, cells = rows ? W : H;
            var cuts = new List<float>[lines];
            foreach (WallSeg s in segs)
            {
                // coordonnée perpendiculaire (p) et le long de la ligne (q)
                float ap = rows ? s.ay : s.ax, bp = rows ? s.by : s.bx, aq = rows ? s.ax : s.ay, bq = rows ? s.bx : s.by;
                float o = rows ? Y0 : X0;
                int from = Math.Max(0, (int)MathF.Floor((MathF.Min(ap, bp) - o) / Cell - 0.5f)), to = Math.Min(lines - 1, (int)MathF.Ceiling((MathF.Max(ap, bp) - o) / Cell));
                for (int l = from; l <= to; l++)
                {
                    float p = o + (l + 0.5f) * Cell + 1.7e-4f; // jamais exactement sur un sommet
                    if ((ap > p) == (bp > p)) continue;
                    (cuts[l] ??= new List<float>()).Add(aq + (bq - aq) * (p - ap) / (bp - ap));
                }
            }
            for (int l = 0; l < lines; l++)
            {
                List<float> c = cuts[l];
                if (c == null) continue;
                c.Sort();
                int passed = 0;
                for (int k = 0; k < cells; k++)
                {
                    float q = (rows ? X0 : Y0) + (k + 0.5f) * Cell;
                    while (passed < c.Count && c[passed] < q) passed++;
                    int at = rows ? l * W + k : k * W + l;
                    votes[at] += (byte)((passed & 1) + ((c.Count - passed) & 1));
                }
            }
        }

        /// <summary>Pose un meuble : les cases de son contour prennent sa hauteur.</summary>
        public void AddObstacle(IList<float> xs, IList<float> ys, float height)
        {
            ArtReader.Bounds(xs, ys, out float x0, out float y0, out float x1, out float y1);
            for (int j = Math.Max(0, Row(y0)); j <= Math.Min(H - 1, Row(y1)); j++)
            for (int i = Math.Max(0, Col(x0)); i <= Math.Min(W - 1, Col(x1)); i++)
            {
                if (!PropShape.Contains(xs, ys, X(i), Y(j))) continue;
                int k = j * W + i;
                if (Height[k] >= WallHeight - 1e-3f || height > Height[k]) Height[k] = MathF.Min(height, WallHeight - 0.02f);
            }
            _toWall = _toObstacle = null;
        }

        /// <summary>
        /// Recoins où l'on ne marche pas mais que l'on voit d'une salle (niche, espace derrière un pupitre) : ce n'est pas un mur
        /// plein. On les atteint depuis le sol praticable sans traverser un mur, à moins de « reach » ; ils prennent la hauteur « height ».
        /// </summary>
        /// <param name="walls">murs pleine hauteur de la carte</param>
        public void FillPockets(IEnumerable<WallSeg> walls, float reach, float height)
        {
            bool[] wall = Draw(walls);
            var steps = new int[W * H];
            var queue = new Queue<int>();
            for (int k = 0; k < steps.Length; k++)
                if (Height[k] < WallHeight - 1e-3f && !wall[k]) { steps[k] = 1; queue.Enqueue(k); }
            int max = (int)(reach / Cell) + 1;
            while (queue.Count > 0)
            {
                int k = queue.Dequeue(), i = k % W, j = k / W;
                if (steps[k] > max) continue;
                if (i > 0) Visit(k - 1, k);
                if (i < W - 1) Visit(k + 1, k);
                if (j > 0) Visit(k - W, k);
                if (j < H - 1) Visit(k + W, k);
            }
            _toWall = _toObstacle = null;

            void Visit(int k, int from)
            {
                if (steps[k] != 0 || wall[k] || Height[k] < WallHeight - 1e-3f) return;
                steps[k] = steps[from] + 1;
                Height[k] = height;
                queue.Enqueue(k);
            }
        }

        /// <summary>Cases que traverse une suite de segments.</summary>
        private bool[] Draw(IEnumerable<WallSeg> segs)
        {
            var on = new bool[W * H];
            foreach (WallSeg s in segs)
            {
                float dx = s.bx - s.ax, dy = s.by - s.ay;
                int n = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt(dx * dx + dy * dy) / (0.4f * Cell)));
                for (int k = 0; k <= n; k++)
                {
                    int i = Col(s.ax + dx * k / n), j = Row(s.ay + dy * k / n);
                    if (Inside(i, j)) on[j * W + i] = true;
                }
            }
            return on;
        }

        /// <summary>
        /// Découpe le plan en salles : les endroits larges, chacun avec ses recoins, puis les couloirs entre eux. Un passage étroit
        /// ou une porte sépare deux salles. Rend le numéro de la salle de chaque case (-1 dans un mur).
        /// </summary>
        /// <param name="corridor">largeur en dessous de laquelle un passage est un couloir</param>
        /// <param name="barriers">murs et portes de la carte</param>
        public int[] Rooms(float corridor, IEnumerable<WallSeg> barriers, out int count)
        {
            bool[] stop = Draw(barriers);
            var closed = new bool[W * H];
            for (int k = 0; k < closed.Length; k++) closed[k] = stop[k] || Height[k] >= WallHeight - 1e-3f;
            float[] toWall = Distances(WallHeight - 1e-3f);
            var room = new int[W * H];
            Array.Fill(room, -1);
            var queue = new Queue<int>();
            count = 0;

            // le cœur de chaque salle : ce qui est loin des murs
            float core = 0.5f * corridor;
            for (int k = 0; k < room.Length; k++)
            {
                if (closed[k] || room[k] >= 0 || toWall[k] <= core) continue;
                Flood(k, count++, n => toWall[n] > core);
            }
            // puis ses bords, jusqu'aux murs
            var steps = new int[W * H];
            for (int k = 0; k < room.Length; k++) if (room[k] >= 0) queue.Enqueue(k);
            int reach = (int)MathF.Ceiling(1.7f * core / Cell);
            Grow(reach);
            // ce qui reste : des couloirs, ou des miettes que la salle voisine absorbe
            int least = (int)(1.2f * corridor / (Cell * Cell));
            for (int k = 0; k < room.Length; k++)
            {
                if (closed[k] || room[k] >= 0) continue;
                int size = Flood(k, count, _ => true);
                if (size >= least) { count++; continue; }
                for (int n = 0; n < room.Length; n++) if (room[n] == count) room[n] = -2; // trop petit
            }
            for (int k = 0; k < room.Length; k++)
            {
                steps[k] = 0;
                if (room[k] == -2) room[k] = -1;
                else if (room[k] >= 0) queue.Enqueue(k);
            }
            Grow(int.MaxValue);
            for (int k = 0; k < room.Length; k++) // pièce minuscule, isolée de tout
                if (!closed[k] && room[k] < 0) Flood(k, count++, _ => true);
            return room;

            int Flood(int from, int id, Func<int, bool> into)
            {
                int size = 0;
                var todo = new Queue<int>();
                room[from] = id;
                todo.Enqueue(from);
                while (todo.Count > 0)
                {
                    int k = todo.Dequeue(), i = k % W, j = k / W;
                    size++;
                    if (i > 0) Visit(k - 1);
                    if (i < W - 1) Visit(k + 1);
                    if (j > 0) Visit(k - W);
                    if (j < H - 1) Visit(k + W);
                }
                return size;

                void Visit(int n)
                {
                    if (closed[n] || room[n] != -1 || !into(n)) return;
                    room[n] = id;
                    todo.Enqueue(n);
                }
            }

            void Grow(int most)
            {
                while (queue.Count > 0)
                {
                    int k = queue.Dequeue(), i = k % W, j = k / W;
                    if (steps[k] >= most) continue;
                    if (i > 0) Visit(k - 1, k);
                    if (i < W - 1) Visit(k + 1, k);
                    if (j > 0) Visit(k - W, k);
                    if (j < H - 1) Visit(k + W, k);
                }

                void Visit(int n, int from)
                {
                    if (closed[n] || room[n] != -1) return;
                    room[n] = room[from];
                    steps[n] = steps[from] + 1;
                    queue.Enqueue(n);
                }
            }
        }

        /// <summary>Abaisse les murs d'une zone (morceaux retirés de la carte : il n'y a là que des objets bas, ou rien).</summary>
        public void Lower(float x0, float y0, float x1, float y1, Func<float, float, bool> inside, float height)
        {
            for (int j = Math.Max(0, Row(y0)); j <= Math.Min(H - 1, Row(y1)); j++)
            for (int i = Math.Max(0, Col(x0)); i <= Math.Min(W - 1, Col(x1)); i++)
                if (Height[j * W + i] >= WallHeight - 1e-3f && inside(X(i), Y(j))) Height[j * W + i] = height;
            _toWall = _toObstacle = null;
        }

        /// <summary>Distance (unités) jusqu'au mur le plus proche ; les meubles ne comptent pas.</summary>
        public float ToWall(float x, float y) => Sample(_toWall ??= Distances(WallHeight - 1e-3f), x, y);

        /// <summary>Distance jusqu'au mur ou au meuble le plus proche.</summary>
        public float ToObstacle(float x, float y) => Sample(_toObstacle ??= Distances(0.05f), x, y);

        private float Sample(float[] d, float x, float y)
        {
            float fx = M.Clamp((x - X0) / Cell - 0.5f, 0f, W - 1.001f), fy = M.Clamp((y - Y0) / Cell - 0.5f, 0f, H - 1.001f);
            int i = (int)fx, j = (int)fy;
            fx -= i; fy -= j;
            int k = j * W + i;
            float a = d[k] + (d[k + 1] - d[k]) * fx, b = d[k + W] + (d[k + W + 1] - d[k + W]) * fx;
            return a + (b - a) * fy;
        }

        /// <summary>Transformée en distance exacte (Felzenszwalb) aux cases d'au moins « limit » de haut.</summary>
        private float[] Distances(float limit)
        {
            const float Far = 1e10f;
            var d = new float[W * H];
            for (int k = 0; k < d.Length; k++) d[k] = Height[k] >= limit ? 0f : Far;
            int n = Math.Max(W, H);
            var f = new float[n];
            var o = new float[n];
            var v = new int[n];
            var z = new float[n + 1];
            for (int j = 0; j < H; j++)
            {
                for (int i = 0; i < W; i++) f[i] = d[j * W + i];
                Envelope(f, o, v, z, W);
                for (int i = 0; i < W; i++) d[j * W + i] = o[i];
            }
            for (int i = 0; i < W; i++)
            {
                for (int j = 0; j < H; j++) f[j] = d[j * W + i];
                Envelope(f, o, v, z, H);
                for (int j = 0; j < H; j++) d[j * W + i] = MathF.Sqrt(MathF.Min(o[j], Far)) * Cell;
            }
            return d;
        }

        private static void Envelope(float[] f, float[] o, int[] v, float[] z, int n)
        {
            int k = 0;
            v[0] = 0; z[0] = float.MinValue; z[1] = float.MaxValue;
            for (int q = 1; q < n; q++)
            {
                float s;
                while (true)
                {
                    int p = v[k];
                    s = (f[q] + (float)q * q - (f[p] + (float)p * p)) / (2f * q - 2f * p);
                    if (s > z[k] || k == 0) break;
                    k--;
                }
                if (s <= z[k]) { v[k] = q; z[k + 1] = float.MaxValue; continue; }
                k++;
                v[k] = q; z[k] = s; z[k + 1] = float.MaxValue;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                o[q] = (float)(q - v[k]) * (q - v[k]) + f[v[k]];
            }
        }

        /// <summary>
        /// Vrai si rien ne coupe le trajet de (ax, ay, az) à (bx, by, bz) : ni un mur, ni un meuble plus haut que le rayon à cet
        /// endroit. Les « skip » premières unités sont ignorées (on part souvent du pied d'un mur ou d'un meuble).
        /// </summary>
        public bool Clear(float ax, float ay, float az, float bx, float by, float bz, float skip = 0f)
        {
            float dx = bx - ax, dy = by - ay, len = MathF.Sqrt(dx * dx + dy * dy);
            int steps = (int)(len / (0.8f * Cell));
            if (steps < 1) return true;
            float inv = 1f / Cell;
            for (int s = 1; s < steps; s++)
            {
                float t = (float)s / steps;
                if (t * len < skip) continue;
                int i = (int)((ax + dx * t - X0) * inv), j = (int)((ay + dy * t - Y0) * inv);
                if (i < 0 || j < 0 || i >= W || j >= H) return false;
                float h = Height[j * W + i];
                if (h > 0f && h > az + (bz - az) * t) return false;
            }
            return true;
        }
    }
}
