using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace AmongUs3D
{
    /// <summary>
    /// Carte entièrement modélisée en 3D (fichier .au3c fabriqué par le dossier cartes3d, lumière précalculée) : salles,
    /// passages, lampes et morceaux à dessiner. Repère du jeu : x vers l'est, y vers le nord, z vers le haut.
    /// Aucune dépendance à Unity : cette partie est testée hors du jeu.
    /// </summary>
    internal sealed class ModelMap
    {
        /// <summary>Nature d'un morceau : surface ordinaire, vitre, lampe allumée, sol (carte d'ombres et reflets), contour noir.</summary>
        public const byte Solid = 0, Glass = 2, Lamp = 3, Floor = 4, Ink = 5;

        public sealed class Room
        {
            public string Name;
            public float Height, Shine;       // plafond ; part de reflet du sol
            public bool Pit;                  // le sol est une fosse sous une plateforme
            public float[] X, Y;              // contour, sens direct
            public bool[] Wall, North;        // bord qui part du coin : mur ou passage ; coin d'un mur du nord
            public float MinX, MinY, MaxX, MaxY;

            public void Bounds()
            {
                MinX = MinY = float.MaxValue; MaxX = MaxY = float.MinValue;
                for (int i = 0; i < X.Length; i++)
                {
                    MinX = MathF.Min(MinX, X[i]); MaxX = MathF.Max(MaxX, X[i]);
                    MinY = MathF.Min(MinY, Y[i]); MaxY = MathF.Max(MaxY, Y[i]);
                }
            }

            public bool Contains(float x, float y)
            {
                if (x < MinX || x > MaxX || y < MinY || y > MaxY) return false;
                bool inside = false;
                for (int i = 0, n = X.Length, j = n - 1; i < n; j = i++)
                    if (Y[i] > y != Y[j] > y && x < X[i] + (X[j] - X[i]) * (y - Y[i]) / (Y[j] - Y[i])) inside = !inside;
                return inside;
            }
        }

        public struct Passage { public int A, B; public float X0, Y0, X1, Y1; }
        public struct LampInfo { public int Room; public float X, Y, Z, W, D, R, G, B; }

        public sealed class Chunk
        {
            public int Room, Texture;         // texture : -1 = aucune
            public byte Kind;
            public bool Own;                  // lumière propre (écran, tube) : reste visible dans le noir
            public float[] X, Y, Z, U, V;
            public byte[] R, G, B;
            public float[] ShadowU, ShadowV;  // sols seulement : place de chaque sommet dans la carte d'ombres
            public ushort[] Group;            // meuble auquel appartient chaque sommet (0 : murs, sols, plafonds)
            public int[] Tris;
            public float MinX, MinY, MaxX, MaxY;

            public void Bounds()
            {
                MinX = MinY = float.MaxValue; MaxX = MaxY = float.MinValue;
                for (int i = 0; i < X.Length; i++)
                {
                    if (X[i] < MinX) MinX = X[i];
                    if (X[i] > MaxX) MaxX = X[i];
                    if (Y[i] < MinY) MinY = Y[i];
                    if (Y[i] > MaxY) MaxY = Y[i];
                }
            }
        }

        public string Credit;
        public Room[] Rooms;
        public Passage[] Passages;
        public LampInfo[] Lamps;
        public string[] Textures;
        public Chunk[] Chunks;
        /// <summary>Bouches d'aération connues de la carte : servent à reconnaître la carte du jeu (et son sens).</summary>
        public float[] VentX, VentY;
        /// <summary>Carte d'ombres des sols : coin bas gauche dans le monde, taille en points, points par unité.</summary>
        public float ShadowX, ShadowY, ShadowScale;
        public int ShadowW, ShadowH;
        /// <summary>Couleur de la lumière à hauteur des personnages, sur une grille large calée sur le même coin.</summary>
        public int LightW, LightH;
        public float LightStep;
        public byte[] Light;
        /// <summary>Vrai si la carte a été retournée (gauche et droite échangées, comme sur « dlekS ehT »).</summary>
        public bool Mirrored { get; private set; }

        /// <summary>Dessus des portes : hauteur et demi-épaisseur (voir passages() dans cartes3d/skeld/construire.py).</summary>
        public const float DoorHeight = 1.36f, DoorHalf = 0.15f;

        // ------------------------------------------------------------------ lecture

        public static ModelMap Read(Stream file)
        {
            using (var gz = new GZipStream(file, CompressionMode.Decompress))
            using (var all = new MemoryStream())
            {
                gz.CopyTo(all);
                return Read(all.ToArray());
            }
        }

        private static ModelMap Read(byte[] data)
        {
            var r = new Cursor(data);
            if (r.Byte() != 'A' || r.Byte() != 'U' || r.Byte() != '3' || r.Byte() != 'C') throw new InvalidDataException("pas un fichier AU3C");
            int version = r.Int();
            if (version != 1) throw new InvalidDataException("version " + version);
            var m = new ModelMap { Credit = r.Text() };
            m.Rooms = new Room[r.Count(1000)];
            for (int i = 0; i < m.Rooms.Length; i++)
            {
                var room = m.Rooms[i] = new Room { Name = r.Text(), Height = r.Float(), Shine = r.Float(), Pit = r.Byte() != 0 };
                int n = r.Count(1000);
                room.X = new float[n]; room.Y = new float[n]; room.Wall = new bool[n]; room.North = new bool[n];
                for (int k = 0; k < n; k++)
                {
                    room.X[k] = r.Float(); room.Y[k] = r.Float();
                    room.Wall[k] = r.Byte() != 0; room.North[k] = r.Byte() != 0;
                }
                room.Bounds();
            }
            m.Passages = new Passage[r.Count(1000)];
            for (int i = 0; i < m.Passages.Length; i++)
                m.Passages[i] = new Passage { A = r.Short(), B = r.Short(), X0 = r.Float(), Y0 = r.Float(), X1 = r.Float(), Y1 = r.Float() };
            m.Lamps = new LampInfo[r.Count(10000)];
            for (int i = 0; i < m.Lamps.Length; i++)
                m.Lamps[i] = new LampInfo
                {
                    Room = r.Short(), X = r.Float(), Y = r.Float(), Z = r.Float(), W = r.Float(), D = r.Float(), R = r.Float(), G = r.Float(), B = r.Float(),
                };
            int vents = r.Count(1000);
            m.VentX = new float[vents]; m.VentY = new float[vents];
            for (int i = 0; i < vents; i++) { m.VentX[i] = r.Float(); m.VentY[i] = r.Float(); }
            m.Textures = new string[r.Count(1000)];
            for (int i = 0; i < m.Textures.Length; i++) m.Textures[i] = r.Text();
            m.ShadowX = r.Float(); m.ShadowY = r.Float(); m.ShadowW = r.Int(); m.ShadowH = r.Int(); m.ShadowScale = r.Float();
            m.LightW = r.Int(); m.LightH = r.Int(); m.LightStep = r.Float();
            m.Light = r.Bytes(3 * m.LightW * m.LightH);
            m.Chunks = new Chunk[r.Count(100000)];
            for (int i = 0; i < m.Chunks.Length; i++)
            {
                var c = m.Chunks[i] = new Chunk { Room = r.Short(), Texture = r.Short(), Kind = r.Byte(), Own = r.Byte() != 0 };
                int n = r.Count(4_000_000), t = r.Count(8_000_000);
                if (c.Room < 0 || c.Room >= m.Rooms.Length || c.Texture >= m.Textures.Length) throw new InvalidDataException("morceau invalide");
                c.X = r.Signed(n, 0.001f); c.Y = r.Signed(n, 0.001f); c.Z = r.Signed(n, 0.001f);
                c.U = r.Unsigned(n, 1f / 4096f); c.V = r.Unsigned(n, 1f / 4096f);
                c.R = r.Deltas(n); c.G = r.Deltas(n); c.B = r.Deltas(n);
                c.Group = r.Shorts(n);
                c.Tris = r.Indices(3 * t, n);
                if (c.Kind == Floor)
                {
                    c.ShadowU = new float[n]; c.ShadowV = new float[n];
                    for (int k = 0; k < n; k++)
                    {
                        c.ShadowU[k] = (c.X[k] - m.ShadowX) * m.ShadowScale / m.ShadowW;
                        c.ShadowV[k] = (c.Y[k] - m.ShadowY) * m.ShadowScale / m.ShadowH;
                    }
                }
                // rien ne descend sous le sol : le reflet de ce qui est dessous ressortirait au-dessus
                if (!m.Rooms[c.Room].Pit)
                    for (int k = 0; k < n; k++)
                        if (c.Z[k] < 0f) c.Z[k] = 0f;
                c.Bounds();
            }
            return m;
        }

        /// <summary>Lecture d'un tableau d'octets ; les colonnes sont rangées en écarts successifs.</summary>
        private sealed class Cursor
        {
            private readonly byte[] _d;
            private int _p;

            public Cursor(byte[] d) { _d = d; }

            private int Take(int n)
            {
                if (n < 0 || _p + (long)n > _d.Length) throw new InvalidDataException("fichier tronqué");
                int at = _p;
                _p += n;
                return at;
            }

            public byte Byte() => _d[Take(1)];
            public short Short() => BitConverter.ToInt16(_d, Take(2));
            public int Int() => BitConverter.ToInt32(_d, Take(4));
            public float Float() => BitConverter.ToSingle(_d, Take(4));

            public int Count(int max)
            {
                int n = Int();
                if (n < 0 || n > max) throw new InvalidDataException("nombre hors limites : " + n);
                return n;
            }

            public string Text()
            {
                int n = Count(100000);
                return System.Text.Encoding.UTF8.GetString(_d, Take(n), n);
            }

            public byte[] Bytes(int n)
            {
                var a = new byte[n];
                Buffer.BlockCopy(_d, Take(n), a, 0, n);
                return a;
            }

            public float[] Signed(int n, float unit)
            {
                var a = new float[n];
                int p = Take(2 * n);
                ushort v = 0;
                for (int i = 0; i < n; i++, p += 2)
                {
                    v = (ushort)(v + (_d[p] | _d[p + 1] << 8));
                    a[i] = (short)v * unit;
                }
                return a;
            }

            public float[] Unsigned(int n, float unit)
            {
                ushort[] s = Shorts(n);
                var a = new float[n];
                for (int i = 0; i < n; i++) a[i] = s[i] * unit;
                return a;
            }

            public ushort[] Shorts(int n)
            {
                var a = new ushort[n];
                int p = Take(2 * n);
                ushort v = 0;
                for (int i = 0; i < n; i++, p += 2) a[i] = v = (ushort)(v + (_d[p] | _d[p + 1] << 8));
                return a;
            }

            public byte[] Deltas(int n)
            {
                byte[] a = Bytes(n);
                byte v = 0;
                for (int i = 0; i < n; i++) a[i] = v = (byte)(v + a[i]);
                return a;
            }

            public int[] Indices(int n, int vertices)
            {
                var a = new int[n];
                if (vertices < 65536)
                {
                    ushort[] s = Shorts(n);
                    for (int i = 0; i < n; i++) a[i] = s[i];
                }
                else
                {
                    int p = Take(4 * n);
                    uint v = 0;
                    for (int i = 0; i < n; i++, p += 4) a[i] = (int)(v = v + BitConverter.ToUInt32(_d, p));
                }
                foreach (int k in a)
                    if ((uint)k >= (uint)vertices) throw new InvalidDataException("indice hors du morceau");
                return a;
            }
        }

        // ------------------------------------------------------------------ questions sur la carte

        /// <summary>Salle où se trouve un point (à défaut, la plus proche à moins de « reach » ; sinon -1).</summary>
        public int RoomAt(float x, float y, float reach = 0.6f)
        {
            for (int i = 0; i < Rooms.Length; i++)
                if (Rooms[i].Contains(x, y)) return i;
            int best = -1;
            float bd = reach;
            for (int i = 0; i < Rooms.Length; i++)
            {
                Room r = Rooms[i];
                if (WallGeometry.DistanceToBox(x, y, r.MinX, r.MinY, r.MaxX, r.MaxY) > bd) continue;
                for (int k = 0, n = r.X.Length; k < n; k++)
                {
                    float d = Distance(x, y, r.X[k], r.Y[k], r.X[(k + 1) % n], r.Y[(k + 1) % n]);
                    if (d < bd) { bd = d; best = i; }
                }
            }
            return best;
        }

        /// <summary>Hauteur du plafond au-dessus d'un point.</summary>
        public float CeilingAt(float x, float y, float fallback)
        {
            int r = RoomAt(x, y);
            return r >= 0 ? Rooms[r].Height : fallback;
        }

        /// <summary>Plus grande part (0..1) du trajet (a → b), de la hauteur za à zb, qui reste sous les plafonds.</summary>
        public float UnderCeilings(float ax, float ay, float za, float bx, float by, float zb, float margin)
        {
            float best = 1f;
            const int steps = 12;
            for (int i = 1; i <= steps; i++)
            {
                float hi = (float)i / steps;
                if (Under(hi)) continue;
                float lo = (float)(i - 1) / steps;
                for (int k = 0; k < 7; k++) // point exact où le plafond est touché : la caméra ne saute pas
                {
                    float mid = (lo + hi) * 0.5f;
                    if (Under(mid)) lo = mid; else hi = mid;
                }
                best = lo;
                break;
            }
            return best;

            bool Under(float t) => za + (zb - za) * t <= CeilingAt(ax + (bx - ax) * t, ay + (by - ay) * t, float.MaxValue) - margin;
        }

        /// <summary>Plus grande part (0..1) du même trajet avant de heurter le dessus d'une porte.</summary>
        public float UnderDoors(float ax, float ay, float za, float bx, float by, float zb, float margin)
        {
            float best = 1f;
            foreach (Passage p in Passages)
                best = MathF.Min(best, M.EnterLintel(ax, ay, za, bx, by, zb, p.X0, p.Y0, p.X1, p.Y1, DoorHalf + 0.07f, DoorHeight - margin));
            return best;
        }

        /// <summary>Lumière reçue par un personnage (0..1 par couleur).</summary>
        public void LightAt(float x, float y, out float r, out float g, out float b)
        {
            r = g = b = 1f;
            if (Light == null || LightW < 2 || LightH < 2) return;
            if (Mirrored) x = -x;
            float u = M.Clamp((x - ShadowX) / LightStep - 0.5f, 0f, LightW - 1.001f), v = M.Clamp((y - ShadowY) / LightStep - 0.5f, 0f, LightH - 1.001f);
            int i = (int)u, j = (int)v;
            float fu = u - i, fv = v - j;
            r = At(0); g = At(1); b = At(2);

            float At(int c)
            {
                int k = 3 * (j * LightW + i) + c, up = 3 * LightW;
                float low = Light[k] + (Light[k + 3] - Light[k]) * fu, high = Light[k + up] + (Light[k + up + 3] - Light[k + up]) * fu;
                return (low + (high - low) * fv) / 255f;
            }
        }

        private static float Distance(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
            float t = l2 > 1e-9f ? M.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0f;
            float ex = ax + dx * t - px, ey = ay + dy * t - py;
            return MathF.Sqrt(ex * ex + ey * ey);
        }

        // hauteur des meubles, sur une grille large (pour poser un repère au-dessus d'eux)
        private const float TopCell = 0.2f;
        private float[] _tops;
        private float _topX, _topY;
        private int _topW, _topH;

        /// <summary>Relève la hauteur des meubles ; à appeler une fois la carte calée, avant d'en tirer les maillages.</summary>
        public void MeasureTops()
        {
            CollectHigh();
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (Room r in Rooms) { x0 = MathF.Min(x0, r.MinX); y0 = MathF.Min(y0, r.MinY); x1 = MathF.Max(x1, r.MaxX); y1 = MathF.Max(y1, r.MaxY); }
            _topX = x0; _topY = y0;
            _topW = (int)((x1 - x0) / TopCell) + 1; _topH = (int)((y1 - y0) / TopCell) + 1;
            _tops = new float[_topW * _topH];
            foreach (Chunk c in Chunks)
            {
                if (c.Kind != Solid) continue;
                for (int i = 0; i < c.X.Length; i++)
                {
                    if (c.Group[i] == 0 || c.Z[i] > 1.3f) continue;
                    int u = (int)((c.X[i] - x0) / TopCell), v = (int)((c.Y[i] - y0) / TopCell);
                    if (u < 0 || v < 0 || u >= _topW || v >= _topH) continue;
                    ref float t = ref _tops[v * _topW + u];
                    if (c.Z[i] > t) t = c.Z[i];
                }
            }
        }

        /// <summary>Hauteur du meuble qui se trouve à cet endroit (0 : aucun).</summary>
        public float TopAt(float x, float y)
        {
            if (_tops == null) return 0f;
            int u = (int)MathF.Floor((x - _topX) / TopCell), v = (int)MathF.Floor((y - _topY) / TopCell);
            float best = 0f;
            for (int j = Math.Max(0, v - 1); j <= Math.Min(_topH - 1, v + 1); j++)
                for (int i = Math.Max(0, u - 1); i <= Math.Min(_topW - 1, u + 1); i++) best = MathF.Max(best, _tops[j * _topW + i]);
            return best;
        }

        // triangles en hauteur (poutres, linteaux, grandes machines), salle par salle : ce qui peut cacher une lampe du plafond
        private float[][] _high;

        private void CollectHigh()
        {
            var by = new List<float>[Rooms.Length];
            for (int i = 0; i < by.Length; i++) by[i] = new List<float>();
            foreach (Chunk c in Chunks)
            {
                if (c.Kind != Solid || c.Tris == null) continue;
                float top = Rooms[c.Room].Height - 0.01f;
                for (int t = 0; t < c.Tris.Length; t += 3)
                {
                    int a = c.Tris[t], b = c.Tris[t + 1], d = c.Tris[t + 2];
                    if (MathF.Max(c.Z[a], MathF.Max(c.Z[b], c.Z[d])) < 1.15f || MathF.Min(c.Z[a], MathF.Min(c.Z[b], c.Z[d])) > top) continue;
                    float ux = c.X[b] - c.X[a], uy = c.Y[b] - c.Y[a], uz = c.Z[b] - c.Z[a], vx = c.X[d] - c.X[a], vy = c.Y[d] - c.Y[a], vz = c.Z[d] - c.Z[a];
                    float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                    if (nx * nx + ny * ny + nz * nz < 0.0004f) continue; // moins d'un centième d'unité carrée : ne cache rien
                    by[c.Room].AddRange(new[] { c.X[a], c.Y[a], c.Z[a], ux, uy, uz, vx, vy, vz });
                }
            }
            _high = new float[Rooms.Length][];
            for (int i = 0; i < by.Length; i++) _high[i] = by[i].ToArray();
        }

        /// <summary>
        /// Le trait (a → b) est-il coupé par quelque chose de haut (poutre, linteau, grande machine) dans l'une des salles données ?
        /// </summary>
        public bool HighBlocked(float ax, float ay, float az, float bx, float by, float bz, bool[] rooms)
        {
            if (_high == null) return false;
            float dx = bx - ax, dy = by - ay, dz = bz - az;
            for (int k = 0; k < _high.Length; k++)
            {
                if (!rooms[k]) continue;
                float[] h = _high[k];
                for (int i = 0; i < h.Length; i += 9)
                {
                    // Möller-Trumbore
                    float ux = h[i + 3], uy = h[i + 4], uz = h[i + 5], vx = h[i + 6], vy = h[i + 7], vz = h[i + 8];
                    float px = dy * vz - dz * vy, py = dz * vx - dx * vz, pz = dx * vy - dy * vx, det = ux * px + uy * py + uz * pz;
                    if (det > -1e-7f && det < 1e-7f) continue;
                    float inv = 1f / det, sx = ax - h[i], sy = ay - h[i + 1], sz = az - h[i + 2], u = (sx * px + sy * py + sz * pz) * inv;
                    if (u < 0f || u > 1f) continue;
                    float qx = sy * uz - sz * uy, qy = sz * ux - sx * uz, qz = sx * uy - sy * ux, v = (dx * qx + dy * qy + dz * qz) * inv;
                    if (v < 0f || u + v > 1f) continue;
                    float t = (vx * qx + vy * qy + vz * qz) * inv;
                    if (t > 0.02f && t < 0.97f) return true;
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ reconnaître la carte du jeu

        /// <summary>
        /// Compare les bouches d'aération du jeu à celles de la carte 3D : 1 = même carte, -1 = même carte retournée, 0 = autre carte.
        /// </summary>
        public int Match(IReadOnlyList<(float X, float Y)> vents)
        {
            if (vents == null || vents.Count < 6 || VentX.Length < 6) return 0;
            float straight = Score(1f), flipped = Score(-1f);
            const float limit = 0.6f; // les cartes officielles tombent à quelques centièmes ; une autre carte à plusieurs unités
            if (straight <= flipped) return straight < limit ? 1 : 0;
            return flipped < limit ? -1 : 0;

            float Score(float sx)
            {
                var d = new List<float>();
                for (int i = 0; i < VentX.Length; i++)
                {
                    float best = float.MaxValue;
                    foreach ((float x, float y) in vents)
                    {
                        float dx = sx * x - VentX[i], dy = y - VentY[i];
                        best = MathF.Min(best, dx * dx + dy * dy);
                    }
                    d.Add(MathF.Sqrt(best));
                }
                d.Sort();
                return d[d.Count * 3 / 4]; // quelques bouches déplacées ne changent rien
            }
        }

        /// <summary>Échange la gauche et la droite de toute la carte.</summary>
        public void Mirror()
        {
            Mirrored = !Mirrored;
            foreach (Room r in Rooms)
            {
                int n = r.X.Length;
                var x = new float[n]; var y = new float[n]; var w = new bool[n]; var no = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    int k = n - 1 - i;            // sens direct gardé
                    x[i] = -r.X[k]; y[i] = r.Y[k]; no[i] = r.North[k];
                    w[i] = r.Wall[(k + n - 1) % n]; // le bord qui part du nouveau coin est celui qui arrivait à l'ancien
                }
                r.X = x; r.Y = y; r.Wall = w; r.North = no;
                r.Bounds();
            }
            for (int i = 0; i < Passages.Length; i++) { Passages[i].X0 = -Passages[i].X0; Passages[i].X1 = -Passages[i].X1; }
            for (int i = 0; i < Lamps.Length; i++) Lamps[i].X = -Lamps[i].X;
            for (int i = 0; i < VentX.Length; i++) VentX[i] = -VentX[i];
            foreach (Chunk c in Chunks)
            {
                for (int i = 0; i < c.X.Length; i++) c.X[i] = -c.X[i];
                for (int t = 0; t < c.Tris.Length; t += 3) (c.Tris[t + 1], c.Tris[t + 2]) = (c.Tris[t + 2], c.Tris[t + 1]);
                c.Bounds();
            }
        }

        // ------------------------------------------------------------------ calage sur les vraies collisions

        /// <summary>Résultat du calage : murs retrouvés sur murs cherchés, écart moyen et écart le plus grand (en unités).</summary>
        public struct FitReport
        {
            public int Found, Walls;
            public float Mean, Max;
            public float Share => Walls > 0 ? (float)Found / Walls : 0f;
        }

        private const float FitReach = 0.5f;

        /// <summary>
        /// Cherche, pour chaque mur de la carte 3D, la ligne où le joueur bute vraiment (même direction, à moins de FitReach),
        /// puis déplace les coins des salles pour que chaque mur tombe dessus. « walls » : bords des collisions du jeu, sans les
        /// portes. Les morceaux ne bougent qu'à l'appel de <see cref="Warp"/>.
        /// </summary>
        public FitReport Fit(IReadOnlyList<WallSeg> walls, out float[][] newX, out float[][] newY)
        {
            var report = new FitReport();
            var corners = new Dictionary<(int, int), CornerFit>();
            float sum = 0f;
            foreach (Room r in Rooms)
                for (int i = 0, n = r.X.Length; i < n; i++)
                {
                    int j = (i + 1) % n;
                    CornerFit a = At(r, i), b = At(r, j);
                    if (!r.Wall[i]) continue;
                    float dx = r.X[j] - r.X[i], dy = r.Y[j] - r.Y[i], len = MathF.Sqrt(dx * dx + dy * dy);
                    if (len < 0.12f) continue;
                    report.Walls++;
                    dx /= len; dy /= len;
                    float nx = -dy, ny = dx; // vers l'intérieur de la salle
                    if (!Offset(walls, r.X[i], r.Y[i], dx, dy, len, out float o)) continue;
                    report.Found++;
                    sum += MathF.Abs(o);
                    report.Max = MathF.Max(report.Max, MathF.Abs(o));
                    float w = MathF.Min(1.5f, len);
                    a.Add(nx, ny, o, w);
                    b.Add(nx, ny, o, w);
                }
            report.Mean = report.Found > 0 ? sum / report.Found : 0f;
            newX = new float[Rooms.Length][];
            newY = new float[Rooms.Length][];
            for (int k = 0; k < Rooms.Length; k++)
            {
                Room r = Rooms[k];
                newX[k] = new float[r.X.Length]; newY[k] = new float[r.X.Length];
                for (int i = 0; i < r.X.Length; i++)
                {
                    At(r, i).Solve(out float mx, out float my);
                    newX[k][i] = r.X[i] + mx;
                    newY[k][i] = r.Y[i] + my;
                }
            }
            return report;

            CornerFit At(Room r, int i)
            {
                var key = ((int)MathF.Round(r.X[i] * 500f), (int)MathF.Round(r.Y[i] * 500f));
                if (!corners.TryGetValue(key, out CornerFit c)) corners[key] = c = new CornerFit();
                return c;
            }
        }

        /// <summary>Déplacement d'un coin : moindres carrés sur les murs qui s'y rejoignent, toutes salles confondues.</summary>
        private sealed class CornerFit
        {
            private float _xx = 0.004f, _xy, _yy = 0.004f, _x, _y; // légère préférence pour « ne pas bouger »

            public void Add(float nx, float ny, float offset, float weight)
            {
                _xx += weight * nx * nx; _xy += weight * nx * ny; _yy += weight * ny * ny;
                _x += weight * nx * offset; _y += weight * ny * offset;
            }

            public void Solve(out float dx, out float dy)
            {
                float det = _xx * _yy - _xy * _xy;
                dx = (_x * _yy - _y * _xy) / det;
                dy = (_y * _xx - _x * _xy) / det;
                float l = MathF.Sqrt(dx * dx + dy * dy), max = FitReach * 1.45f;
                if (l > max) { dx *= max / l; dy *= max / l; }
            }
        }

        /// <summary>Décalage (vers l'intérieur) entre un mur de la carte 3D et la collision la plus plausible à cet endroit.</summary>
        private static bool Offset(IReadOnlyList<WallSeg> walls, float ax, float ay, float dx, float dy, float len, out float offset)
        {
            offset = 0f;
            float nx = -dy, ny = dx;
            // chaque collision à peu près parallèle vote pour son décalage, avec la longueur de mur qu'elle couvre
            var votes = new List<(float O, float W)>();
            foreach (WallSeg s in walls)
            {
                float ux = s.bx - s.ax, uy = s.by - s.ay, l = MathF.Sqrt(ux * ux + uy * uy);
                if (l < 0.03f) continue;
                if (MathF.Abs(ux * nx + uy * ny) > 0.26f * l) continue; // plus de 15 degrés d'écart
                float t0 = (s.ax - ax) * dx + (s.ay - ay) * dy, t1 = (s.bx - ax) * dx + (s.by - ay) * dy;
                float lo = MathF.Max(MathF.Min(t0, t1), 0f), hi = MathF.Min(MathF.Max(t0, t1), len);
                if (hi - lo < 0.02f) continue;
                float o0 = (s.ax - ax) * nx + (s.ay - ay) * ny, o1 = (s.bx - ax) * nx + (s.by - ay) * ny;
                float mid = MathF.Abs(t1 - t0) > 1e-5f ? o0 + (o1 - o0) * (((lo + hi) * 0.5f - t0) / (t1 - t0)) : (o0 + o1) * 0.5f;
                if (MathF.Abs(mid) > FitReach) continue;
                votes.Add((mid, hi - lo));
            }
            if (votes.Count == 0) return false;
            float best = 0f, bestScore = 0f;
            foreach ((float o, float _) in votes)
            {
                float cover = 0f;
                foreach ((float p, float w) in votes)
                    if (MathF.Abs(p - o) < 0.06f) cover += w;
                cover = MathF.Min(cover, len) / len;
                // un meuble posé contre le mur est devant lui (décalage positif) : à couverture proche, la ligne du fond l'emporte
                float score = cover * (1f - 0.55f * MathF.Abs(o) / FitReach) - (o > 0.12f ? 0.12f : 0f);
                if (score > bestScore) { bestScore = score; best = o; }
            }
            if (bestScore < 0.18f) return false;
            float sum = 0f, weight = 0f;
            foreach ((float p, float w) in votes)
                if (MathF.Abs(p - best) < 0.06f) { sum += p * w; weight += w; }
            offset = sum / weight;
            return true;
        }

        /// <summary>
        /// Déforme chaque salle pour que son contour prenne la nouvelle place : coordonnées de la valeur moyenne, exactes sur les
        /// murs et lisses entre eux. Tout suit : meubles, lampes, passages.
        /// </summary>
        public void Warp(float[][] newX, float[][] newY)
        {
            float worst = 0f;
            for (int k = 0; k < Rooms.Length; k++)
                for (int i = 0; i < Rooms[k].X.Length; i++)
                    worst = MathF.Max(worst, MathF.Max(MathF.Abs(newX[k][i] - Rooms[k].X[i]), MathF.Abs(newY[k][i] - Rooms[k].Y[i])));
            if (worst < 0.002f) return;

            var w = new float[64];
            foreach (Chunk c in Chunks)
            {
                Room r = Rooms[c.Room];
                float px = float.NaN, py = float.NaN, qx = 0f, qy = 0f;
                for (int i = 0; i < c.X.Length; i++)
                {
                    if (c.X[i] != px || c.Y[i] != py) // beaucoup de sommets sont l'un au-dessus de l'autre
                    {
                        px = c.X[i]; py = c.Y[i];
                        Move(r, newX[c.Room], newY[c.Room], px, py, ref w, out qx, out qy);
                    }
                    c.X[i] = qx; c.Y[i] = qy;
                }
                c.Bounds();
            }
            for (int i = 0; i < Lamps.Length; i++)
            {
                int k = Lamps[i].Room;
                Move(Rooms[k], newX[k], newY[k], Lamps[i].X, Lamps[i].Y, ref w, out Lamps[i].X, out Lamps[i].Y);
            }
            for (int i = 0; i < Passages.Length; i++)
            {
                int k = Passages[i].A;
                Move(Rooms[k], newX[k], newY[k], Passages[i].X0, Passages[i].Y0, ref w, out Passages[i].X0, out Passages[i].Y0);
                Move(Rooms[k], newX[k], newY[k], Passages[i].X1, Passages[i].Y1, ref w, out Passages[i].X1, out Passages[i].Y1);
            }
            for (int k = 0; k < Rooms.Length; k++)
            {
                Rooms[k].X = newX[k];
                Rooms[k].Y = newY[k];
                Rooms[k].Bounds();
            }
        }

        private static void Move(Room r, float[] nx, float[] ny, float x, float y, ref float[] w, out float ox, out float oy)
        {
            int n = r.X.Length;
            if (w.Length < n) w = new float[n];
            if (r.Contains(x, y)) Weights(r.X, r.Y, x, y, w);
            else
            {
                // dehors (épaisseur d'un mur, objet encastré) : on suit simplement le point du contour le plus proche
                float best = float.MaxValue;
                int at = 0;
                float along = 0f;
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    float ex = r.X[j] - r.X[i], ey = r.Y[j] - r.Y[i], l2 = ex * ex + ey * ey;
                    float t = l2 > 1e-9f ? M.Clamp01(((x - r.X[i]) * ex + (y - r.Y[i]) * ey) / l2) : 0f;
                    float qx = r.X[i] + ex * t - x, qy = r.Y[i] + ey * t - y, d = qx * qx + qy * qy;
                    if (d < best) { best = d; at = i; along = t; }
                }
                Array.Clear(w, 0, n);
                w[at] = 1f - along;
                w[(at + 1) % n] += along;
            }
            // on ne transporte que le déplacement : un point garde sa place exacte si les coins ne bougent pas
            float dx = 0f, dy = 0f;
            for (int i = 0; i < n; i++)
            {
                dx += w[i] * (nx[i] - r.X[i]);
                dy += w[i] * (ny[i] - r.Y[i]);
            }
            ox = x + dx;
            oy = y + dy;
        }

        /// <summary>Poids de chaque coin du contour pour le point (x, y) ; leur somme vaut 1.</summary>
        internal static void Weights(float[] px, float[] py, float x, float y, float[] w)
        {
            int n = px.Length;
            for (int i = 0; i < n; i++) w[i] = 0f;
            float sum = 0f;
            float ax = px[n - 1] - x, ay = py[n - 1] - y, ra = MathF.Sqrt(ax * ax + ay * ay);
            for (int i = 0, prev = n - 1; i < n; prev = i++)
            {
                float bx = px[i] - x, by = py[i] - y, rb = MathF.Sqrt(bx * bx + by * by);
                float cross = ax * by - ay * bx, dot = ax * bx + ay * by;
                float ex = px[i] - px[prev], ey = py[i] - py[prev], len2 = ex * ex + ey * ey;
                if (MathF.Abs(cross) <= 1e-3f * MathF.Sqrt(len2) && dot <= 1e-6f && len2 > 1e-9f)
                {
                    // sur le bord : simple proportion entre ses deux bouts
                    for (int k = 0; k < n; k++) w[k] = 0f;
                    float t = M.Clamp01(-(ax * ex + ay * ey) / len2);
                    w[prev] = 1f - t;
                    w[i] = t;
                    return;
                }
                // tangente du demi-angle ; deux écritures égales, chacune précise dans son domaine (un point dans le
                // prolongement d'un mur donne sinon 0 / 0 en nombres flottants)
                float tan = dot > 0f ? cross / (ra * rb + dot) : MathF.Abs(cross) > 1e-9f ? (ra * rb - dot) / cross : 0f;
                float wa = tan / MathF.Max(ra, 1e-6f), wb = tan / MathF.Max(rb, 1e-6f);
                w[prev] += wa;
                w[i] += wb;
                sum += wa + wb;
                ax = bx; ay = by; ra = rb;
            }
            if (MathF.Abs(sum) < 1e-9f) { w[0] = 1f; sum = 1f; }
            for (int i = 0; i < n; i++) w[i] /= sum;
        }

        // ------------------------------------------------------------------ meubles posés sur leur vraie collision

        /// <summary>Boîte d'un obstacle du jeu (table, lit, machine), au sol.</summary>
        public struct Box { public float X0, Y0, X1, Y1; }

        /// <summary>
        /// Rapproche chaque meuble de l'obstacle du jeu qui lui correspond (même endroit, même taille) : le joueur bute là où il
        /// voit le meuble. Renvoie le nombre de meubles déplacés.
        /// </summary>
        public int SnapFurniture(IReadOnlyList<Box> obstacles)
        {
            var boxes = new Dictionary<(int Room, int Group), Box>();
            foreach (Chunk c in Chunks)
                for (int i = 0; i < c.X.Length; i++)
                {
                    if (c.Group[i] == 0 || c.Kind == Ink) continue;
                    var key = (c.Room, (int)c.Group[i]);
                    if (!boxes.TryGetValue(key, out Box b)) b = new Box { X0 = float.MaxValue, Y0 = float.MaxValue, X1 = float.MinValue, Y1 = float.MinValue };
                    if (c.X[i] < b.X0) b.X0 = c.X[i];
                    if (c.X[i] > b.X1) b.X1 = c.X[i];
                    if (c.Y[i] < b.Y0) b.Y0 = c.Y[i];
                    if (c.Y[i] > b.Y1) b.Y1 = c.Y[i];
                    boxes[key] = b;
                }
            var moves = new Dictionary<(int, int), (float X, float Y)>();
            foreach (var kv in boxes)
            {
                Box b = kv.Value;
                float w = b.X1 - b.X0, h = b.Y1 - b.Y0, cx = (b.X0 + b.X1) * 0.5f, cy = (b.Y0 + b.Y1) * 0.5f;
                if (MathF.Max(w, h) < 0.45f || MathF.Max(w, h) > 5f) continue; // détails, ensembles qui font toute la salle
                float best = 0.5f, bx = 0f, by = 0f;
                foreach (Box o in obstacles)
                {
                    float ow = o.X1 - o.X0, oh = o.Y1 - o.Y0;
                    if (!Alike(w, ow) || !Alike(h, oh)) continue;
                    float dx = (o.X0 + o.X1) * 0.5f - cx, dy = (o.Y0 + o.Y1) * 0.5f - cy, d = MathF.Sqrt(dx * dx + dy * dy);
                    if (d < best) { best = d; bx = dx; by = dy; }
                }
                if (best < 0.5f && best > 0.03f) moves[kv.Key] = (bx, by);
            }
            if (moves.Count == 0) return 0;
            foreach (Chunk c in Chunks)
            {
                bool any = false;
                for (int i = 0; i < c.X.Length; i++)
                {
                    if (c.Group[i] == 0 || !moves.TryGetValue((c.Room, c.Group[i]), out (float X, float Y) m)) continue;
                    c.X[i] += m.X;
                    c.Y[i] += m.Y;
                    any = true;
                }
                if (any) c.Bounds();
            }
            return moves.Count;
        }

        private static bool Alike(float a, float b) => a < b * 1.5f + 0.15f && b < a * 1.5f + 0.15f;
    }
}
