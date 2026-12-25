using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Appareil photo de la carte vue de dessus (voir <see cref="Rig.MapCamera"/>).</summary>
    internal interface IMapCamera
    {
        /// <summary>Prépare la caméra ; faux si elle est inutilisable (la 3D se construit alors sans mesures).</summary>
        bool Begin();
        /// <summary>Carré de côté « side » dont le coin sud-ouest est (x0, y0), en px × px pixels.</summary>
        MapPhoto Take(float x0, float y0, float side, int px);
        void End();
    }

    /// <summary>
    /// Mesures sur les dessins du jeu, une seule fois à la construction de la carte : chaque meuble est photographié avec et
    /// sans son dessin (vraie largeur, vraie hauteur, couleurs de ses côtés) et la carte entière l'est sans les meubles
    /// (couleurs des murs, meubles dessinés dans l'image d'une pièce). Sans photo, tout garde des valeurs par défaut.
    /// </summary>
    internal sealed partial class WallSystem
    {
        /// <summary>Ce que le dessin d'un meuble a appris sur lui.</summary>
        private sealed class PropMeasure
        {
            public IntPtr Col;
            public float Cx, Cy;
            public ArtFit Fit;
            public bool Own;                     // mesuré sur son propre dessin (sinon dans l'image de la pièce)
            public uint Front, Top;              // couleurs dominantes de la face avant et du dessus
            public List<ColorBand> Left, Right;  // bandes de couleur près des bords ouest et est de la face avant
            public float DiscR, DiscH;           // plateau rond (table entourée de bancs) : rayon et hauteur, 0 = non trouvé
            public ArtMask Shown;                // ce que son propre dessin couvre (null : dessiné dans l'image de la pièce)
        }

        private sealed class MeasureJob
        {
            public Collider2D Col;
            public List<float> X, Y;
            public List<SpriteRenderer> Art;
        }

        private readonly List<PropMeasure> _measures = new List<PropMeasure>();
        private MapPhoto _map; // carte entière, sans les dessins des meubles ni des portes (libérée à la fin de la construction)
        private IMapCamera _camera;
        /// <summary>La photo de la carte n'a rien vu : le décor a ses formes et ses couleurs par défaut (voir <see cref="MapSchedule"/>).</summary>
        public bool BlankPhoto { get; private set; }
        private const float MapPhotoPpu = 40f, MapPhotoPpuMobile = 26f;
        private const int MapTile = 1024;

        private PropMeasure MeasureOf(Collider2D col, float cx, float cy)
        {
            if (_measures.Count == 0 || col == null) return null;
            IntPtr key;
            try { key = col.Pointer; } catch { return null; }
            foreach (PropMeasure m in _measures)
                if (m.Col == key && MathF.Abs(m.Cx - cx) < 0.02f && MathF.Abs(m.Cy - cy) < 0.02f) return m;
            return null;
        }

        /// <summary>Photographie la carte et mesure tous ses meubles (dont les objets adossés aux murs).</summary>
        private void MeasureMap(List<Solid> solids, bool props)
        {
            _measures.Clear();
            _map = null;
            BlankPhoto = false;
            if (_camera == null || !ModConfig.MeasureArt.Value) return;
            var jobs = new List<MeasureJob>();
            try
            {
                // Tous les dessins à cacher sont connus avant la première photo.
                if (props)
                    foreach (Solid s in solids)
                    {
                        if (s.Furniture) jobs.Add(NewJob(s.Col, s.Polys[0].X, s.Polys[0].Y, true));
                        else if (s.BumpX != null)
                            for (int i = 0; i < s.BumpX.Count; i++) jobs.Add(NewJob(s.Col, s.BumpX[i], s.BumpY[i], false));
                    }
                var watch = System.Diagnostics.Stopwatch.StartNew();
                if (!_camera.Begin()) return;
                int own = 0, painted = 0;
                try
                {
                    HideArtForGround();
                    _map = PhotographMap(solids);
                    if (_map != null && _map.Blank)
                    {
                        BlankPhoto = true;
                        _map = null;
                        jobs.Clear();
                        AmongUs3DPlugin.Logger.LogWarning("Photo de la carte vide : formes et couleurs par défaut.");
                    }
                    foreach (MeasureJob j in jobs)
                    {
                        if (j == null) continue;
                        try
                        {
                            PropMeasure m = Measure(j);
                            if (m == null) continue;
                            _measures.Add(m);
                            if (m.Own) own++; else painted++;
                        }
                        catch (Exception e) { Safe.Report("Mesure d'un meuble", e); }
                    }
                }
                finally
                {
                    RestoreArtAfterGround();
                    _camera.End();
                }
                AmongUs3DPlugin.Logger.LogInfo($"Dessins mesurés : {own} meubles à part, {painted} dans l'image d'une pièce, sur {jobs.Count} " +
                                               $"(carte {(_map != null ? _map.W + " x " + _map.H : "absente")}, {watch.ElapsedMilliseconds} ms)");
            }
            catch (Exception e)
            {
                _map = null;
                Safe.Report("Photo de la carte", e);
            }
        }

        private MeasureJob NewJob(Collider2D col, IList<float> px, IList<float> py, bool children)
        {
            var j = new MeasureJob { Col = col, X = new List<float>(px), Y = new List<float>(py), Art = new List<SpriteRenderer>() };
            PropShape.Clean(j.X, j.Y);
            if (j.X.Count < 3) return null;
            CollectPropArt(col, j.X, j.Y, children, j.Art);
            return j;
        }

        /// <summary>Carte entière, par carreaux, sans les dessins des meubles (déjà cachés).</summary>
        private MapPhoto PhotographMap(List<Solid> solids)
        {
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach (WallSeg s in _segments)
            {
                x0 = MathF.Min(x0, MathF.Min(s.ax, s.bx)); x1 = MathF.Max(x1, MathF.Max(s.ax, s.bx));
                y0 = MathF.Min(y0, MathF.Min(s.ay, s.by)); y1 = MathF.Max(y1, MathF.Max(s.ay, s.by));
            }
            foreach (Solid s in solids)
                foreach (Edge e in s.Edges)
                {
                    x0 = MathF.Min(x0, MathF.Min(e.Ax, e.Bx)); x1 = MathF.Max(x1, MathF.Max(e.Ax, e.Bx));
                    y0 = MathF.Min(y0, MathF.Min(e.Ay, e.By)); y1 = MathF.Max(y1, MathF.Max(e.Ay, e.By));
                }
            if (x1 < x0) return null;
            x0 -= 1f; y0 -= 1f; x1 += 1f; y1 += 2.5f;
            float ppu = Platform.IsMobile ? MapPhotoPpuMobile : MapPhotoPpu;
            ppu = MathF.Min(ppu, 4000f / MathF.Max(x1 - x0, y1 - y0)); // carte immense : photo moins fine
            int w = (int)MathF.Ceiling((x1 - x0) * ppu), h = (int)MathF.Ceiling((y1 - y0) * ppu);
            if (w < 8 || h < 8) return null;
            var rgb = new byte[3 * w * h];
            float side = MapTile / ppu;
            for (int ty = 0; ty < h; ty += MapTile)
            for (int tx = 0; tx < w; tx += MapTile)
            {
                MapPhoto p = _camera.Take(x0 + tx / ppu, y0 + ty / ppu, side, MapTile);
                if (p == null) return null;
                int cw = Math.Min(MapTile, w - tx), ch = Math.Min(MapTile, h - ty);
                for (int j = 0; j < ch; j++) Buffer.BlockCopy(p.Rgb, 3 * j * p.W, rgb, 3 * ((ty + j) * w + tx), 3 * cw);
            }
            return new MapPhoto(x0, y0, ppu, w, h, rgb);
        }

        private PropMeasure Measure(MeasureJob j)
        {
            Footprint f = PropShape.Analyze(j.X, j.Y);
            if (f.HalfLen < 0.03f) return null;
            ArtReader.Bounds(j.X, j.Y, out float minX, out float minY, out float maxX, out float maxY);
            var m = new PropMeasure { Col = j.Col.Pointer, Cx = f.Cx, Cy = f.Cy };
            bool straight = f.IsBox && (MathF.Abs(f.Ux) > 0.995f || MathF.Abs(f.Uy) > 0.995f);
            MapPhoto with = null, without = null;

            // Seuls les dessins vraiment affichés (cachés à l'instant pour la photo du sol) peuvent être mesurés.
            var art = new List<SpriteRenderer>();
            foreach (SpriteRenderer r in j.Art)
                if (_groundHidden.Exists(x => x.Pointer == r.Pointer)) art.Add(r);
            if (art.Count > 0)
            {
                float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
                foreach (SpriteRenderer r in art)
                {
                    Bounds b = r.bounds;
                    Vector3 mn = b.min, mx = b.max;
                    x0 = MathF.Min(x0, mn.x); y0 = MathF.Min(y0, mn.y); x1 = MathF.Max(x1, mx.x); y1 = MathF.Max(y1, mx.y);
                }
                x0 = MathF.Max(x0, minX - 0.8f) - 0.06f; x1 = MathF.Min(x1, maxX + 0.8f) + 0.06f;
                y0 = MathF.Max(y0, minY - 0.8f) - 0.06f; y1 = MathF.Min(y1, maxY + 2.4f) + 0.06f;
                float side = MathF.Max(x1 - x0, y1 - y0);
                if (side > 0.1f && side < 14f)
                {
                    int px = side > 2.4f ? 256 : 128;
                    without = _camera.Take(x0, y0, side, px);
                    foreach (SpriteRenderer r in art) r.enabled = true;
                    try { with = _camera.Take(x0, y0, side, px); }
                    finally { foreach (SpriteRenderer r in art) r.enabled = false; }
                    m.Fit = ArtReader.Fit(with, without, j.X, j.Y, straight);
                    m.Own = m.Fit.Ok;
                    if (m.Own) m.Shown = new ArtMask(with, without);
                }
            }
            MapPhoto photo = with;
            if (!m.Own)
            {
                if (art.Count > 0 || _map == null) return null; // dessin à part mais illisible : valeurs par défaut
                photo = _map; without = null;
                m.Fit = ArtReader.FitPainted(_map, j.X, j.Y, 0.9f);
            }
            // table ronde entourée de bancs : le contour de la collision est celui des bancs, le plateau est plus petit
            if (f.IsRound && f.HalfLen >= 0.95f)
            {
                ArtFit disc = ArtReader.FitPainted(photo, j.X, j.Y, 0.24f, 0.62f, 0.46f, 0.86f);
                if (disc.Ok) { m.DiscR = 0.5f * (disc.R - disc.L); m.DiscH = disc.H; }
            }

            // Dessin sans traits reconnaissables : hauteur supposée (celle des obstacles bas), couleurs prises au même endroit.
            ArtFit a = m.Fit.Ok ? m.Fit : GuessFit(j.X, j.Y, M.Clamp(ModConfig.ObstacleHeight.Value, 0.1f, 1f));
            float w = a.R - a.L, edge = MathF.Min(0.06f, 0.15f * w), strip = MathF.Min(0.16f, 0.25f * w), foot = MathF.Min(0.05f, 0.2f * a.H);
            // La face avant n'est pas toujours droite (fût, caisse de biais) : on la suit au bord ouest et au bord est.
            FrontEdge(j.X, j.Y, a, a.L + edge + 0.5f * strip, out float leftY);
            FrontEdge(j.X, j.Y, a, a.R - edge - 0.5f * strip, out float rightY);
            FrontEdge(j.X, j.Y, a, 0.5f * (a.L + a.R), out float midY);
            if (a.H > 0.1f)
            {
                m.Left = ArtReader.Bands(photo, a.L + edge, a.L + edge + strip, leftY + foot, leftY + a.H - foot, shown: m.Shown);
                m.Right = ArtReader.Bands(photo, a.R - edge - strip, a.R - edge, rightY + foot, rightY + a.H - foot, shown: m.Shown);
                m.Front = ArtReader.Dominant(photo, a.L + 0.2f * w, midY + foot, a.R - 0.2f * w, midY + a.H - foot, without);
            }
            m.Top = ArtReader.Dominant(photo, a.L + 0.15f * w, midY + a.H + 0.04f, a.R - 0.15f * w, a.T - 0.04f, without);
            if (m.Front == 0) m.Front = m.Top;
            if (m.Top == 0) m.Top = m.Front;
            return m;
        }

        /// <summary>Ordonnée du bas de la face avant dessinée, à l'abscisse x du dessin.</summary>
        private static void FrontEdge(List<float> xs, List<float> ys, in ArtFit a, float x, out float y)
        {
            ArtReader.Bounds(xs, ys, out float minX, out float minY, out float maxX, out float maxY);
            float at = minX + (x - a.L) * (maxX - minX) / MathF.Max(1e-3f, a.R - a.L), lo = float.MaxValue;
            for (int i = 0, j = xs.Count - 1; i < xs.Count; j = i++)
            {
                if ((xs[j] > at) == (xs[i] > at)) continue;
                lo = MathF.Min(lo, ys[j] + (ys[i] - ys[j]) * (at - xs[j]) / (xs[i] - xs[j]));
            }
            float k = MathF.Max(0f, a.T - a.B - a.H) / MathF.Max(1e-3f, maxY - minY);
            y = a.B + (lo < float.MaxValue ? (lo - minY) * k : 0f);
        }
    }
}
