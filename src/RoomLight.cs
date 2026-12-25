using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace AmongUs3D
{
    /// <summary>Lampe de plafond : son centre et ses demi-dimensions.</summary>
    internal struct CeilingLamp { public float X, Y, Hx, Hy; }

    /// <summary>
    /// Lumière des salles du décor habituel : des lampes au milieu des pièces et des couloirs, la lumière qu'elles envoient sur
    /// les murs et les meubles, et les ombres douces du sol. Calculé une fois par carte, sur son plan (<see cref="WalkGrid"/>).
    /// Sans plafond (en plein air), il ne reste que l'ombre au pied des murs et des meubles.
    /// Calculs purs, sans aucun type Unity : ils peuvent tourner à côté du jeu, et être testés hors de lui.
    /// </summary>
    internal sealed class RoomLight
    {
        private const float Reach = 7f;                           // au-delà, une lampe n'éclaire plus
        private const float Core = 1.2f;                          // plus loin que cela d'un mur : une pièce, pas un couloir
        private const float RoomPitch = 3.5f, HallPitch = 3.6f;   // écart des lampes dans une pièce, dans un couloir
        private const float CloseBy = 2.4f;                       // jamais deux lampes plus proches, même derrière un mur
        private const float RoomStep = 0.25f;                     // finesse de la lumière d'ensemble

        private readonly WalkGrid _g;
        private readonly float _top;
        private readonly List<CeilingLamp> _lamps = new List<CeilingLamp>();
        private float[] _room;
        private int _rw, _rh;

        public IReadOnlyList<CeilingLamp> Lamps => _lamps;
        /// <summary>Vrai sous un plafond : il y a des lampes, et des coins sombres.</summary>
        public readonly bool Roof;

        /// <summary>Lumière du sol (0 à 255), en points de 1 / FloorPpu ; première ligne au sud. Voir <see cref="BakeFloor"/>.</summary>
        public byte[] Floor { get; private set; }
        public int FloorW { get; private set; }
        public int FloorH { get; private set; }
        public float FloorPpu { get; private set; }
        public float X0 => _g.X0;
        public float Y0 => _g.Y0;

        /// <param name="lampHeight">hauteur des lampes (juste sous le plafond)</param>
        public RoomLight(WalkGrid grid, float lampHeight, bool roof)
        {
            _g = grid;
            _top = lampHeight;
            Roof = roof;
            // préparés ici : ensuite, le plan n'est plus que lu (depuis plusieurs fils à la fois)
            _g.ToWall(0f, 0f);
            _g.ToObstacle(0f, 0f);
            if (!roof) return;
            PlaceLamps();
            BakeRoom();
        }

        // ------------------------------------------------------------------ lampes

        private void PlaceLamps()
        {
            const float step = 0.2f;
            int w = (int)(_g.W * _g.Cell / step) + 1, h = (int)(_g.H * _g.Cell / step) + 1;
            var wall = new float[w * h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = X(i), y = Y(j);
                wall[j * w + i] = _g.InRoom(x, y) ? _g.ToWall(x, y) : 0f;
            }

            // 1) grandes pièces : leur milieu (loin des murs) reçoit des rangées régulières
            var seen = new bool[w * h];
            var queue = new List<int>();
            for (int k0 = 0; k0 < wall.Length; k0++)
            {
                if (seen[k0] || wall[k0] < Core) continue;
                int i0 = w, i1 = -1, j0 = h, j1 = -1;
                queue.Clear();
                queue.Add(k0);
                seen[k0] = true;
                for (int q = 0; q < queue.Count; q++)
                {
                    int k = queue[q], i = k % w, j = k / w;
                    i0 = Math.Min(i0, i); i1 = Math.Max(i1, i); j0 = Math.Min(j0, j); j1 = Math.Max(j1, j);
                    Visit(k - 1, i > 0); Visit(k + 1, i < w - 1); Visit(k - w, j > 0); Visit(k + w, j < h - 1);
                }
                if (queue.Count * step * step < 0.25f) continue; // petit élargissement d'un couloir
                float ax = X(i0) - Core, ay = Y(j0) - Core, sx = X(i1) + Core - ax, sy = Y(j1) + Core - ay;
                int nx = Math.Max(1, (int)MathF.Round(sx / RoomPitch)), ny = Math.Max(1, (int)MathF.Round(sy / RoomPitch));
                bool wide = sx >= 0.8f * sy;
                for (int b = 0; b < ny; b++)
                for (int a = 0; a < nx; a++)
                {
                    float x = ax + sx * (a + 0.5f) / nx, y = ay + sy * (b + 0.5f) / ny;
                    if (!_g.InRoom(x, y) || _g.ToWall(x, y) < 0.75f || TooClose(x, y)) continue;
                    _lamps.Add(new CeilingLamp { X = x, Y = y, Hx = wide ? 0.52f : 0.17f, Hy = wide ? 0.17f : 0.52f });
                }
            }

            // 2) couloirs et recoins : le long de leur milieu, en commençant par les endroits les plus larges
            var spots = new List<(float T, float X, float Y)>();
            for (int j = 1; j < h - 1; j++)
            for (int i = 1; i < w - 1; i++)
            {
                int k = j * w + i;
                float t = wall[k];
                if (t < 0.3f) continue;
                if (t < MathF.Max(wall[k - 1], wall[k + 1]) - 0.01f && t < MathF.Max(wall[k - w], wall[k + w]) - 0.01f) continue;
                spots.Add((MathF.Round(MathF.Min(t, 1f) * 5f), X(i), Y(j)));
            }
            spots.Sort((a, b) => a.T != b.T ? b.T.CompareTo(a.T) : a.Y != b.Y ? a.Y.CompareTo(b.Y) : a.X.CompareTo(b.X));
            foreach ((float _, float x, float y) in spots)
            {
                if (TooClose(x, y)) continue;
                float room = _g.ToWall(x, y), size = MathF.Min(1f, room / 0.5f);
                bool along = FreeRun(x, y, 1f, 0f) >= FreeRun(x, y, 0f, 1f);
                _lamps.Add(new CeilingLamp { X = x, Y = y, Hx = (along ? 0.40f : 0.14f) * size, Hy = (along ? 0.14f : 0.40f) * size });
            }

            float X(int i) => _g.X0 + (i + 0.5f) * step;
            float Y(int j) => _g.Y0 + (j + 0.5f) * step;
            void Visit(int k, bool inside)
            {
                if (!inside || seen[k] || wall[k] < Core) return;
                seen[k] = true;
                queue.Add(k);
            }
        }

        private bool TooClose(float x, float y)
        {
            float z = _g.WallHeight - 0.01f; // au-dessus des meubles : seuls les murs séparent deux lampes
            foreach (CeilingLamp l in _lamps)
            {
                float dx = l.X - x, dy = l.Y - y, d2 = dx * dx + dy * dy;
                if (d2 < CloseBy * CloseBy) return true;
                if (d2 < HallPitch * HallPitch && _g.Clear(x, y, z, l.X, l.Y, z)) return true;
            }
            return false;
        }

        /// <summary>Longueur libre de part et d'autre du point, dans une direction (4 unités au plus de chaque côté).</summary>
        private float FreeRun(float x, float y, float dx, float dy)
        {
            float sum = 0f;
            for (int side = -1; side <= 1; side += 2)
                for (float s = 0.2f; s <= 4f && _g.InRoom(x + side * s * dx, y + side * s * dy); s += 0.2f) sum += 0.2f;
            return sum;
        }

        // ------------------------------------------------------------------ lumière

        /// <summary>Linéaire, puis de plus en plus serrée : les endroits les plus éclairés ne sont pas coupés net.</summary>
        private static float Tone(float v) => v < 0.6f ? v : 0.6f + 0.4f * (1f - MathF.Exp(-(v - 0.6f) / 0.4f));

        private static uint Mix(uint h) { h ^= h >> 15; h *= 0x85EBCA6B; h ^= h >> 13; h *= 0xC2B2AE35; return h ^ (h >> 16); }

        /// <summary>
        /// Lumière reçue directement des lampes par une surface tournée vers (nx, ny, nz) ; 1 = au sol, juste sous une lampe.
        /// Chaque lampe compte pour n × n points tirés sur sa surface : le bord des ombres est doux.
        /// </summary>
        private float Direct(float x, float y, float z, float nx, float ny, float nz, bool furniture, int n, uint seed)
        {
            float sum = 0f, high = _g.WallHeight - 0.01f;
            for (int i = 0; i < _lamps.Count; i++)
            {
                CeilingLamp l = _lamps[i];
                float lx = l.X - x, ly = l.Y - y;
                if (lx * lx + ly * ly > Reach * Reach) continue;
                float part = 0f;
                for (int b = 0; b < n; b++)
                for (int a = 0; a < n; a++)
                {
                    seed = Mix(seed + 0x9E3779B9u);
                    float u = ((a + (seed & 0xFFFF) / 65536f) / n * 2f - 1f) * l.Hx, v = ((b + (seed >> 16) / 65536f) / n * 2f - 1f) * l.Hy;
                    float ex = lx + u, ey = ly + v, ez = _top - z, d2 = ex * ex + ey * ey + ez * ez, d = MathF.Sqrt(d2);
                    float cos = (ex * nx + ey * ny + ez * nz) / d;
                    if (cos <= 0f || ez <= 0f) continue;
                    bool clear = furniture ? _g.Clear(x, y, z, x + ex, y + ey, _top) : _g.Clear(x, y, high, x + ex, y + ey, high);
                    if (clear) part += cos * ez / (d * d2);
                }
                sum += part / (n * n);
            }
            return sum * _top * _top;
        }

        /// <summary>Lumière d'un point de mur (0 à 1), tourné vers (nx, ny).</summary>
        public float OnWall(float x, float y, float z, float nx, float ny)
        {
            if (!Roof) return 0.84f + 0.16f * MathF.Abs(nx * -0.4472136f + ny * 0.8944272f); // plein jour, un peu du nord-ouest
            uint seed = (uint)(int)(x * 97f) * 73856093u ^ (uint)(int)(y * 89f) * 19349663u ^ (uint)(int)(z * 83f) * 83492791u;
            return Tone(0.42f + 1.15f * Direct(x + nx * 0.12f, y + ny * 0.12f, z, nx, ny, 0f, true, 2, seed));
        }

        /// <summary>Lumière d'ensemble (sans les ombres des meubles), pour les personnages, les meubles et le plafond.</summary>
        private void BakeRoom()
        {
            _rw = (int)(_g.W * _g.Cell / RoomStep) + 2;
            _rh = (int)(_g.H * _g.Cell / RoomStep) + 2;
            _room = new float[_rw * _rh];
            var known = new bool[_rw * _rh];
            for (int j = 0; j < _rh; j++)
            for (int i = 0; i < _rw; i++)
            {
                float x = _g.X0 + (i + 0.5f) * RoomStep, y = _g.Y0 + (j + 0.5f) * RoomStep;
                if (!_g.InRoom(x, y)) continue;
                int k = j * _rw + i;
                _room[k] = Tone(0.40f + 0.62f * Direct(x, y, 0.4f, 0f, 0f, 1f, false, 1, (uint)k));
                known[k] = true;
            }
            // prolongée un peu dans les murs : lue tout près d'eux, elle reste celle de la pièce
            for (int turn = 0; turn < 3; turn++)
            {
                var next = (bool[])known.Clone();
                for (int j = 1; j < _rh - 1; j++)
                for (int i = 1; i < _rw - 1; i++)
                {
                    int k = j * _rw + i;
                    if (known[k]) continue;
                    float s = 0f;
                    int n = 0;
                    for (int b = -1; b <= 1; b++)
                    for (int a = -1; a <= 1; a++)
                        if (known[k + b * _rw + a]) { s += _room[k + b * _rw + a]; n++; }
                    if (n == 0) continue;
                    _room[k] = s / n;
                    next[k] = true;
                }
                known = next;
            }
            for (int k = 0; k < _room.Length; k++) if (!known[k]) _room[k] = 0.45f;
        }

        /// <summary>Lumière de la pièce en (x, y), de 0,4 (recoin loin de toute lampe) à 1. Toujours 1 en plein air.</summary>
        public float InRoom(float x, float y)
        {
            if (_room == null) return 1f;
            float fx = M.Clamp((x - _g.X0) / RoomStep - 0.5f, 0f, _rw - 1.001f), fy = M.Clamp((y - _g.Y0) / RoomStep - 0.5f, 0f, _rh - 1.001f);
            int i = (int)fx, j = (int)fy, k = j * _rw + i;
            fx -= i; fy -= j;
            float a = _room[k] + (_room[k + 1] - _room[k]) * fx, b = _room[k + _rw] + (_room[k + _rw + 1] - _room[k + _rw]) * fx;
            return a + (b - a) * fy;
        }

        // ------------------------------------------------------------------ sol

        /// <summary>
        /// Ombres du sol de toute la carte. Le plus long des calculs (jusqu'à une seconde pour une grande carte) : il se fait à
        /// côté du jeu, le sol s'assombrit quand il est prêt.
        /// </summary>
        public void BakeFloor(float ppu, int maxPoints = 1500000)
        {
            float w = _g.W * _g.Cell, h = _g.H * _g.Cell;
            ppu = MathF.Min(ppu, MathF.Sqrt(maxPoints / (w * h)));
            int nx = Math.Max(2, (int)MathF.Ceiling(w * ppu)), ny = Math.Max(2, (int)MathF.Ceiling(h * ppu));
            var level = new float[nx * ny];
            var inside = new bool[nx * ny];
            float half = 0.5f * _g.Cell;
            Parallel.For(0, ny, j =>
            {
                float y = _g.Y0 + (j + 0.5f) / ppu;
                for (int i = 0; i < nx; i++)
                {
                    float x = _g.X0 + (i + 0.5f) / ppu;
                    int k = j * nx + i;
                    float up = _g.HeightAt(x, y);
                    if (up > 0f)
                    {
                        // dans un mur, ou sous un meuble (on voit parfois dessous)
                        inside[k] = up < _g.WallHeight - 1e-3f;
                        level[k] = Roof ? 0.26f : 0.42f;
                        continue;
                    }
                    inside[k] = true;
                    float near = MathF.Max(0f, _g.ToObstacle(x, y) - half), wall = MathF.Max(0f, _g.ToWall(x, y) - half);
                    float foot = 1f - 0.5f * MathF.Exp(-near / 0.15f); // ombre de contact
                    if (!Roof) { level[k] = foot; continue; }
                    float around = 0.36f * (1f - 0.35f * MathF.Exp(-wall / 0.7f));
                    level[k] = Tone((around + 0.72f * Direct(x, y, 0.01f, 0f, 0f, 1f, true, 2, (uint)k * 2654435761u)) * foot * 1.08f);
                }
            });
            // grain du calcul : moyenne avec les voisins du même côté des murs
            for (int turn = 0; turn < 2; turn++)
            {
                float[] from = level;
                var to = new float[nx * ny];
                Parallel.For(0, ny, j =>
                {
                    for (int i = 0; i < nx; i++)
                    {
                        int k = j * nx + i;
                        float s = from[k] * 4f, t = 4f;
                        for (int b = -1; b <= 1; b++)
                        for (int a = -1; a <= 1; a++)
                        {
                            int p = i + a, q = j + b, m = q * nx + p;
                            if (a == 0 && b == 0 || p < 0 || q < 0 || p >= nx || q >= ny || inside[m] != inside[k]) continue;
                            float c = a == 0 || b == 0 ? 2f : 1f;
                            s += from[m] * c; t += c;
                        }
                        to[k] = s / t;
                    }
                });
                level = to;
            }
            var bytes = new byte[nx * ny];
            for (int k = 0; k < bytes.Length; k++) bytes[k] = (byte)(255f * M.Clamp01(level[k]) + 0.5f);
            FloorW = nx; FloorH = ny; FloorPpu = ppu;
            Floor = bytes;
        }
    }
}
