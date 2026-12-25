using System;
using System.Collections.Generic;

namespace AmongUs3D
{
    /// <summary>Habillage des côtés que le jeu ne dessine jamais (il ne montre que les faces tournées vers le sud).</summary>
    internal enum SideStyle : byte
    {
        Bands,   // bandes de couleur relevées sur la face avant : le côté continue ses lignes sans étirer de dessin
        Wrap,    // la face avant répétée en miroir : une caisse se ressemble de tous les côtés
        Project, // la face avant à la même abscisse : l'arrière d'un objet rond en est le miroir, sans raccord visible
    }

    /// <summary>Volume droit à peindre avec le dessin du jeu : son contour au sol, ses hauteurs et le point du dessin de chaque coin.</summary>
    internal sealed class PaintSpec
    {
        public readonly List<float> X = new List<float>(), Y = new List<float>();         // contour au sol, sens direct
        public readonly List<float> BotX = new List<float>(), BotY = new List<float>();   // point du dessin au bas de chaque coin
        public readonly List<float> TopX = new List<float>(), TopY = new List<float>();   // ... et en haut
        public readonly List<float> Z1 = new List<float>();                               // hauteur du dessus à chaque coin
        public float Z0;                                                                  // hauteur du bas
        public SideStyle Sides;
        public uint Body = 0x4C4F58, Lid = 0x4C4F58;    // couleurs de secours des côtés et du dessus
        public List<ColorBand> Left, Right;             // bandes de couleur des côtés ouest et est
        public float Inset = 0.05f;                     // le dessin est pris un peu à l'intérieur de ses traits noirs
        public float Ink = InkPen.Width;
        public ArtMask Shown;                           // ce que le dessin montre vraiment (null : inconnu)

        public void Add(float x, float y, float z1, float botX, float botY, float topX, float topY)
        {
            X.Add(x); Y.Add(y); Z1.Add(z1); BotX.Add(botX); BotY.Add(botY); TopX.Add(topX); TopY.Add(topY);
        }

        public void Reverse()
        {
            X.Reverse(); Y.Reverse(); Z1.Reverse(); BotX.Reverse(); BotY.Reverse(); TopX.Reverse(); TopY.Reverse();
        }

        /// <summary>
        /// Volume posé sur un contour, d'après la mesure de son dessin : le contour couvre la largeur du dessin, ses faces avant
        /// montrent les hauteurs B à B + H et son dessus ce qui reste jusqu'en haut du dessin.
        /// </summary>
        /// <param name="rise">pente du dessus vers le nord (pupitre) : hauteur gagnée du bord avant au bord arrière</param>
        public static PaintSpec FromFit(IList<float> xs, IList<float> ys, in ArtFit fit, float z0, float height, float rise)
        {
            ArtReader.Bounds(xs, ys, out float minX, out float minY, out float maxX, out float maxY);
            float w = MathF.Max(1e-3f, maxX - minX), d = MathF.Max(1e-3f, maxY - minY);
            float sx = (fit.R - fit.L) / w, ky = MathF.Max(0f, fit.T - fit.B - fit.H) / d;
            var s = new PaintSpec { Z0 = z0 };
            for (int i = 0; i < xs.Count; i++)
            {
                float ax = fit.L + (xs[i] - minX) * sx, ay = fit.B + (ys[i] - minY) * ky;
                s.Add(xs[i], ys[i], z0 + height + rise * (ys[i] - minY) / d, ax, ay, ax, ay + fit.H);
            }
            return s;
        }
    }

    /// <summary>
    /// Volume droit dont chaque face est peinte sans déformation : les faces que le jeu dessine montrent leur dessin,
    /// bord à bord ; les autres prennent les couleurs ou le miroir de la face avant ; le dessus montre le dessus dessiné.
    /// Calculs purs (aucun type Unity), testables hors du jeu.
    /// </summary>
    internal static class PaintedPrism
    {
        public const float Skin = 0.006f;             // écart entre la peau peinte et le corps opaque
        private const float DrawnLimit = -0.17f;      // face tournée d'au moins 10° vers le sud : le jeu la dessine
        private const float SharpLimit = 0.82f;       // angle de plus de 35° entre deux faces : une vraie arête
        private const float Cell = 0.6f;              // pas des sommets (l'éclairage est calculé par sommet)

        /// <summary>
        /// Construit le volume : <paramref name="solid"/> = corps opaque (couleur par sommet), <paramref name="skin"/> = peau
        /// peinte avec le dessin du jeu, <paramref name="ink"/> = traits noirs des arêtes (null : aucun).
        /// </summary>
        public static bool Build(PaintSpec s, ShapeMesh solid, ShapeMesh skin, ShapeMesh ink)
        {
            int n = s.X.Count;
            if (n < 3) return false;
            if (Geo.SignedArea(s.X, s.Y) < 0f) s.Reverse();
            var tris = new List<int>();
            if (!Geo.Triangulate(s.X, s.Y, tris)) return false;

            var nx = new float[n];
            var ny = new float[n];
            var len = new float[n];
            var drawn = new bool[n];
            bool any = false;
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float dx = s.X[j] - s.X[i], dy = s.Y[j] - s.Y[i];
                len[i] = MathF.Sqrt(dx * dx + dy * dy);
                if (len[i] < 1e-5f) continue;
                nx[i] = dy / len[i]; ny[i] = -dx / len[i];
                drawn[i] = ny[i] < DrawnLimit && Seen(s, s.BotX[i], s.BotY[i], s.BotX[j], s.BotY[j], s.TopX[i], s.TopY[i], s.TopX[j], s.TopY[j]);
                any |= drawn[i];
            }
            var sharp = new bool[n];
            var vx = new float[n];
            var vy = new float[n];
            int smooth = 0;
            for (int i = 0; i < n; i++)
            {
                int p = (i + n - 1) % n;
                sharp[i] = nx[p] * nx[i] + ny[p] * ny[i] < SharpLimit;
                if (!sharp[i]) smooth++;
                float sx = nx[p] + nx[i], sy = ny[p] + ny[i], sl = MathF.Sqrt(sx * sx + sy * sy);
                if (sl < 1e-4f) { sx = nx[i]; sy = ny[i]; sl = 1f; }
                vx[i] = sx / sl; vy[i] = sy / sl;
            }

            float artL = float.MaxValue, artR = float.MinValue;
            for (int i = 0; i < n; i++) { artL = MathF.Min(artL, s.BotX[i]); artR = MathF.Max(artR, s.BotX[i]); }
            // objet rond : le dessin est resserré vers son milieu, pour ne jamais étirer sur les côtés le trait noir de sa silhouette
            float artMid = 0.5f * (artL + artR), artHalf = MathF.Max(1e-3f, 0.5f * (artR - artL));
            float squeeze = 1f - MathF.Min(1.8f * s.Inset, 0.26f * artHalf) / artHalf;

            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                if (len[i] < 1e-5f) continue;
                var f = new Face(s, i, j, sharp[i] ? nx[i] : vx[i], sharp[i] ? ny[i] : vy[i], sharp[j] ? nx[i] : vx[j], sharp[j] ? ny[i] : vy[j], len[i]);
                if (any && s.Sides == SideStyle.Project)
                {
                    f.Plain(solid, s.Body);
                    int a = i, b = j;
                    f.Painted(skin, (u, t) =>
                    {
                        float x = artMid + (s.BotX[a] + (s.BotX[b] - s.BotX[a]) * u - artMid) * squeeze;
                        FrontAt(s, drawn, x, out float y0, out float y1);
                        float m = MathF.Min(s.Inset, 0.2f * (y1 - y0));
                        return (x, y0 + m + (y1 - y0 - 2f * m) * t);
                    });
                }
                else if (drawn[i] && any)
                {
                    int p = (i + n - 1) % n;
                    var art = new Art(s, i, j, s.Inset, sharp[i] || !drawn[p], sharp[j] || !drawn[j]);
                    f.Plain(solid, s.Body);
                    f.Painted(skin, art.At);
                }
                else if (any && s.Sides == SideStyle.Wrap && Mirror(s, drawn, i, n, out Art mirror))
                {
                    f.Plain(solid, s.Body);
                    f.Painted(skin, mirror.At);
                }
                else f.Banded(solid, nx[i] < -0.3f ? s.Left ?? s.Right : s.Right ?? s.Left, s.Body);
            }

            Lid(s, tris, solid, skin);
            if (ink != null)
            {
                InkPen.Loop(ink, s.X, s.Y, s.Z1, 0f, s.Ink);
                InkPen.Loop(ink, s.X, s.Y, null, s.Z0 + 0.6f * s.Ink, s.Ink);
                for (int i = 0; i < n; i++)
                    if (sharp[i]) InkPen.Post(ink, s.X, s.Y, i, s.Z0, s.Z1[i], s.Ink);
                if (smooth > 0) InkPen.Shell(ink, s.X, s.Y, s.Z0, s.Z1, tris, s.Ink);
            }
            return true;
        }

        /// <summary>Vrai si le dessin montre bien cette face : sinon on y recopierait le sol.</summary>
        private static bool Seen(PaintSpec s, float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy) =>
            s.Shown == null || s.Shown.Share(ax, ay, bx, by, cx, cy, dx, dy) > 0.5f;

        /// <summary>Dessus : le dessus dessiné, pris un peu à l'intérieur de son contour ; uni s'il est à peine visible dans le dessin.</summary>
        private static void Lid(PaintSpec s, List<int> tris, ShapeMesh solid, ShapeMesh skin)
        {
            int n = s.X.Count;
            // normale du dessus (incliné pour un pupitre)
            float ux = 0f, uy = 0f, uz = 1f;
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                float ax = s.X[b] - s.X[a], ay = s.Y[b] - s.Y[a], az = s.Z1[b] - s.Z1[a], bx = s.X[c] - s.X[a], by = s.Y[c] - s.Y[a], bz = s.Z1[c] - s.Z1[a];
                float cx = ay * bz - az * by, cy = az * bx - ax * bz, cz = ax * by - ay * bx;
                if (MathF.Abs(cz) < 1e-5f) continue;
                if (cz < 0f) { cx = -cx; cy = -cy; cz = -cz; }
                ux = cx; uy = cy; uz = cz;
                break;
            }
            int first = solid.VertexCount;
            for (int i = 0; i < n; i++) solid.AddColored(s.X[i], s.Y[i], s.Z1[i], ux, uy, uz, (byte)(s.Lid >> 16), (byte)(s.Lid >> 8), (byte)s.Lid);
            for (int t = 0; t + 2 < tris.Count; t += 3) CrewShape.AddTriangle(solid, first + tris[t], first + tris[t + 1], first + tris[t + 2]);

            ArtReader.Bounds(s.TopX, s.TopY, out float x0, out float y0, out float x1, out float y1);
            if (y1 - y0 < 0.1f || x1 - x0 < 0.06f) return; // à peine dessiné : la couleur unie est plus propre qu'un trait étiré
            if (s.Shown != null)
            {
                int on = 0;
                for (int t = 0; t + 2 < tris.Count; t += 3)
                    if (s.Shown.At((s.TopX[tris[t]] + s.TopX[tris[t + 1]] + s.TopX[tris[t + 2]]) / 3f, (s.TopY[tris[t]] + s.TopY[tris[t + 1]] + s.TopY[tris[t + 2]]) / 3f)) on++;
                if (2 * on < tris.Count / 3) return;
            }
            float inset = MathF.Min(s.Inset, 0.22f * MathF.Min(x1 - x0, y1 - y0));
            var tx = new List<float>(n);
            var ty = new List<float>(n);
            PropKit.Inset(s.TopX, s.TopY, inset, tx, ty);
            first = skin.VertexCount;
            for (int i = 0; i < n; i++)
                skin.AddArt(s.X[i], s.Y[i], s.Z1[i] + Skin, ux, uy, uz, M.Clamp(tx[i], x0 + 0.5f * inset, x1 - 0.5f * inset), M.Clamp(ty[i], y0 + 0.5f * inset, y1 - 0.5f * inset));
            for (int t = 0; t + 2 < tris.Count; t += 3) CrewShape.AddTriangle(skin, first + tris[t], first + tris[t + 1], first + tris[t + 2]);
        }

        /// <summary>Face avant voisine à répéter en miroir sur le côté i (caisse à quatre côtés).</summary>
        private static bool Mirror(PaintSpec s, bool[] drawn, int i, int n, out Art art)
        {
            art = default;
            // on remonte jusqu'à la dernière face dessinée avant ce côté, et on descend jusqu'à la première après
            int back = 0, ahead = 0;
            while (back < n && !drawn[(i + n - back) % n]) back++;
            while (ahead < n && !drawn[(i + ahead) % n]) ahead++;
            if (back >= n || ahead >= n) return false;
            int src;
            bool flip;
            if (back <= ahead) { src = (i + n - back) % n; flip = (back & 1) == 1; }
            else { src = (i + ahead) % n; flip = (ahead & 1) == 1; }
            art = new Art(s, src, (src + 1) % n, s.Inset, true, true) { Flip = flip };
            return true;
        }

        /// <summary>Bas et haut de la face avant dessinée à l'abscisse x du dessin.</summary>
        private static void FrontAt(PaintSpec s, bool[] drawn, float x, out float y0, out float y1)
        {
            y0 = y1 = 0f;
            float best = float.MaxValue;
            int n = s.X.Count;
            for (int i = 0; i < n; i++)
            {
                if (!drawn[i]) continue;
                int j = (i + 1) % n;
                float a = s.BotX[i], b = s.BotX[j], t = MathF.Abs(b - a) < 1e-6f ? 0f : M.Clamp01((x - a) / (b - a));
                float d = MathF.Abs(a + (b - a) * t - x), y = s.BotY[i] + (s.BotY[j] - s.BotY[i]) * t;
                if (d > best + 1e-5f || (d > best - 1e-5f && y >= y0)) continue;
                best = MathF.Min(best, d);
                y0 = y; y1 = s.TopY[i] + (s.TopY[j] - s.TopY[i]) * t;
            }
        }

        /// <summary>Dessin d'une face : ses quatre coins dans la carte, ramenés un peu à l'intérieur de ses traits noirs.</summary>
        private struct Art
        {
            private readonly float _ax, _ay, _bx, _by, _cx, _cy, _dx, _dy; // bas gauche, bas droit, haut gauche, haut droit
            public bool Flip;

            public Art(PaintSpec s, int i, int j, float inset, bool insetLeft, bool insetRight)
            {
                float ex = s.BotX[j] - s.BotX[i], ey = s.BotY[j] - s.BotY[i], el = MathF.Sqrt(ex * ex + ey * ey);
                float side = el < 1e-5f ? 0f : MathF.Min(inset, 0.2f * el) / el;
                float t0 = insetLeft ? side : 0f, t1 = insetRight ? 1f - side : 1f;
                float hi = s.TopY[i] - s.BotY[i], hj = s.TopY[j] - s.BotY[j];
                float vi = MathF.Abs(hi) < 1e-5f ? 0f : MathF.Min(inset / MathF.Abs(hi), 0.2f), vj = MathF.Abs(hj) < 1e-5f ? 0f : MathF.Min(inset / MathF.Abs(hj), 0.2f);
                float bix = s.BotX[i] + (s.TopX[i] - s.BotX[i]) * vi, biy = s.BotY[i] + hi * vi, tix = s.BotX[i] + (s.TopX[i] - s.BotX[i]) * (1f - vi), tiy = s.BotY[i] + hi * (1f - vi);
                float bjx = s.BotX[j] + (s.TopX[j] - s.BotX[j]) * vj, bjy = s.BotY[j] + hj * vj, tjx = s.BotX[j] + (s.TopX[j] - s.BotX[j]) * (1f - vj), tjy = s.BotY[j] + hj * (1f - vj);
                _ax = bix + (bjx - bix) * t0; _ay = biy + (bjy - biy) * t0;
                _bx = bix + (bjx - bix) * t1; _by = biy + (bjy - biy) * t1;
                _cx = tix + (tjx - tix) * t0; _cy = tiy + (tjy - tiy) * t0;
                _dx = tix + (tjx - tix) * t1; _dy = tiy + (tjy - tiy) * t1;
                Flip = false;
            }

            public (float X, float Y) At(float u, float t)
            {
                if (Flip) u = 1f - u;
                float lx = _ax + (_cx - _ax) * t, ly = _ay + (_cy - _ay) * t, rx = _bx + (_dx - _bx) * t, ry = _by + (_dy - _by) * t;
                return (lx + (rx - lx) * u, ly + (ry - ly) * u);
            }
        }

        /// <summary>Face verticale du volume, découpée assez fin pour l'éclairage par sommet.</summary>
        private readonly struct Face
        {
            private readonly PaintSpec _s;
            private readonly int _i, _j, _cols;
            private readonly float _ax, _ay, _bx, _by, _h;

            public Face(PaintSpec s, int i, int j, float ax, float ay, float bx, float by, float len)
            {
                _s = s; _i = i; _j = j; _ax = ax; _ay = ay; _bx = bx; _by = by;
                _cols = Math.Max(1, (int)MathF.Ceiling(len / Cell));
                _h = MathF.Max(1e-3f, 0.5f * (s.Z1[i] + s.Z1[j]) - s.Z0);
            }

            private void Point(float u, float t, float off, out float x, out float y, out float z, out float nx, out float ny)
            {
                nx = _ax + (_bx - _ax) * u; ny = _ay + (_by - _ay) * u;
                float l = MathF.Max(1e-5f, MathF.Sqrt(nx * nx + ny * ny));
                nx /= l; ny /= l;
                x = _s.X[_i] + (_s.X[_j] - _s.X[_i]) * u + nx * off;
                y = _s.Y[_i] + (_s.Y[_j] - _s.Y[_i]) * u + ny * off;
                z = _s.Z0 + (_s.Z1[_i] + (_s.Z1[_j] - _s.Z1[_i]) * u - _s.Z0) * t;
            }

            /// <summary>Hauteurs (0..1) des rangées de sommets : une rangée près du sol, pour l'ombre du pied.</summary>
            private List<float> Rows()
            {
                var rows = new List<float> { 0f };
                float foot = 0.15f / _h;
                if (foot < 0.6f) rows.Add(foot);
                int more = Math.Max(1, (int)MathF.Ceiling((1f - (foot < 0.6f ? foot : 0f)) * _h / 0.8f));
                float from = rows[rows.Count - 1];
                for (int k = 1; k <= more; k++) rows.Add(from + (1f - from) * k / more);
                return rows;
            }

            public void Plain(ShapeMesh m, uint rgb) => Banded(m, null, rgb);

            public void Banded(ShapeMesh m, List<ColorBand> bands, uint rgb)
            {
                List<float> rows = Rows();
                if (bands == null || bands.Count == 0) { Strip(m, rows, rgb); return; }
                var part = new List<float>();
                foreach (ColorBand b in bands)
                {
                    part.Clear();
                    part.Add(b.A);
                    foreach (float r in rows) if (r > b.A + 1e-3f && r < b.B - 1e-3f) part.Add(r);
                    part.Add(b.B);
                    Strip(m, part, b.Rgb);
                }
            }

            private void Strip(ShapeMesh m, List<float> rows, uint rgb)
            {
                int first = m.VertexCount;
                foreach (float t in rows)
                    for (int c = 0; c <= _cols; c++)
                    {
                        Point((float)c / _cols, t, 0f, out float x, out float y, out float z, out float nx, out float ny);
                        m.AddColored(x, y, z, nx, ny, 0f, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
                    }
                Link(m, first, rows.Count);
            }

            public void Painted(ShapeMesh m, Func<float, float, (float X, float Y)> art)
            {
                List<float> rows = Rows();
                int first = m.VertexCount;
                foreach (float t in rows)
                    for (int c = 0; c <= _cols; c++)
                    {
                        float u = (float)c / _cols;
                        Point(u, t, Skin, out float x, out float y, out float z, out float nx, out float ny);
                        (float ax, float ay) = art(u, t);
                        m.AddArt(x, y, z, nx, ny, 0f, ax, ay);
                    }
                Link(m, first, rows.Count);
            }

            private void Link(ShapeMesh m, int first, int rows)
            {
                for (int r = 0; r + 1 < rows; r++)
                for (int c = 0; c < _cols; c++)
                {
                    int a = first + r * (_cols + 1) + c, b = a + 1, d = a + _cols + 1, e = d + 1;
                    CrewShape.AddTriangle(m, a, b, e);
                    CrewShape.AddTriangle(m, a, e, d);
                }
            }
        }
    }

    /// <summary>
    /// Traits noirs façon dessin animé, en volume : barres le long des arêtes et « coques » retournées (un double un peu plus
    /// grand dont on ne voit que l'intérieur) qui bordent la silhouette. Les triangles sont orientés pour un matériau qui
    /// cache les faces arrière : barres vers l'extérieur, coques vers l'intérieur.
    /// </summary>
    internal static class InkPen
    {
        public const float Width = 0.02f; // demi-largeur d'un trait (les contours du jeu font 0,04 à 0,05 de large)

        private static void Oriented(ShapeMesh m, int a, int b, int c, float ox, float oy, float oz)
        {
            float ux = m.X[b] - m.X[a], uy = m.Y[b] - m.Y[a], uz = m.Z[b] - m.Z[a], vx = m.X[c] - m.X[a], vy = m.Y[c] - m.Y[a], vz = m.Z[c] - m.Z[a];
            float cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
            if (cx * cx + cy * cy + cz * cz < 1e-16f) return;
            float gx = (m.X[a] + m.X[b] + m.X[c]) / 3f - ox, gy = (m.Y[a] + m.Y[b] + m.Y[c]) / 3f - oy, gz = (m.Z[a] + m.Z[b] + m.Z[c]) / 3f - oz;
            bool ok = cx * gx + cy * gy + cz * gz >= 0f;
            m.Tris.Add(a); m.Tris.Add(ok ? b : c); m.Tris.Add(ok ? c : b);
        }

        private static int Put(ShapeMesh m, float x, float y, float z) => m.Add(x, y, z, 0f, 0f, 1f, CrewZone.Body);

        /// <summary>Barre à quatre côtés entre deux anneaux de quatre sommets.</summary>
        private static void Sleeve(ShapeMesh m, int r0, int r1, float ox, float oy, float oz)
        {
            for (int k = 0; k < 4; k++)
            {
                int a = r0 + k, b = r0 + (k + 1) % 4, c = r1 + k, d = r1 + (k + 1) % 4;
                Oriented(m, a, b, d, ox, oy, oz);
                Oriented(m, a, d, c, ox, oy, oz);
            }
        }

        /// <summary>Direction de l'onglet au sommet i d'un contour (sens direct) : à la distance 1 des deux côtés.</summary>
        private static void Mitre(IList<float> xs, IList<float> ys, int i, out float mx, out float my)
        {
            int n = xs.Count, p = (i + n - 1) % n, j = (i + 1) % n;
            float ax = ys[i] - ys[p], ay = xs[p] - xs[i], bx = ys[j] - ys[i], by = xs[i] - xs[j];
            float al = MathF.Max(1e-6f, MathF.Sqrt(ax * ax + ay * ay)), bl = MathF.Max(1e-6f, MathF.Sqrt(bx * bx + by * by));
            ax /= al; ay /= al; bx /= bl; by /= bl;
            float sx = ax + bx, sy = ay + by, sl = MathF.Sqrt(sx * sx + sy * sy);
            if (sl < 1e-3f) { mx = bx; my = by; return; }
            sx /= sl; sy /= sl;
            float d = MathF.Max(0.55f, sx * bx + sy * by);
            mx = sx / d; my = sy / d;
        }

        /// <summary>Trait le long d'un contour fermé (sens direct), à la hauteur z de chaque coin (ou à la hauteur « flat »).</summary>
        public static void Loop(ShapeMesh m, IList<float> xs, IList<float> ys, IList<float> z, float flat, float w)
        {
            int n = xs.Count, first = m.VertexCount;
            for (int i = 0; i < n; i++)
            {
                Mitre(xs, ys, i, out float mx, out float my);
                float h = z != null ? z[i] : flat;
                Put(m, xs[i] + mx * w, ys[i] + my * w, h + w);
                Put(m, xs[i] + mx * w, ys[i] + my * w, h - w);
                Put(m, xs[i] - mx * w, ys[i] - my * w, h - w);
                Put(m, xs[i] - mx * w, ys[i] - my * w, h + w);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float hi = z != null ? z[i] : flat, hj = z != null ? z[j] : flat;
                Sleeve(m, first + 4 * i, first + 4 * j, 0.5f * (xs[i] + xs[j]), 0.5f * (ys[i] + ys[j]), 0.5f * (hi + hj));
            }
        }

        /// <summary>Trait vertical à l'arête i d'un contour (sens direct).</summary>
        public static void Post(ShapeMesh m, IList<float> xs, IList<float> ys, int i, float z0, float z1, float w)
        {
            Mitre(xs, ys, i, out float mx, out float my);
            int r0 = m.VertexCount;
            for (int k = 0; k < 2; k++)
            {
                float z = k == 0 ? z0 : z1;
                Put(m, xs[i] + mx * w, ys[i] + my * w, z);
                Put(m, xs[i] - my * w, ys[i] + mx * w, z);
                Put(m, xs[i] - mx * w, ys[i] - my * w, z);
                Put(m, xs[i] + my * w, ys[i] - mx * w, z);
            }
            Sleeve(m, r0, r0 + 4, xs[i], ys[i], 0.5f * (z0 + z1));
        }

        /// <summary>Barre droite de section carrée entre deux points quelconques (w = demi-largeur).</summary>
        public static void Bar(ShapeMesh m, float ax, float ay, float az, float bx, float by, float bz, float w)
        {
            float dx = bx - ax, dy = by - ay, dz = bz - az, l = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
            if (l < 1e-5f) return;
            dx /= l; dy /= l; dz /= l;
            float sx, sy, sz = 0f; // un axe horizontal perpendiculaire
            if (MathF.Abs(dz) > 0.95f) { sx = 1f; sy = 0f; }
            else { float h = MathF.Sqrt(dx * dx + dy * dy); sx = -dy / h; sy = dx / h; }
            float tx = dy * sz - dz * sy, ty = dz * sx - dx * sz, tz = dx * sy - dy * sx;
            int r0 = m.VertexCount;
            for (int k = 0; k < 2; k++)
            {
                float x = k == 0 ? ax : bx, y = k == 0 ? ay : by, z = k == 0 ? az : bz;
                Put(m, x + (sx + tx) * w, y + (sy + ty) * w, z + (sz + tz) * w);
                Put(m, x + (sx - tx) * w, y + (sy - ty) * w, z + (sz - tz) * w);
                Put(m, x - (sx + tx) * w, y - (sy + ty) * w, z - (sz + tz) * w);
                Put(m, x - (sx - tx) * w, y - (sy - ty) * w, z - (sz - tz) * w);
            }
            Sleeve(m, r0, r0 + 4, 0.5f * (ax + bx), 0.5f * (ay + by), 0.5f * (az + bz));
        }

        /// <summary>Coque retournée d'un volume droit : ses côtés et son dessus, un peu plus grands, vus de l'intérieur.</summary>
        public static void Shell(ShapeMesh m, IList<float> xs, IList<float> ys, float z0, IList<float> z1, List<int> tris, float w)
        {
            int n = xs.Count, first = m.VertexCount;
            for (int i = 0; i < n; i++)
            {
                Mitre(xs, ys, i, out float mx, out float my);
                Put(m, xs[i] + mx * w, ys[i] + my * w, z0);
                Put(m, xs[i] + mx * w, ys[i] + my * w, z1[i] + w);
            }
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n, a = first + 2 * i, b = first + 2 * j;
                // vus de l'extérieur (sens direct) ce serait a, b, b+1 : on les retourne
                m.Tris.Add(a); m.Tris.Add(b + 1); m.Tris.Add(b);
                m.Tris.Add(a); m.Tris.Add(a + 1); m.Tris.Add(b + 1);
            }
            for (int t = 0; t + 2 < tris.Count; t += 3)
            {
                int a = first + 2 * tris[t] + 1, b = first + 2 * tris[t + 1] + 1, c = first + 2 * tris[t + 2] + 1;
                float cz = (m.X[b] - m.X[a]) * (m.Y[c] - m.Y[a]) - (m.Y[b] - m.Y[a]) * (m.X[c] - m.X[a]);
                m.Tris.Add(a); m.Tris.Add(cz > 0f ? c : b); m.Tris.Add(cz > 0f ? b : c); // vu d'en dessous
            }
        }

        /// <summary>
        /// Coque retournée d'une forme quelconque (table, chaise, lit...) : chaque point est poussé de w vers l'extérieur, les
        /// sommets confondus ensemble pour que la coque reste fermée aux arêtes.
        /// </summary>
        public static void Hull(ShapeMesh s, float w, ShapeMesh ink)
        {
            var ids = new Dictionary<(int, int, int), int>();
            var map = new int[s.VertexCount];
            var normals = new List<List<(float X, float Y, float Z)>>();
            var at = new List<(float X, float Y, float Z)>();
            for (int i = 0; i < map.Length; i++)
            {
                var key = ((int)MathF.Round(s.X[i] * 400f), (int)MathF.Round(s.Y[i] * 400f), (int)MathF.Round(s.Z[i] * 400f));
                if (!ids.TryGetValue(key, out int id))
                {
                    id = normals.Count;
                    ids[key] = id;
                    normals.Add(new List<(float, float, float)>());
                    at.Add((s.X[i], s.Y[i], s.Z[i]));
                }
                map[i] = id;
                List<(float X, float Y, float Z)> list = normals[id];
                bool known = false;
                foreach ((float x, float y, float z) in list) known |= x * s.Nx[i] + y * s.Ny[i] + z * s.Nz[i] > 0.97f;
                if (!known) list.Add((s.Nx[i], s.Ny[i], s.Nz[i]));
            }
            int first = ink.VertexCount;
            for (int id = 0; id < normals.Count; id++)
            {
                float sx = 0f, sy = 0f, sz = 0f;
                foreach ((float x, float y, float z) in normals[id]) { sx += x; sy += y; sz += z; }
                float l = MathF.Sqrt(sx * sx + sy * sy + sz * sz);
                if (l < 1e-3f) { (sx, sy, sz) = normals[id][0]; l = 1f; }
                sx /= l; sy /= l; sz /= l;
                float least = 1f;
                foreach ((float x, float y, float z) in normals[id]) least = MathF.Min(least, x * sx + y * sy + z * sz);
                float d = w / MathF.Max(0.55f, least);
                Put(ink, at[id].X + sx * d, at[id].Y + sy * d, at[id].Z + sz * d);
            }
            for (int t = 0; t + 2 < s.Tris.Count; t += 3)
            {
                int a = map[s.Tris[t]], b = map[s.Tris[t + 1]], c = map[s.Tris[t + 2]];
                if (a == b || b == c || a == c) continue;
                ink.Tris.Add(first + a); ink.Tris.Add(first + c); ink.Tris.Add(first + b); // sens inversé : vue de l'intérieur
            }
        }
    }
}
