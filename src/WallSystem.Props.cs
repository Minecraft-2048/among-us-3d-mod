using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Meubles modelés en 3D (réglage Decor3D) : voir <see cref="PropShape"/>.</summary>
    internal sealed partial class WallSystem
    {
        private readonly List<(float X, float Y)> _emergencyAt = new List<(float, float)>(), _consolesAt = new List<(float, float)>();
        private readonly Dictionary<PropKind, int> _propCounts = new Dictionary<PropKind, int>();
        private bool _emergencySolid;

        private static string NameOf(Solid s)
        {
            try { return s.Col.gameObject.name ?? ""; } catch { return ""; }
        }

        /// <summary>Repère le bouton d'urgence et les consoles de tâches, pour reconnaître les meubles qui les portent.</summary>
        private void FindPropHints(MonoBehaviour mapRoot)
        {
            _emergencyAt.Clear();
            _consolesAt.Clear();
            try
            {
                foreach (SystemConsole sc in mapRoot.GetComponentsInChildren<SystemConsole>(true))
                {
                    if (sc == null) continue;
                    bool emergency = false;
                    try { emergency = sc.MinigamePrefab != null && sc.MinigamePrefab.TryCast<EmergencyMinigame>() != null; }
                    catch { /* ignoré */ }
                    if (!emergency) emergency = sc.name.IndexOf("emergency", StringComparison.OrdinalIgnoreCase) >= 0;
                    Vector3 p = sc.transform.position;
                    (emergency ? _emergencyAt : _consolesAt).Add((p.x, p.y));
                }
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogDebug("Consoles système : " + e.Message); }
            try
            {
                foreach (global::Console c in mapRoot.GetComponentsInChildren<global::Console>(true))
                {
                    if (c == null) continue;
                    Vector3 p = c.transform.position;
                    _consolesAt.Add((p.x, p.y));
                }
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogDebug("Consoles de tâches : " + e.Message); }
        }

        /// <summary>Direction (unitaire) du mur "vision" le plus proche ; par défaut le nord (le jeu dessine les faces sud).</summary>
        private void NearestWallDir(float x, float y, out float dx, out float dy)
        {
            dx = 0f; dy = 1f;
            float best = 6f;
            foreach (WallSeg s in _segments)
            {
                if (!_meshes[s.owner].Scan) continue;
                float sx = s.bx - s.ax, sy = s.by - s.ay, l2 = sx * sx + sy * sy;
                float t = l2 < 1e-8f ? 0f : M.Clamp01(((x - s.ax) * sx + (y - s.ay) * sy) / l2);
                float qx = s.ax + sx * t - x, qy = s.ay + sy * t - y, d = MathF.Sqrt(qx * qx + qy * qy);
                if (d >= best || d < 1e-4f) continue;
                best = d; dx = qx / d; dy = qy / d;
            }
        }

        private static uint ToRgb(Color c) => ((uint)U.ToByte(c.r) << 16) | ((uint)U.ToByte(c.g) << 8) | U.ToByte(c.b);

        /// <summary>Meuble modelé : partie opaque colorée + peau peinte avec le dessin du jeu.</summary>
        private bool BuildProp(Solid s, MapKind map, float obstacleH, Color obstacleColor, int layer)
        {
            Poly poly = s.Polys[0];
            return BuildProp(s.Col, NameOf(s), new List<float>(poly.X), new List<float>(poly.Y), false, map, obstacleH, obstacleColor, layer);
        }

        /// <param name="generic">vrai pour un contour d'objet adossé à un mur : sa forme est gardée telle quelle</param>
        private bool BuildProp(Collider2D col, string name, List<float> xs, List<float> ys, bool generic, MapKind map,
                               float obstacleH, Color obstacleColor, int layer)
        {
            PropShape.Clean(xs, ys);
            if (xs.Count < 3) return false;
            Footprint f = PropShape.Analyze(xs, ys);
            if (f.HalfLen < 0.03f) return false;

            var h = new PropHints
            {
                Indoor = map != MapKind.Polus && map != MapKind.Fungle,
                Blue = map == MapKind.Skeld,
                Height = obstacleH,
                BaseColor = ToRgb(obstacleColor),
            };
            // Si le bouton d'urgence a sa propre collision, c'est elle qui le dessine (voir PropKind.Button).
            if (!_emergencySolid)
                foreach ((float x, float y) in _emergencyAt)
                    if (PropShape.Near(f, x, y, 0.25f)) h.Emergency = true;
            NearestWallDir(f.Cx, f.Cy, out h.WallX, out h.WallY);
            h.LookX = h.WallX; h.LookY = h.WallY;
            float bestConsole = 2.5f;
            foreach ((float x, float y) in _consolesAt)
            {
                if (PropShape.Near(f, x, y, 0.35f)) h.TaskConsole = true;
                float dx = x - f.Cx, dy = y - f.Cy, d = MathF.Sqrt(dx * dx + dy * dy);
                if (d < bestConsole && d > 0.05f) { bestConsole = d; h.LookX = dx / d; h.LookY = dy / d; }
            }

            // Ce que son dessin apprend du meuble (vraie hauteur, largeur, couleurs) ; à défaut, sa hauteur d'après les bords
            // de son dessin (voir SpriteRise).
            PropMeasure pm = MeasureOf(col, f.Cx, f.Cy);
            bool measured = pm != null && pm.Fit.Ok;
            if (measured) h.ArtHeight = pm.Fit.H;
            else if (!generic && ModConfig.TrueHeights.Value) h.ArtHeight = SpriteRise(col, xs, ys);
            if (pm != null)
            {
                h.Tint = pm.Top != 0 ? pm.Top : pm.Front;
                h.DiscR = pm.DiscR; h.DiscH = pm.DiscH;
            }
            PropKind kind = generic ? PropKind.Generic : PropShape.Classify(name, f, h);
            // Un pupitre ou une caisse dont le dessin monte haut est en réalité un meuble haut (armoire, machine).
            if ((kind == PropKind.Console || kind == PropKind.Crate) && h.ArtHeight >= 0.8f) kind = PropKind.Cabinet;

            ArtFit fit = measured ? pm.Fit : GuessFit(xs, ys, h.ArtHeight >= 0.05f ? h.ArtHeight : obstacleH);
            // Table entourée de bancs : c'est la hauteur de son plateau qui compte, pas celle des bancs.
            if (kind == PropKind.RoundTable && h.DiscR > 0f) { fit = GuessFit(xs, ys, h.DiscH); measured = true; }
            var solid = new ShapeMesh();
            var art = new ShapeMesh();
            ShapeMesh ink = InkMaterial() != null ? new ShapeMesh() : null;
            float top, artTop;
            bool painted = false;
            try { painted = PaintProp(kind, f, xs, ys, h, pm, fit, solid, art, ink, out top); }
            catch (Exception e) { Safe.Report("Meuble peint", e); top = 0f; }
            if (painted) artTop = fit.H;
            else
            {
                solid = new ShapeMesh();
                art = new ShapeMesh();
                top = PropShape.Build(kind, f, xs, ys, h, solid, art);
                // Le dessin du jeu montre un point à la hauteur z en (x, y + z). À la vraie hauteur il se plaque tel quel ;
                // sinon il est calé sur la hauteur des anciens blocs.
                bool trueHeight = kind == PropKind.Cabinet || (kind == PropKind.Generic && h.ArtHeight >= 0.2f);
                float artK;
                if (trueHeight || top <= 0.01f) artK = 1f;
                // Le dessus du meuble est dessiné décalé de sa hauteur "2D", mesurée sur son dessin : on le prend là.
                else if (ModConfig.ArtFromSprite.Value && h.ArtHeight >= 0.05f) artK = M.Clamp(h.ArtHeight / top, 0.15f, 1.5f);
                else artK = M.Clamp(obstacleH / top, 0.3f, 1.5f);
                if (measured) PlaceArt(art, xs, ys, fit, top);
                else for (int i = 0; i < art.VertexCount; i++) { art.ArtX.Add(art.X[i]); art.ArtY.Add(art.Y[i] + art.Z[i] * artK); }
                artTop = top * artK;
                if (ink != null)
                {
                    ink = new ShapeMesh();
                    try { InkPen.Hull(solid, 0.9f * InkPen.Width, ink); }
                    catch (Exception e) { Safe.Report("Contour d'un meuble", e); ink = null; }
                }
            }

            Load(_b, solid, true);
            WallMesh body = Commit(_b, col, U.Col(1f, 1f, 1f), layer, false, "AU3D_Meuble3D", false);
            if (body == null) return false;
            Furnish(body);
            _obstacles.Add((xs, ys, top));
            Load(_bt, art, false);
            Furnish(Commit(_bt, col, U.Col(1f, 1f, 1f), layer, false, "AU3D_Meuble3DDessin", true)); // rien pour un meuble tout en couleurs (lit, chaise)
            CommitInk(ink, col, layer, "AU3D_Meuble3DContour");
            // Son dessin à plat ne doit plus se voir au sol : caché s'il est à part, sinon (dessin intégré à l'image du sol)
            // recouvert par une ombre douce.
            bool ownArt = CollectPropArt(col, xs, ys, !generic);
            RecordArtZone(col, xs, ys, artTop, !ownArt, !generic,
                          kind == PropKind.RoundTable || kind == PropKind.Drum || kind == PropKind.Button, f.Fill, measured ? fit.T : 0f);

            _propCounts.TryGetValue(kind, out int count);
            _propCounts[kind] = count + 1;
            if (ModConfig.DumpGeometry.Value)
                AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant(
                    $"PROP|{kind}|{name}|{f.Cx:0.00},{f.Cy:0.00}|{2f * f.HalfLen:0.00}x{2f * f.HalfWid:0.00}|rond={f.Roundness:0.00} plein={f.Fill:0.00}|urgence={h.Emergency} console={h.TaskConsole}|haut={top:0.00} dessin={h.ArtHeight:0.00} {(measured ? (pm.Own ? "mesuré" : "mesuré dans la pièce") : "supposé")} {fit.L:0.00}..{fit.R:0.00} {fit.B:0.00}..{fit.T:0.00}|sol={_lastArtNote}|axe={f.Ux:0.00},{f.Uy:0.00}"));
            return true;
        }

        /// <summary>Dessin supposé d'un meuble qui n'a pas pu être mesuré : son contour, monté de sa hauteur dessinée.</summary>
        private static ArtFit GuessFit(List<float> xs, List<float> ys, float drawn)
        {
            ArtReader.Bounds(xs, ys, out float minX, out float minY, out float maxX, out float maxY);
            return new ArtFit { L = minX, R = maxX, B = minY, T = maxY + drawn, H = drawn };
        }

        /// <summary>Peau d'un meuble modelé (table...) : chaque point prend sa place dans le dessin mesuré du meuble.</summary>
        private static void PlaceArt(ShapeMesh art, List<float> xs, List<float> ys, in ArtFit fit, float top)
        {
            ArtReader.Bounds(xs, ys, out float minX, out float minY, out float maxX, out float maxY);
            float sx = (fit.R - fit.L) / MathF.Max(1e-3f, maxX - minX), ky = MathF.Max(0f, fit.T - fit.B - fit.H) / MathF.Max(1e-3f, maxY - minY);
            float kz = fit.H / MathF.Max(0.05f, top);
            for (int i = 0; i < art.VertexCount; i++)
            {
                art.ArtX.Add(fit.L + (art.X[i] - minX) * sx);
                art.ArtY.Add(fit.B + (art.Y[i] - minY) * ky + art.Z[i] * kz);
            }
        }

        /// <summary>
        /// Vraie hauteur d'un meuble, lue sur son dessin : le jeu dessine le dessus d'un objet de hauteur H décalé de H
        /// vers le haut, donc son dessin dépasse d'autant le haut de sa collision. 0 si le dessin est introuvable ou douteux.
        /// </summary>
        private static float SpriteRise(Collider2D col, List<float> xs, List<float> ys)
        {
            try
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i < xs.Count; i++)
                {
                    minX = MathF.Min(minX, xs[i]); maxX = MathF.Max(maxX, xs[i]);
                    minY = MathF.Min(minY, ys[i]); maxY = MathF.Max(maxY, ys[i]);
                }
                SpriteRenderer sr = col.GetComponent<SpriteRenderer>();
                if (sr == null)
                {
                    Transform parent = col.transform.parent;
                    if (parent != null) sr = parent.GetComponent<SpriteRenderer>();
                }
                if (sr == null || sr.sprite == null || !sr.enabled) return 0f;
                Bounds b = sr.bounds;
                Vector3 bmin = b.min, bmax = b.max;
                // Ce doit être le dessin de ce meuble-là : à peu près sa largeur, posé au même endroit.
                float w = maxX - minX;
                if (bmax.x - bmin.x > 2.2f * w + 0.6f) return 0f;
                if (bmin.y < minY - 0.8f || bmin.y > maxY) return 0f;
                if (bmax.x < minX || bmin.x > maxX) return 0f;
                float rise = bmax.y - maxY;
                return rise > 2.2f ? 0f : MathF.Max(0f, rise); // plus haut qu'un mur : ce n'est pas le dessin de ce meuble
            }
            catch { return 0f; }
        }

        /// <summary>
        /// Dessins du jeu de ce meuble (sur l'objet de la collision, son parent, et leurs enfants posés dessus) : le sol
        /// 3D ne doit plus les montrer à plat, le meuble 3D les porte déjà. Jamais le dessin d'une pièce entière.
        /// </summary>
        /// <param name="children">aussi les dessins enfants (posés sur le meuble) ; faux pour un objet adossé à un mur,
        /// dont la collision appartient au mur : ses enfants seraient tous les objets de la pièce</param>
        /// <param name="into">facultatif : reçoit les dessins trouvés</param>
        /// <returns>vrai si le dessin propre du meuble a été trouvé (il ne sera plus dessiné au sol)</returns>
        private bool CollectPropArt(Collider2D col, List<float> xs, List<float> ys, bool children, List<SpriteRenderer> into = null)
        {
            bool found = false;
            try
            {
                float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
                for (int i = 0; i < xs.Count; i++)
                {
                    minX = MathF.Min(minX, xs[i]); maxX = MathF.Max(maxX, xs[i]);
                    minY = MathF.Min(minY, ys[i]); maxY = MathF.Max(maxY, ys[i]);
                }
                Transform owner = col.transform;
                SpriteRenderer own = col.GetComponent<SpriteRenderer>();
                if (own == null && owner.parent != null)
                {
                    SpriteRenderer up = owner.parent.GetComponent<SpriteRenderer>();
                    if (up != null) { own = up; owner = owner.parent; }
                }
                _lastArtNote = own == null ? "aucun" : own.gameObject.name + ":" + (own.sprite != null ? own.sprite.name : "-");
                if (own != null && IsPropArt(own, minX, minY, maxX, maxY))
                {
                    HideOnGround(own);
                    into?.Add(own);
                    Vector3 sz = own.bounds.size;
                    found = own.enabled && own.gameObject.activeInHierarchy && sz.x > 0.05f && sz.y > 0.05f;
                    _lastArtNote += FormattableString.Invariant($":{sz.x:0.00}x{sz.y:0.00}:{(own.enabled ? "on" : "off")}:{(found ? "pris" : "vide")}");
                }
                else if (own != null) _lastArtNote += ":refusé";
                if (!children) return found;
                foreach (SpriteRenderer r in owner.GetComponentsInChildren<SpriteRenderer>(true))
                    if (r != own && IsPropArt(r, minX, minY, maxX, maxY)) { HideOnGround(r); into?.Add(r); }
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogDebug("Dessin d'un meuble : " + e.Message); }
            return found;
        }

        // ------------------------------------------------------------------ ombres sous les meubles

        /// <summary>
        /// Zone du dessin d'un meuble vu de dessus : son emprise, prolongée vers le haut de sa hauteur dessinée.
        /// Quand ce dessin fait partie de l'image du sol (tables et lits de The Skeld), on ne peut pas le cacher : un morceau
        /// de sol propre pris à côté le recouvre (voir <see cref="CleanFloor"/>), ou à défaut une ombre douce sous le meuble 3D
        /// (sous une vraie table aussi, il fait sombre).
        /// </summary>
        private struct ArtZone
        {
            public float X0, Y0, X1, Y1;  // dessin, avec une marge
            public float Cx, Cy, Rx, Ry;  // emprise au sol (ellipse) : ombre plus dense dessous
            public Collider2D Col;
            public bool InMap;           // dessiné dans l'image de la pièce : visible à plat au sol
            public bool Sure, Round;     // meuble reconnu (sinon : un bloc quelconque, qui n'a droit qu'à du sol propre)
            public float Corner;          // rayon des coins de l'ombre (meuble qui remplit mal son rectangle : table et chaises...)
            public List<float> Xs, Ys;    // emprise au sol, et hauteur dont le dessin la dépasse au nord
            public float Rise;
        }

        private readonly List<ArtZone> _artZones = new List<ArtZone>();
        private string _lastArtNote = "";   // diagnostic : dessin propre trouvé pour le dernier meuble
        private Material _shadowMaterial;
        private const float PatchMargin = 0.12f, PatchFeather = 0.3f, PatchCell = 0.22f;

        /// <param name="fill">part du rectangle englobant couverte par l'emprise du meuble (1 = rectangle plein)</param>
        /// <param name="drawnTop">haut mesuré du dessin (0 : inconnu)</param>
        private void RecordArtZone(Collider2D col, List<float> xs, List<float> ys, float artH, bool inMap, bool sure, bool round, float fill, float drawnTop)
        {
            float minX = float.MaxValue, minY = float.MaxValue, maxX = float.MinValue, maxY = float.MinValue;
            for (int i = 0; i < xs.Count; i++)
            {
                minX = MathF.Min(minX, xs[i]); maxX = MathF.Max(maxX, xs[i]);
                minY = MathF.Min(minY, ys[i]); maxY = MathF.Max(maxY, ys[i]);
            }
            var z = new ArtZone
            {
                X0 = minX - PatchMargin, Y0 = minY - PatchMargin, X1 = maxX + PatchMargin, Y1 = maxY + MathF.Max(0f, artH) + PatchMargin,
                Cx = (minX + maxX) * 0.5f, Cy = (minY + maxY) * 0.5f, Rx = (maxX - minX) * 0.5f + 0.1f, Ry = (maxY - minY) * 0.5f + 0.1f,
                Col = col, InMap = inMap, Sure = sure, Round = round, Xs = xs, Ys = ys, Rise = MathF.Max(MathF.Max(0f, artH), drawnTop - maxY),
            };
            z.Corner = round ? 0f : M.Clamp01((1f - fill) * 2f) * 0.5f * MathF.Min(z.X1 - z.X0, z.Y1 - z.Y0);
            _artZones.Add(z);
        }

        private System.Threading.Tasks.Task<CleanFloor.Patch[]> _patchTask;
        private System.Diagnostics.Stopwatch _patchWatch;

        /// <summary>
        /// Efface du sol le dessin des meubles qui font partie de l'image d'une pièce. La recherche de sol propre tourne en
        /// arrière-plan : le résultat arrive une fraction de seconde après la carte (voir <see cref="FinishPatches"/>).
        /// </summary>
        private void BuildGroundPatches()
        {
            _patchTask = null;
            _patchWatch = System.Diagnostics.Stopwatch.StartNew();
            if (!ModConfig.GroundWithoutProps.Value || !_artZones.Exists(z => z.InMap)) return;
            if (_map == null || _plan == null || _terrain.Active)
            {
                PatchGround(null);
                return;
            }
            MapPhoto map = _map;
            WalkGrid plan = _plan;
            ArtZone[] zones = _artZones.ToArray();
            float reach = Platform.IsMobile ? 4f : 7f;
            _patchTask = System.Threading.Tasks.Task.Run(() => FindCleanFloor(map, plan, zones, reach));
        }

        /// <summary>Pose les morceaux de sol quand leur recherche est finie.</summary>
        private void FinishPatches()
        {
            if (_patchTask == null || !_patchTask.IsCompleted) return;
            System.Threading.Tasks.Task<CleanFloor.Patch[]> done = _patchTask;
            _patchTask = null;
            if (_root == null) return;
            if (done.IsFaulted) Safe.Report("Sol propre sous les meubles", done.Exception.GetBaseException());
            Safe.Run("Sol propre sous les meubles", () => PatchGround(done.IsFaulted ? null : done.Result));
        }

        private void PatchGround(CleanFloor.Patch[] found)
        {
            int cleaned = 0, shadows = 0, layer = _root.layer, first = _meshes.Count;
            for (int i = 0; i < _artZones.Count; i++)
            {
                ArtZone z = _artZones[i];
                if (!z.InMap) continue;
                CleanFloor.Patch p = found?[i];
                bool clean = p != null && BuildCleanPatch(z, p, layer);
                if (clean)
                {
                    cleaned++;
                    if (p.Standing != null) BuildCutout(z, p.Standing, layer);
                }
                else if (z.Sure && BuildShadowPatch(z, layer)) shadows++;
                if (ModConfig.DumpGeometry.Value)
                    AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant(
                        $"OMBRE|{z.Cx:0.00},{z.Cy:0.00}|{z.X1 - z.X0:0.00}x{z.Y1 - z.Y0:0.00}|{(z.Round ? "ronde" : "droite")}|coins={z.Corner:0.00}|") +
                        (clean ? FormattableString.Invariant($"sol propre : {p.Pieces} morceaux, écart {p.Cost:0.0}{(p.Standing != null ? $", découpe de {p.Standing.Tris.Count / 3} triangles" : "")}") : z.Sure ? "ombre" : "laissé"));
            }
            for (int i = first; i < _meshes.Count; i++) _meshes[i].Go.SetActive(_rendered && _meshes[i].Visible);
            _lightDirty = true;
            if (cleaned + shadows > 0)
                AmongUs3DPlugin.Logger.LogInfo($"Meubles dessinés dans l'image des pièces : {cleaned} effacés du sol, {shadows} cachés sous une ombre, " +
                                               $"{_cutouts.Count} découpes dressées ({_patchWatch.ElapsedMilliseconds} ms après la carte)");
        }

        /// <summary>Cherche du sol propre pour chaque dessin resté dans l'image de la pièce (calculs répartis sur les cœurs du processeur).</summary>
        private static CleanFloor.Patch[] FindCleanFloor(MapPhoto map, WalkGrid plan, ArtZone[] zones, float reach)
        {
            const float margin = 0.07f; // le trait noir du dessin déborde un peu de l'emprise
            static bool On(in ArtZone z, float x, float y) =>
                z.InMap && x > z.X0 - 0.3f && x < z.X1 + 0.3f && y > z.Y0 - 0.3f && y < z.Y1 + 0.3f + z.Rise && CleanFloor.Swept(z.Xs, z.Ys, z.Rise, margin, x, y);
            var finder = new CleanFloor(map, plan, (x, y) =>
            {
                foreach (ArtZone z in zones) if (On(z, x, y)) return true;
                return false;
            });
            var found = new CleanFloor.Patch[zones.Length];
            System.Threading.Tasks.Parallel.For(0, zones.Length, i =>
            {
                ArtZone z = zones[i];
                if (!z.InMap) return;
                float north = z.Cy + z.Ry + z.Rise;
                CleanFloor.Patch p = finder.Find(z.X0, z.Y0, z.X1, MathF.Max(z.Y1, north), (x, y) => On(z, x, y), reach);
                if (p != null && !z.Sure && p.Cost > 0.5f * CleanFloor.Tolerance) p = null; // bloc quelconque : seulement si le sol se raccorde vraiment bien
                if (p != null) p.Standing = finder.CutOut(p, (x, y) => On(z, x, y), z.Cy + z.Ry - 0.1f, north - 0.1f);
                found[i] = p;
            });
            return found;
        }

        // ------------------------------------------------------------------ découpes debout

        /// <summary>Morceau de dessin dressé, qui se tourne vers la caméra (une plante est ronde : elle a la même allure de partout).</summary>
        private struct Cutout { public GameObject Base, Art; }

        private readonly List<Cutout> _cutouts = new List<Cutout>();
        private float _cutoutYaw = float.NaN;

        private void BuildCutout(in ArtZone z, CleanFloor.Shape shape, int layer)
        {
            // Le dessin d'un point à la hauteur h au bord nord de l'emprise est à h plus au nord : la découpe part du dessus du volume.
            float foot = z.Cy + z.Ry - 0.1f, limit = M.Clamp(ModConfig.WallHeight.Value, 0.3f, 10f) - 0.05f, top = 0f;
            foreach (float y in shape.Y) top = MathF.Max(top, y - foot);
            float k = top > limit ? limit / top : 1f; // plus haute que les murs : réduite
            _bt.Clear();
            _b.Clear();
            for (int i = 0; i < shape.X.Count; i++)
            {
                float up = MathF.Max(0.01f, (shape.Y[i] - foot) * k);
                _bt.Vertex(shape.X[i], 0f, -up, 1f, shape.X[i], shape.Y[i]);
                _b.Vertex(shape.X[i], 0f, -up, 1f, shape.X[i], shape.Y[i]);
            }
            _bt.Tris.AddRange(shape.Tris);
            _b.Tris.AddRange(shape.Tris);
            WallMesh solid = Commit(_b, z.Col, U.Col(0.05f, 0.06f, 0.08f), layer, false, "AU3D_DecoupeFond", false);
            WallMesh art = solid != null ? Commit(_bt, z.Col, U.Col(1f, 1f, 1f), layer, false, "AU3D_Decoupe", true) : null;
            if (art == null) return;
            Pivot(solid, z.Cx, z.Cy, 0f, _b);
            Pivot(art, z.Cx, z.Cy, -0.005f, _bt); // à peine devant son fond
            LightProp(art);
            _cutouts.Add(new Cutout { Base = solid.Go, Art = art.Go });
            _cutoutYaw = float.NaN;
        }

        /// <summary>Place un maillage autour d'un axe vertical en (x, y) : tourner l'objet le fait tourner autour de cet axe.</summary>
        private static void Pivot(WallMesh m, float x, float y, float front, Builder b)
        {
            var v = new Vector3[m.VertexCount];
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = U.V3(b.X[i] - x, front, b.Z[i]);
                m.Y[i] = y; // pour la lumière
            }
            m.MinY = m.MaxY = y;
            m.Mesh.vertices = v;
            m.Mesh.RecalculateBounds();
            m.Go.transform.localPosition = U.V3(x, y, 0f);
        }

        /// <summary>Tourne les découpes vers la caméra.</summary>
        /// <param name="yaw">direction du regard (0 = nord)</param>
        public void FaceCutouts(float yaw)
        {
            if (_cutouts.Count == 0 || !_rendered || MathF.Abs(yaw - _cutoutYaw) < 0.2f) return;
            _cutoutYaw = yaw;
            Quaternion q = U.RotationZ(-yaw);
            try
            {
                foreach (Cutout c in _cutouts)
                {
                    if (U.Alive(c.Base)) c.Base.transform.localRotation = q;
                    if (U.Alive(c.Art)) c.Art.transform.localRotation = q;
                }
            }
            catch (Exception e) { _cutouts.Clear(); Safe.Report("Découpes dressées", e); }
        }

        /// <summary>Recouvre le dessin d'un meuble par du sol pris à côté, fondu sur ses bords.</summary>
        private bool BuildCleanPatch(in ArtZone z, CleanFloor.Patch p, int layer)
        {
            _bt.Clear();
            var alpha = new List<byte>();
            var corners = new Dictionary<(int Corner, float Dx, float Dy), int>(); // coins partagés entre cases d'un même morceau
            for (int j = 0; j < p.H; j++)
            for (int i = 0; i < p.W; i++)
            {
                int k = j * p.W + i;
                if (float.IsNaN(p.Dx[k])) continue;
                _bt.Quad(Corner(i, j, k), Corner(i, j + 1, k), Corner(i + 1, j, k), Corner(i + 1, j + 1, k));
            }
            if (alpha.Count == 0) return false;
            WallMesh wm = Commit(_bt, z.Col, U.Col(1f, 1f, 1f), layer, false, "AU3D_SolPropre", true, true);
            if (wm == null) return false;
            wm.A = alpha.ToArray();
            try { wm.Go.GetComponent<MeshRenderer>().sortingOrder = PatchOrder; }
            catch { /* ordre par défaut */ }
            return true;

            int Corner(int i, int j, int k)
            {
                var key = (j * (p.W + 1) + i, p.Dx[k], p.Dy[k]);
                if (corners.TryGetValue(key, out int v)) return v;
                float x = p.X0 + i * CleanFloor.Cell, y = p.Y0 + j * CleanFloor.Cell;
                v = _bt.Vertex(x, y, -0.002f, 1f, x + p.Dx[k], y + p.Dy[k]);
                alpha.Add(On(i - 1, j - 1) || On(i, j - 1) || On(i - 1, j) || On(i, j) ? (byte)255 : (byte)0); // plein sur le dessin, transparent au bord du fondu
                return corners[key] = v;
            }
            bool On(int i, int j) => i >= 0 && j >= 0 && i < p.W && j < p.H && p.Core[j * p.W + i];
        }

        /// <summary>
        /// Opacité de l'ombre en (x, y) : pleine sur le dessin du meuble (ovale pour un meuble rond, rectangle aux coins
        /// plus ou moins arrondis sinon), fondue jusqu'à 0 sur un bord de <see cref="PatchFeather"/>.
        /// </summary>
        private static float ShadowCover(in ArtZone z, float x, float y)
        {
            if (z.Round)
            {
                float cx = (z.X0 + z.X1) * 0.5f, cy = (z.Y0 + z.Y1) * 0.5f, rx = (z.X1 - z.X0) * 0.5f, ry = (z.Y1 - z.Y0) * 0.5f;
                float ex = (x - cx) / rx, ey = (y - cy) / ry, d = MathF.Sqrt(ex * ex + ey * ey);
                return d <= 1f ? 1f : M.Clamp01(1f - (d - 1f) * MathF.Min(rx, ry) / PatchFeather);
            }
            // distance (signée) à un rectangle aux coins arrondis
            float hx = (z.X1 - z.X0) * 0.5f, hy = (z.Y1 - z.Y0) * 0.5f, r = MathF.Min(z.Corner, MathF.Min(hx, hy));
            float qx = MathF.Abs(x - (z.X0 + z.X1) * 0.5f) - (hx - r), qy = MathF.Abs(y - (z.Y0 + z.Y1) * 0.5f) - (hy - r);
            float ox = MathF.Max(qx, 0f), oy = MathF.Max(qy, 0f);
            float out_ = MathF.Sqrt(ox * ox + oy * oy) + MathF.Min(MathF.Max(qx, qy), 0f) - r;
            return out_ <= 0f ? 1f : M.Clamp01(1f - out_ / PatchFeather);
        }

        /// <summary>Ombre douce et sombre posée juste au-dessus du sol, assez opaque pour masquer le dessin à plat du meuble.</summary>
        private bool BuildShadowPatch(in ArtZone z, int layer)
        {
            if (_shadowMaterial == null)
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh == null) return false;
                _shadowMaterial = new Material(sh) { name = "AU3D_OmbreMeuble" };
            }
            float x0 = z.X0 - PatchFeather, x1 = z.X1 + PatchFeather, y0 = z.Y0 - PatchFeather, y1 = z.Y1 + PatchFeather;
            int nx = Math.Max(2, (int)MathF.Ceiling((x1 - x0) / PatchCell)), ny = Math.Max(2, (int)MathF.Ceiling((y1 - y0) / PatchCell));
            _b.Clear();
            var alpha = new List<byte>();
            for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = x0 + (x1 - x0) * i / nx, y = y0 + (y1 - y0) * j / ny;
                float ex = (x - z.Cx) / z.Rx, ey = (y - z.Cy) / z.Ry;
                float under = M.Clamp01(1.3f - MathF.Sqrt(ex * ex + ey * ey)); // plus noir sous le meuble
                _b.Vertex(x, y, -0.004f, 1f, x, y);
                alpha.Add(U.ToByte(ShadowCover(z, x, y) * (0.80f + 0.14f * under)));
            }
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * (nx + 1) + i;
                _b.Tris.Add(k); _b.Tris.Add(k + nx + 1); _b.Tris.Add(k + 1);
                _b.Tris.Add(k + 1); _b.Tris.Add(k + nx + 1); _b.Tris.Add(k + nx + 2);
            }
            WallMesh wm = Commit(_b, z.Col, U.Col(0.07f, 0.075f, 0.09f), layer, false, "AU3D_OmbreSousMeuble", false);
            if (wm == null) return false;
            wm.A = alpha.ToArray();
            try
            {
                MeshRenderer r = wm.Go.GetComponent<MeshRenderer>();
                r.sharedMaterial = _shadowMaterial;
                r.sortingOrder = -29900;
            }
            catch { /* ordre par défaut */ }
            return true;
        }

        /// <summary>Ce dessin est-il celui d'un meuble de cette emprise (pas une pièce, pas un objet voisin) ?</summary>
        private static bool IsPropArt(SpriteRenderer r, float minX, float minY, float maxX, float maxY)
        {
            if (r == null || r.sprite == null) return false;
            // L'ombre dessinée sous un meuble reste au sol (elle pose le meuble 3D), une bouche d'aération aussi.
            string n = r.gameObject.name ?? "";
            if (n.IndexOf("shadow", StringComparison.OrdinalIgnoreCase) >= 0 || n.IndexOf("ombre", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            if (r.GetComponentInParent<Vent>() != null) return false;
            Bounds b = r.bounds;
            Vector3 bmin = b.min, bmax = b.max;
            float w = maxX - minX, d = maxY - minY;
            if (bmax.x - bmin.x > 1.8f * w + 0.6f) return false;         // bien plus large : une pièce, un décor
            if (bmax.y - bmin.y > d + 2.6f) return false;                  // bien plus haut qu'un meuble dessiné en perspective
            if (bmax.x < minX - 0.1f || bmin.x > maxX + 0.1f) return false; // pas au-dessus de l'emprise
            if (bmin.y < minY - 0.8f || bmin.y > maxY + 0.1f) return false; // le bas du dessin est sur l'emprise
            return true;
        }

        /// <summary>Copie une forme dans les listes de travail (« haut » = -Z) ; le dessin de chaque sommet est celui de sa peau.</summary>
        private static void Load(Builder b, ShapeMesh m, bool colors)
        {
            b.Clear();
            bool art = m.HasArt;
            for (int i = 0; i < m.VertexCount; i++)
            {
                float z = m.Z[i];
                b.Vertex(m.X[i], m.Y[i], -z, PropShape.Shade(m.Nx[i], m.Ny[i], m.Nz[i], z), art ? m.ArtX[i] : m.X[i], art ? m.ArtY[i] : m.Y[i] + z);
                if (colors) b.Rgb.Add(m.Rgba[i] >> 8);
            }
            b.Tris.AddRange(m.Tris);
        }

        /// <summary>
        /// Portes dont le passage va du nord au sud (toutes sortes : portes de sabotage, de décontamination...) :
        /// le jeu dessine leur battant à plat entre la collision et le mur "vision". On le redresse à l'entrée,
        /// sur un panneau plein, visible seulement quand la porte est fermée.
        /// </summary>
        private int BuildDoorPanels(MonoBehaviour mapRoot, float wallH, Color doorColor, int layer)
        {
            int count = 0;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var polys = new List<Poly>();
            SomeKindaDoor[] doors;
            try { doors = mapRoot.GetComponentsInChildren<SomeKindaDoor>(true); }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogDebug("Portes : " + e.Message); return 0; }
            foreach (SomeKindaDoor door in doors)
            {
                if (door == null) continue;
                Collider2D box = Game.DoorCollider(door, out Collider2D shadow);
                if (box == null) continue;
                CollectDoorArt(door);
                polys.Clear();
                Extract(box, polys);
                if (polys.Count == 0) continue;
                Bounds2(polys[0], out float minX, out float minY, out float maxX, out float maxY);
                float top = maxY + 0.1f;
                if (shadow != null)
                {
                    polys.Clear();
                    Extract(shadow, polys);
                    if (polys.Count > 0)
                    {
                        Bounds2(polys[0], out _, out _, out _, out float shadowTop);
                        if (shadowTop > minY + 0.3f) top = shadowTop;
                    }
                }
                bool across = maxX - minX >= 1.2f * (maxY - minY); // barre un passage nord-sud
                if (ModConfig.DumpGeometry.Value)
                    AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant(
                        $"DOOR|{door.GetIl2CppType().Name}|{door.name}|{(across ? "travers" : "long")}|{minX:0.###},{minY:0.###},{maxX:0.###},{maxY:0.###}|haut={top:0.###}|trigger={box.isTrigger} actif={box.enabled}"));
                float d = M.Clamp(top - minY, 0.4f, MathF.Min(wallH, 2.2f)), open = MathF.Max(d, 1.2f), cx = 0.5f * (minX + maxX), cy = 0.5f * (minY + maxY);
                _doorFrames.Add(across ? new DoorFrame { X0 = minX, Y0 = cy, X1 = maxX, Y1 = cy, Thick = maxY - minY, Open = open, Col = box, Drawn = true }
                                       : new DoorFrame { X0 = cx, Y0 = minY, X1 = cx, Y1 = maxY, Thick = maxX - minX, Open = 1.45f, Col = box });
                if (!across) continue; // passage est-ouest : le battant est vu par la tranche (voir BuildDoorFrames)

                _b.Clear();
                foreach (float y in new[] { minY, maxY })
                    WallGeometry.AddStrips(new[] { minX, maxX }, new[] { y, y }, false, wallH, 0.5f, 0.62f, _meshes.Count,
                                           _b.X, _b.Y, _b.Z, _b.Shade, _b.Tris, null);
                if (Commit(_b, box, doorColor, layer, true, "AU3D_PorteSupport", false) == null) continue;

                _bt.Clear();
                int pieces = Math.Max(1, (int)MathF.Ceiling((maxX - minX) / 0.5f));
                for (int k = 0; k < pieces; k++)
                {
                    float x0 = minX + (maxX - minX) * k / pieces, x1 = minX + (maxX - minX) * (k + 1) / pieces;
                    for (int side = 0; side < 2; side++) // de face, et le même dessin vu de derrière
                    {
                        float y = side == 0 ? minY - SkinOffset : maxY + SkinOffset;
                        int b0 = _bt.Vertex(x0, y, 0f, 1f, x0, minY);
                        int t0 = _bt.Vertex(x0, y, -open, 1f, x0, minY + d);
                        int b1 = _bt.Vertex(x1, y, 0f, 1f, x1, minY);
                        int t1 = _bt.Vertex(x1, y, -open, 1f, x1, minY + d);
                        _bt.Quad(b0, t0, b1, t1);
                    }
                }
                Commit(_bt, box, U.Col(1f, 1f, 1f), layer, true, "AU3D_PorteDessin", true);
                count++;
            }
            return count;
        }

        /// <summary>Dessins d'une porte (battant, ouvert ou fermé) : montrés par le panneau 3D, pas à plat sur le sol.</summary>
        private void CollectDoorArt(SomeKindaDoor door)
        {
            try
            {
                foreach (SpriteRenderer r in door.GetComponentsInChildren<SpriteRenderer>(true))
                {
                    if (r == null || r.sprite == null) continue;
                    Vector3 size = r.bounds.size;
                    if (size.x > 4f || size.y > 4f) continue; // pas un morceau de décor entier
                    HideOnGround(r);
                }
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogDebug("Dessin d'une porte : " + e.Message); }
        }

        /// <summary>Relief de la carte, déduit des collisions et des échelles (voir <see cref="Terrain"/>). Plat hors de The Fungle.</summary>
        private static Terrain BuildTerrain(MonoBehaviour mapRoot, List<Collider2D> colliders, int obstacleMask, MapKind kind)
        {
            if (!ModConfig.Relief.Value || kind != MapKind.Fungle || obstacleMask == 0) return Terrain.Flat;
            try
            {
                var barriers = new List<WallSeg>();
                var polys = new List<Poly>();
                foreach (Collider2D c in colliders)
                {
                    if ((obstacleMask & (1 << c.gameObject.layer)) == 0) continue;
                    if (c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy || Game.IsDoor(c)) continue;
                    polys.Clear();
                    Extract(c, polys);
                    foreach (Poly p in polys)
                    {
                        int n = p.X.Length, count = p.Closed ? n : n - 1;
                        for (int s = 0; s < count; s++)
                            barriers.Add(new WallSeg { ax = p.X[s], ay = p.Y[s], bx = p.X[(s + 1) % n], by = p.Y[(s + 1) % n] });
                    }
                }
                var ladders = new List<WallSeg>();
                foreach (Ladder l in mapRoot.GetComponentsInChildren<Ladder>(true))
                {
                    if (l == null || l.IsTop) continue;
                    Ladder top = l.Destination;
                    if (top == null) continue;
                    Vector3 a = l.transform.position, b = top.transform.position;
                    ladders.Add(new WallSeg { ax = a.x, ay = a.y, bx = b.x, by = b.y });
                }
                Terrain t = Terrain.Build(barriers, ladders);
                AmongUs3DPlugin.Logger.LogInfo("Relief : " + t.Summary);
                return t;
            }
            catch (Exception e)
            {
                AmongUs3DPlugin.Logger.LogWarning("Relief indisponible (carte plate) : " + e.Message);
                return Terrain.Flat;
            }
        }

        /// <summary>Diagnostic : échelles et tyrolienne, qui relient deux niveaux de la carte.</summary>
        private static void DumpLinks(MonoBehaviour mapRoot)
        {
            try
            {
                foreach (Ladder l in mapRoot.GetComponentsInChildren<Ladder>(true))
                {
                    if (l == null) continue;
                    Vector3 p = l.transform.position;
                    Ladder d = l.Destination;
                    Vector3 q = d != null ? d.transform.position : p;
                    AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant(
                        $"LADDER|{l.name}|haut={l.IsTop}|{p.x:0.##},{p.y:0.##}|vers {q.x:0.##},{q.y:0.##}"));
                }
                foreach (ZiplineBehaviour z in mapRoot.GetComponentsInChildren<ZiplineBehaviour>(true))
                {
                    if (z == null) continue;
                    Vector3 a = z.landingPositionTop.position, b = z.landingPositionBottom.position;
                    Vector3 c = z.handleTop.position, d = z.handleBottom.position;
                    AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant(
                        $"ZIPLINE|haut {a.x:0.##},{a.y:0.##}|bas {b.x:0.##},{b.y:0.##}|poignées {c.x:0.##},{c.y:0.##} et {d.x:0.##},{d.y:0.##}"));
                }
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogInfo("LADDER|erreur|" + e.Message); }
        }

        private static void Bounds2(Poly p, out float minX, out float minY, out float maxX, out float maxY)
        {
            minX = minY = float.MaxValue; maxX = maxY = float.MinValue;
            for (int i = 0; i < p.X.Length; i++)
            {
                minX = MathF.Min(minX, p.X[i]); maxX = MathF.Max(maxX, p.X[i]);
                minY = MathF.Min(minY, p.Y[i]); maxY = MathF.Max(maxY, p.Y[i]);
            }
        }

        /// <summary>Diagnostic (réglage ExporterLaGeometrie) : le classement final de chaque morceau de collision physique.</summary>
        private static void DumpPieces(List<Solid> solids)
        {
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            foreach (Solid s in solids)
            {
                sb.Clear();
                sb.Append("PIECE|").Append(NameOf(s)).Append('|').Append(s.ShortLayer ? 'S' : '-').Append(s.Furniture ? 'F' : '-').Append('|');
                foreach (Edge e in s.Edges)
                    for (int k = 0; k < e.Kind.Length; k++)
                    {
                        PieceEnds(e, k, out float x0, out float y0, out float x1, out float y1);
                        sb.Append(x0.ToString("0.##", inv)).Append(',').Append(y0.ToString("0.##", inv)).Append(',')
                          .Append(x1.ToString("0.##", inv)).Append(',').Append(y1.ToString("0.##", inv)).Append(',').Append(e.Kind[k]);
                        if (e.Kind[k] == Face) sb.Append(':').Append(e.D[k].ToString("0.##", inv));
                        sb.Append(' ');
                    }
                AmongUs3DPlugin.Logger.LogInfo(sb.ToString());
                if (s.BumpX == null) continue;
                for (int b = 0; b < s.BumpX.Count; b++)
                {
                    sb.Clear();
                    sb.Append("BUMP|").Append(NameOf(s)).Append('|');
                    for (int i = 0; i < s.BumpX[b].Count; i++)
                        sb.Append(s.BumpX[b][i].ToString("0.##", inv)).Append(',').Append(s.BumpY[b][i].ToString("0.##", inv)).Append(' ');
                    AmongUs3DPlugin.Logger.LogInfo(sb.ToString());
                }
            }
        }

        private string PropSummary()
        {
            if (_propCounts.Count == 0) return "";
            var sb = new System.Text.StringBuilder(" (3D :");
            foreach (KeyValuePair<PropKind, int> kv in _propCounts) sb.Append(' ').Append(kv.Value).Append(' ').Append(kv.Key);
            return sb.Append(')').ToString();
        }
    }
}
