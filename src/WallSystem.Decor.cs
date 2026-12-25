using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Habillage des salles. Réglage MursHabilles : chaque mur devient une cloison en relief (plinthe, panneaux, rail, lames et
    /// corniche) aux couleurs de la façade dessinée la plus proche. Réglage LumiereDesSalles : des lampes au plafond, la lumière
    /// qu'elles donnent aux murs et aux meubles, et des ombres douces sur le sol (voir <see cref="RoomLight"/>).
    /// </summary>
    internal sealed partial class WallSystem
    {
        /// <summary>Morceau de mur droit, à habiller des côtés où l'on marche.</summary>
        private struct WallLine
        {
            public float Ax, Ay, Bx, By;
            public float Da, Db;         // hauteur du dessin du jeu redressé sur ce mur, à chaque bout (0 : mur sans dessin)
            public Collider2D Col;
        }

        /// <summary>Façade dessinée par le jeu : ses couleurs servent aux autres murs de la salle, qui n'ont pas de dessin.</summary>
        private struct Facade
        {
            public float X, Y, D;              // devant son milieu ; hauteur du dessin
            public uint Main, Upper;
            public int Length;                 // nombre de morceaux de mur
        }

        /// <summary>Habillage d'une salle : ce qui domine parmi ses façades dessinées.</summary>
        private sealed class RoomStyle { public uint Main, Upper; public float Rail; }

        /// <summary>Porte de la carte : le passage qu'elle barre et la hauteur de l'ouverture.</summary>
        private struct DoorFrame
        {
            public float X0, Y0, X1, Y1, Thick, Open;
            public Collider2D Col;
            public bool Drawn;                 // passage nord-sud : le jeu dessine la porte de face
            public float Half => 0.5f * MathF.Max(0.26f, Thick + 0.08f); // demi-épaisseur du dessus de la porte
        }

        /// <summary>Suite de morceaux de mur habillés du même côté : les panneaux y courent sans coupure.</summary>
        private sealed class DressRun
        {
            public Collider2D Col;
            public float Side;           // +1 : à gauche en allant du début à la fin
            public bool Face;
            public RoomStyle Style;
            public bool Joint;           // commence là où la salle voisine finit : un pilier cache le changement de couleurs
            public readonly List<float> X = new List<float>(), Y = new List<float>(), D = new List<float>();
            public readonly List<RoomStyle> Styles = new List<RoomStyle>(); // de chaque morceau, avant découpage par salle
        }

        // ce que la construction de la carte laisse pour l'habillage
        private List<Solid> _solids;
        private List<WallSeg> _physical;
        private float _defaultFace;
        private readonly List<WallLine> _lines = new List<WallLine>(), _joins = new List<WallLine>();
        private readonly List<(List<float> X, List<float> Y, float H)> _obstacles = new List<(List<float>, List<float>, float)>();
        private readonly List<(List<(float X, float Y)> Zone, float Margin, HashSet<string> Colliders, HashSet<string> Pieces)> _removed =
            new List<(List<(float X, float Y)>, float, HashSet<string>, HashSet<string>)>();
        private readonly List<WallMesh> _propMeshes = new List<WallMesh>(), _faceMeshes = new List<WallMesh>();
        private readonly List<DoorFrame> _doorFrames = new List<DoorFrame>();
        private readonly List<WallMesh> _lowMeshes = new List<WallMesh>(); // murets : aux couleurs de leur salle
        private int[] _rooms;            // case du plan -> numéro de sa salle
        private RoomStyle[] _styles;     // salle -> son habillage
        private bool _framed;                                      // les portes ont leur linteau : la caméra passe dessous
        private readonly List<UnityEngine.Object> _decorAssets = new List<UnityEngine.Object>();
        private WalkGrid _plan;
        private RoomLight _light;
        private Task _lightTask;
        private GameObject _lightGo, _lampGo;
        private Material _wallSkin, _wallBase, _doorSkin;
        private uint _defaultTint = 0x707F94;

        /// <summary>Vrai si la carte a un plafond (cartes d'intérieur, ou réglage Plafond).</summary>
        public bool Roofed { get; private set; }
        /// <summary>Lampes et lumière des salles ; null si le réglage est coupé ou le plan de la carte illisible.</summary>
        public RoomLight Light => _light;
        /// <summary>Plan de la carte (où l'on marche, meubles, murs) ; null s'il n'a pas pu être lu.</summary>
        public WalkGrid Plan => _plan;

        /// <summary>Numéro de la salle en (x, y) : -1 dans un mur (banc d'essai).</summary>
        public int RoomNumber(float x, float y)
        {
            if (_rooms == null) return -1;
            int i = _plan.Col(x), j = _plan.Row(y);
            return _plan.Inside(i, j) ? _rooms[j * _plan.W + i] : -1;
        }

        /// <summary>Murs droits qui seront habillés (banc d'essai).</summary>
        public IEnumerable<(float Ax, float Ay, float Bx, float By, bool Face)> Lines
        {
            get { foreach (WallLine l in _lines) yield return (l.Ax, l.Ay, l.Bx, l.By, l.Da > 0f); }
        }

        /// <summary>Dessus des portes habillées : la ligne au sol qu'ils surmontent, leur hauteur et leur demi-épaisseur (banc d'essai).</summary>
        public IEnumerable<(float X0, float Y0, float X1, float Y1, float Open, float Half)> Lintels
        {
            get { if (_framed) foreach (DoorFrame d in _doorFrames) yield return (d.X0, d.Y0, d.X1, d.Y1, d.Open, d.Half); }
        }

        // hauteurs et reliefs de l'habillage
        private const float Plinth = 0.10f, PlinthOut = 0.05f, RailLow = 0.035f, RailHigh = 0.055f, RailOut = 0.045f, Cornice = 0.17f, CorniceOut = 0.07f,
                            Flat = 0.012f, Bevel = 0.022f, PanelWidth = 1.1f, SlatHeight = 0.52f;
        // les trois parties de l'image cloison.jpg (voir cartes3d/commun/cloison.py)
        private const float PanelV0 = 0.0005f, PanelV1 = 0.4995f, SlatV0 = 0.5005f, SlatV1 = 0.7495f, MetalV0 = 0.80f, MetalV1 = 0.95f;

        private static bool WantsRoof(MapKind kind)
        {
            switch (ModConfig.Ceiling.Value)
            {
                case ToggleMode.Always: return true;
                case ToggleMode.Never: return false;
                default: return kind != MapKind.Polus && kind != MapKind.Fungle;
            }
        }

        private T KeepDecor<T>(T o) where T : UnityEngine.Object { _decorAssets.Add(o); return o; }

        /// <summary>Retient un maillage de meuble : il recevra la lumière de l'endroit où il est.</summary>
        private WallMesh Furnish(WallMesh m)
        {
            if (m != null) _propMeshes.Add(m);
            return m;
        }

        /// <summary>Murs droits pleine hauteur de la carte, avec la hauteur du dessin du jeu redressé dessus.</summary>
        private void RecordLines(List<Solid> solids)
        {
            _lines.Clear();
            for (int i = 0; i < _segments.Count; i++)
            {
                WallSeg s = _segments[i];
                WallMesh m = _meshes[s.owner];
                if (m.Scan) _lines.Add(new WallLine { Ax = s.ax, Ay = s.ay, Bx = s.bx, By = s.by, Col = m.Col });
            }
            foreach (Solid s in solids)
            {
                if (s.Furniture) continue;
                foreach (Edge e in s.Edges)
                {
                    int n = e.Kind.Length;
                    for (int k = 0; k < n; k++)
                    {
                        if (e.Kind[k] != Face && e.Kind[k] != Tall) continue;
                        PieceEnds(e, k, out float x0, out float y0, out float x1, out float y1);
                        var l = new WallLine { Ax = x0, Ay = y0, Bx = x1, By = y1, Col = s.Col };
                        if (e.Kind[k] == Face)
                        {
                            l.Da = k > 0 && e.Kind[k - 1] == Face ? 0.5f * (e.D[k - 1] + e.D[k]) : e.D[k];
                            l.Db = k < n - 1 && e.Kind[k + 1] == Face ? 0.5f * (e.D[k] + e.D[k + 1]) : e.D[k];
                        }
                        _lines.Add(l);
                    }
                }
            }
            _lines.AddRange(_joins);
        }

        /// <summary>Vrai si ce mur a été retiré à cet endroit par une correction de la carte (voir RemoveInZone).</summary>
        private bool WasRemoved(string collider, float x, float y)
        {
            foreach ((List<(float X, float Y)> zone, float margin, HashSet<string> colliders, HashSet<string> pieces) in _removed)
                if (colliders.Contains(collider) && (pieces.Count == 0 || pieces.Contains("AU3D_Mur") || pieces.Contains("AU3D_Wall")) && NearZone(x, y, zone, margin))
                    return true;
            return false;
        }

        /// <summary>
        /// Éclaire et habille les salles, une fois les murs, les meubles et les corrections de la carte en place.
        /// </summary>
        /// <param name="custom">carte remplacée par un modèle fait dans Blender : ses murs ne sont pas les nôtres</param>
        private string DressRooms(bool custom, float wallH, Color wallColor, int layer)
        {
            List<Solid> solids = _solids;
            List<WallSeg> physical = _physical;
            _solids = null; _physical = null;
            _defaultTint = ToRgb(wallColor);
            if (_terrain.Active || physical == null || physical.Count == 0) return "";
            var watch = System.Diagnostics.Stopwatch.StartNew();
            _plan = WalkGrid.Build(physical, 0.1f, wallH);
            if (_plan == null) return "";
            float open = _plan.OpenShare;
            if (open < 0.03f || open > 0.95f)
            {
                AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant($"Plan de la carte illisible (praticable : {100f * open:0} %) : murs lisses et lumière uniforme."));
                _plan = null;
                return "";
            }
            foreach ((List<(float X, float Y)> zone, float _, HashSet<string> _, HashSet<string> _) in _removed)
            {
                float zx0 = float.MaxValue, zy0 = float.MaxValue, zx1 = float.MinValue, zy1 = float.MinValue;
                foreach ((float x, float y) in zone) { zx0 = MathF.Min(zx0, x); zx1 = MathF.Max(zx1, x); zy0 = MathF.Min(zy0, y); zy1 = MathF.Max(zy1, y); }
                _plan.Lower(zx0, zy0, zx1, zy1, (x, y) => NearZone(x, y, zone, 0f), 0.3f);
            }
            foreach ((List<float> x, List<float> y, float h) in _obstacles) _plan.AddObstacle(x, y, h);
            RecordLines(solids);
            var tall = new List<WallSeg>(_lines.Count);
            foreach (WallLine l in _lines) tall.Add(new WallSeg { ax = l.Ax, ay = l.Ay, bx = l.Bx, by = l.By });
            _plan.FillPockets(tall, 2.5f, 0.25f);
            if (ModConfig.RoomLights.Value) _light = new RoomLight(_plan, wallH - 0.05f, Roofed);

            int runs = 0;
            if (Roofed && !custom && ModConfig.DressedWalls.Value && LoadWallSkin())
            {
                FindStyles(tall);
                List<DressRun> list = FindRuns();
                var builders = new Dictionary<IntPtr, (Collider2D Col, Builder B)>();
                foreach (DressRun r in list)
                {
                    IntPtr key = r.Col.Pointer;
                    if (!builders.TryGetValue(key, out (Collider2D Col, Builder B) at)) builders[key] = at = (r.Col, new Builder());
                    Dress(r, wallH, at.B);
                    runs++;
                }
                foreach ((Collider2D col, Builder b) in builders.Values) CommitSkinned(b, col, layer, "AU3D_Cloison", _wallSkin);
                BuildDoorFrames(wallH, layer);
                PaintLowWalls();
            }
            if (_light != null)
            {
                BuildLamps(wallH, layer);
                LightFurniture();
                RoomLight light = _light;
                float ppu = Platform.IsMobile ? 8f : 14f;
                _lightTask = Task.Run(() => light.BakeFloor(ppu, Platform.IsMobile ? 400000 : 1500000));
            }
            return FormattableString.Invariant($", {runs} pans de mur habillés, {_light?.Lamps.Count ?? 0} lampes ({watch.ElapsedMilliseconds} ms)");
        }

        private bool LoadWallSkin()
        {
            if (_wallSkin != null) return true;
            try
            {
                Shader sh = Shader.Find("Sprites/Default");
                if (sh == null) return false;
                _wallBase = KeepDecor(CreateMaterial());
                _wallBase.name = "AU3D_CloisonFond";
                if (_wallBase.HasProperty("_ZBias")) _wallBase.SetFloat("_ZBias", 1f);
                _wallSkin = KeepDecor(new Material(sh) { name = "AU3D_Cloison" });
                _wallSkin.mainTexture = KeepDecor(Skins.Load(Skins.Decor, "cloison.jpg", true));
                return true;
            }
            catch (Exception e)
            {
                Safe.Report("Image des cloisons", e);
                _wallSkin = null;
                return false;
            }
        }

        // ------------------------------------------------------------------ couleurs des façades

        /// <summary>Façades dessinées de la carte et leurs couleurs, relevées sur la photo de la carte.</summary>
        private List<Facade> FindFacades()
        {
            var list = new List<Facade>();
            var low = new List<uint>();
            var high = new List<uint>();
            for (int i = 0; i < _lines.Count; i++)
            {
                WallLine a = _lines[i];
                if (a.Da <= 0f) continue;
                // la même façade continue tant que les morceaux se suivent
                int j = i;
                low.Clear(); high.Clear();
                float sum = 0f;
                while (true)
                {
                    WallLine b = _lines[j];
                    float x0 = MathF.Min(b.Ax, b.Bx) + 0.02f, x1 = MathF.Max(b.Ax, b.Bx) - 0.02f, y = 0.5f * (b.Ay + b.By), d = 0.5f * (b.Da + b.Db);
                    sum += d;
                    if (_map != null && x1 > x0)
                    {
                        uint lo = ArtReader.Dominant(_map, x0, y + 0.10f * d, x1, y + 0.45f * d), hi = ArtReader.Dominant(_map, x0, y + 0.72f * d, x1, y + 0.93f * d);
                        if (lo != 0) low.Add(lo);
                        if (hi != 0) high.Add(hi);
                    }
                    if (j + 1 >= _lines.Count || j - i > 11) break; // un long mur change parfois de couleur : on le relève par tronçons
                    WallLine n = _lines[j + 1];
                    if (n.Da <= 0f || !SamePoint(b.Bx, b.By, n.Ax, n.Ay)) break;
                    j++;
                }
                WallLine e = _lines[j];
                uint main = Typical(low), upper = Typical(high);
                if (main == 0) main = upper;
                if (upper == 0) upper = main;
                WallLine c = _lines[(i + j) / 2];
                list.Add(new Facade { X = 0.5f * (c.Ax + c.Bx), Y = 0.5f * (c.Ay + c.By) - 0.25f, D = sum / (j - i + 1), Main = main, Upper = upper, Length = j - i + 1 });
                i = j;
            }
            return list;
        }

        /// <summary>
        /// Découpe la carte en salles et donne à chacune un seul habillage : les couleurs et la hauteur de rail qui dominent parmi
        /// ses façades. Une salle sans façade prend celui de la salle voisine.
        /// </summary>
        private void FindStyles(List<WallSeg> walls)
        {
            var stops = new List<WallSeg>(walls);
            foreach (DoorFrame d in _doorFrames)
            {
                float dx = d.X1 - d.X0, dy = d.Y1 - d.Y0, l = MathF.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy));
                dx *= 0.15f / l; dy *= 0.15f / l; // jusque dans les murs, de chaque côté
                stops.Add(new WallSeg { ax = d.X0 - dx, ay = d.Y0 - dy, bx = d.X1 + dx, by = d.Y1 + dy });
            }
            _rooms = _plan.Rooms(2.6f, stops, out int count);
            _styles = new RoomStyle[count];
            List<Facade> facades = FindFacades();
            var mains = new List<uint>[count];
            var uppers = new List<uint>[count];
            var heights = new List<float>[count];
            foreach (Facade f in facades)
            {
                int room = RoomAt(f.X, f.Y);
                if (room < 0) continue;
                mains[room] ??= new List<uint>(); uppers[room] ??= new List<uint>(); heights[room] ??= new List<float>();
                for (int k = 0; k < f.Length; k++)
                {
                    if (f.Main != 0) mains[room].Add(f.Main);
                    if (f.Upper != 0) uppers[room].Add(f.Upper);
                    heights[room].Add(f.D);
                }
            }
            for (int room = 0; room < count; room++)
            {
                if (heights[room] == null || mains[room].Count == 0) continue;
                heights[room].Sort();
                _styles[room] = new RoomStyle { Main = Typical(mains[room]), Upper = Typical(uppers[room]), Rail = heights[room][heights[room].Count / 2] };
            }
            FillStyles(count);
        }

        /// <summary>Salles sans façade : l'habillage de la salle à laquelle elles touchent le plus, de proche en proche.</summary>
        private void FillStyles(int count)
        {
            int w = _plan.W, h = _plan.H;
            for (int pass = 0; pass < 12; pass++)
            {
                var votes = new Dictionary<(int Room, int Other), int>();
                for (int j = 0; j + 1 < h; j++)
                for (int i = 0; i + 1 < w; i++)
                {
                    int k = j * w + i;
                    Vote(_rooms[k], _rooms[k + 1]);
                    Vote(_rooms[k], _rooms[k + w]);
                }
                var best = new Dictionary<int, (int N, int Other)>();
                foreach (KeyValuePair<(int Room, int Other), int> v in votes)
                    if (!best.TryGetValue(v.Key.Room, out (int N, int Other) b) || v.Value > b.N || v.Value == b.N && v.Key.Other < b.Other) best[v.Key.Room] = (v.Value, v.Key.Other);
                if (best.Count == 0)
                {
                    // plus que des salles fermées par des portes : l'habillage de l'autre côté de la porte
                    bool any = false;
                    foreach (DoorFrame d in _doorFrames)
                    {
                        float dx = d.X1 - d.X0, dy = d.Y1 - d.Y0, l = MathF.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy)), o = 0.5f * d.Thick + 0.35f;
                        float mx = 0.5f * (d.X0 + d.X1), my = 0.5f * (d.Y0 + d.Y1), nx = -dy / l * o, ny = dx / l * o;
                        int a = RoomAt(mx + nx, my + ny), b = RoomAt(mx - nx, my - ny);
                        if (a < 0 || b < 0 || (_styles[a] == null) == (_styles[b] == null)) continue;
                        if (_styles[a] == null) _styles[a] = _styles[b]; else _styles[b] = _styles[a];
                        any = true;
                    }
                    if (!any) return;
                    continue;
                }
                var given = new List<(int Room, RoomStyle Style)>();
                foreach (KeyValuePair<int, (int N, int Other)> b in best) given.Add((b.Key, _styles[b.Value.Other]));
                foreach ((int room, RoomStyle style) in given) _styles[room] = style;

                void Vote(int a, int b)
                {
                    if (a == b || a < 0 || b < 0 || (_styles[a] == null) == (_styles[b] == null)) return;
                    (int, int) key = _styles[a] == null ? (a, b) : (b, a);
                    votes.TryGetValue(key, out int n);
                    votes[key] = n + 1;
                }
            }
        }

        /// <summary>Numéro de la salle en (x, y), ou tout près (un point au ras d'un mur tombe parfois dans sa case) ; -1 sinon.</summary>
        private int RoomAt(float x, float y)
        {
            int i = _plan.Col(x), j = _plan.Row(y);
            for (int r = 0; r <= 2; r++)
                for (int b = -r; b <= r; b++)
                for (int a = -r; a <= r; a++)
                    if (_plan.Inside(i + a, j + b) && _rooms[(j + b) * _plan.W + i + a] >= 0) return _rooms[(j + b) * _plan.W + i + a];
            return -1;
        }

        /// <summary>Habillage de l'endroit (null : couleurs par défaut des murs).</summary>
        private RoomStyle StyleAt(float x, float y)
        {
            int room = _rooms != null ? RoomAt(x, y) : -1;
            return room >= 0 ? _styles[room] : null;
        }

        /// <summary>Vrai si deux habillages se ressemblent, à l'œil.</summary>
        private static bool SameStyle(RoomStyle a, RoomStyle b) =>
            a == b || a != null && b != null && MapPhoto.Distance(a.Main, b.Main) < 30 && MapPhoto.Distance(a.Upper, b.Upper) < 30 && MathF.Abs(a.Rail - b.Rail) < 0.08f;

        /// <summary>Les murets prennent la couleur de leur salle.</summary>
        private void PaintLowWalls()
        {
            foreach (WallMesh m in _lowMeshes)
            {
                m.CR = new float[m.VertexCount]; m.CG = new float[m.VertexCount]; m.CB = new float[m.VertexCount];
                for (int i = 0; i < m.VertexCount; i++)
                    Tint(StyleAt(m.X[i], m.Y[i])?.Main ?? _defaultTint, 0.62f, out m.CR[i], out m.CG[i], out m.CB[i]);
            }
        }

        /// <summary>La couleur la plus proche de toutes les autres (0 si la liste est vide).</summary>
        private static uint Typical(List<uint> colors)
        {
            uint best = 0;
            int bestSum = int.MaxValue;
            var tried = new HashSet<uint>();
            foreach (uint c in colors)
            {
                if (!tried.Add(c)) continue;
                int s = 0;
                foreach (uint o in colors) s += Math.Min(200, MapPhoto.Distance(c, o));
                if (s < bestSum) { bestSum = s; best = c; }
            }
            return best;
        }

        /// <summary>Couleur utilisable sur un mur : ni trop sombre (un trait), ni trop vive.</summary>
        private static void Tint(uint c, float strength, out float r, out float g, out float b)
        {
            r = ((c >> 16) & 0xFF) / 255f; g = ((c >> 8) & 0xFF) / 255f; b = (c & 0xFF) / 255f;
            float l = 0.299f * r + 0.587f * g + 0.114f * b, k = l < 0.30f ? 0.30f / MathF.Max(l, 0.02f) : 1f;
            r = MathF.Min(1f, (r + (l - r) * 0.08f) * k) * strength;
            g = MathF.Min(1f, (g + (l - g) * 0.08f) * k) * strength;
            b = MathF.Min(1f, (b + (l - b) * 0.08f) * k) * strength;
        }

        private static uint Pack(float r, float g, float b) => ((uint)U.ToByte(r) << 16) | ((uint)U.ToByte(g) << 8) | U.ToByte(b);

        // ------------------------------------------------------------------ pans de mur

        /// <summary>
        /// Découpe chaque mur en morceaux, garde les côtés où l'on marche, et réunit ceux qui se suivent. Un mur droit garde le même
        /// habillage d'un bout à l'autre, sauf là où une porte le touche et là où il longe vraiment deux salles.
        /// </summary>
        private List<DressRun> FindRuns()
        {
            var runs = new List<DressRun>();
            var current = new DressRun[2];
            var names = new Dictionary<IntPtr, string>();
            foreach (WallLine l in _lines)
            {
                float dx = l.Bx - l.Ax, dy = l.By - l.Ay, len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 0.02f || l.Col == null) continue;
                dx /= len; dy /= len;
                string name = "";
                if (_removed.Count > 0 && !names.TryGetValue(l.Col.Pointer, out name)) names[l.Col.Pointer] = name = l.Col.gameObject.name ?? "";
                List<float> cuts = Cuts(l, dx, dy, len);
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1f : -1f, nx = -dy * s, ny = dx * s;
                    bool face = l.Da > 0f && ny < 0f; // le dessin du jeu est sur la face sud
                    for (int k = 0; k + 1 < cuts.Count; k++)
                    {
                        float t0 = cuts[k] / len, t1 = cuts[k + 1] / len, tm = 0.5f * (t0 + t1);
                        float x = l.Ax + dx * len * tm, y = l.Ay + dy * len * tm;
                        if (!FacesRoom(x, y, nx, ny) || _removed.Count > 0 && WasRemoved(name, x, y)) { current[side] = null; continue; }
                        float x0 = l.Ax + dx * len * t0, y0 = l.Ay + dy * len * t0, x1 = l.Ax + dx * len * t1, y1 = l.Ay + dy * len * t1;
                        DressRun r = current[side];
                        if (r != null && (r.Col.Pointer != l.Col.Pointer || r.Face != face || !Follows(r, x0, y0, dx, dy))) r = null;
                        if (r == null)
                        {
                            r = new DressRun { Col = l.Col, Side = s, Face = face };
                            r.X.Add(x0); r.Y.Add(y0); r.D.Add(l.Da + (l.Db - l.Da) * t0);
                            runs.Add(r);
                            current[side] = r;
                        }
                        r.X.Add(x1); r.Y.Add(y1); r.D.Add(l.Da + (l.Db - l.Da) * t1);
                        r.Styles.Add(StyleAt(x + nx * 0.25f, y + ny * 0.25f));
                    }
                }
            }
            var split = new List<DressRun>();
            foreach (DressRun r in runs) SplitByRoom(r, split);
            return split;

            static bool Follows(DressRun r, float x, float y, float dx, float dy)
            {
                int n = r.X.Count - 1;
                if (!SamePoint(r.X[n], r.Y[n], x, y)) return false;
                float px = r.X[n] - r.X[n - 1], py = r.Y[n] - r.Y[n - 1], pl = MathF.Max(1e-5f, MathF.Sqrt(px * px + py * py));
                return (px * dx + py * dy) / pl > 0.8f; // un angle plus marqué coupe le panneau
            }
        }

        /// <summary>Où couper un mur : tous les demi-mètres, et exactement en face de chaque porte qui le touche.</summary>
        private List<float> Cuts(in WallLine l, float dx, float dy, float len)
        {
            var cuts = new List<float> { 0f };
            var doors = new List<float>();
            foreach (DoorFrame d in _doorFrames)
                if (Touches(l, d.X0, d.Y0, d.X1, d.Y1, dx, dy, len, out float at)) doors.Add(at);
            doors.Sort();
            doors.Add(len);
            float from = 0f;
            foreach (float to in doors)
            {
                if (to - from < 0.05f && to < len) continue;
                int pieces = Math.Max(1, (int)MathF.Ceiling((to - from) / 0.5f));
                for (int k = 1; k <= pieces; k++) cuts.Add(k == pieces ? to : from + (to - from) * k / pieces);
                from = to;
            }
            return cuts;
        }

        /// <summary>Vrai si le bout d'une porte s'appuie contre ce mur ; « at » : à quelle distance de son début.</summary>
        private static bool Touches(in WallLine l, float x0, float y0, float x1, float y1, float dx, float dy, float len, out float at)
        {
            float wx = x1 - x0, wy = y1 - y0, wl = MathF.Max(1e-5f, MathF.Sqrt(wx * wx + wy * wy));
            at = 0f;
            if (MathF.Abs(wx * dx + wy * dy) / wl > 0.5f) return false; // la porte longe ce mur, elle ne s'y appuie pas
            for (int end = 0; end < 2; end++)
            {
                float px = (end == 0 ? x0 : x1) - l.Ax, py = (end == 0 ? y0 : y1) - l.Ay;
                at = px * dx + py * dy;
                if (at > 0.05f && at < len - 0.05f && MathF.Abs(px * dy - py * dx) < 0.4f) return true;
            }
            return false;
        }

        private bool DoorAt(float x, float y)
        {
            foreach (DoorFrame d in _doorFrames)
                if (Geo.DistPointSeg(x, y, d.X0, d.Y0, d.X1, d.Y1) < 0.42f) return true;
            return false;
        }

        /// <summary>Coupe un pan de mur là où il change de salle ; un bout trop court garde l'habillage de son voisin.</summary>
        private void SplitByRoom(DressRun r, List<DressRun> into)
        {
            int n = r.Styles.Count;
            var parts = new List<(int From, int To, RoomStyle Style, bool Door)>(); // Door : commence en face d'une porte
            for (int k = 0; k < n; k++)
            {
                bool door = k > 0 && DoorAt(r.X[k], r.Y[k]);
                if (k == 0 || door || !SameStyle(parts[parts.Count - 1].Style, r.Styles[k])) parts.Add((k, k + 1, r.Styles[k], door));
                else { (int From, int To, RoomStyle Style, bool Door) p = parts[parts.Count - 1]; p.To = k + 1; parts[parts.Count - 1] = p; }
            }
            while (parts.Count > 1)
            {
                int small = -1, with = 0;
                float least = 1.8f;
                for (int k = 0; k < parts.Count; k++)
                {
                    float l = Length(parts[k].From, parts[k].To);
                    if (l >= least) continue;
                    bool before = k > 0 && !parts[k].Door, after = k + 1 < parts.Count && !parts[k + 1].Door;
                    if (!before && !after) continue;
                    small = k; least = l;
                    with = !after || before && Length(parts[k - 1].From, parts[k - 1].To) >= Length(parts[k + 1].From, parts[k + 1].To) ? k - 1 : k + 1;
                }
                if (small < 0) break;
                int a = Math.Min(small, with), b = Math.Max(small, with);
                parts[a] = (parts[a].From, parts[b].To, parts[with].Style, parts[a].Door);
                parts.RemoveAt(b);
            }
            for (int k = 0; k < parts.Count; k++)
            {
                (int from, int to, RoomStyle style, bool door) = parts[k];
                var run = new DressRun { Col = r.Col, Side = r.Side, Face = r.Face, Style = style, Joint = k > 0 && !door && !SameStyle(parts[k - 1].Style, style) };
                for (int i = from; i <= to; i++) { run.X.Add(r.X[i]); run.Y.Add(r.Y[i]); run.D.Add(r.D[i]); }
                into.Add(run);
            }

            float Length(int from, int to)
            {
                float l = 0f;
                for (int i = from; i < to; i++) l += MathF.Sqrt((r.X[i + 1] - r.X[i]) * (r.X[i + 1] - r.X[i]) + (r.Y[i + 1] - r.Y[i]) * (r.Y[i + 1] - r.Y[i]));
                return l;
            }
        }

        /// <summary>Vrai si ce côté d'un mur donne sur une salle (ou sur un recoin de salle, voir WalkGrid.FillPockets).</summary>
        private bool FacesRoom(float x, float y, float nx, float ny) => _plan.InRoom(x + nx * 0.16f, y + ny * 0.16f) || _plan.InRoom(x + nx * 0.25f, y + ny * 0.25f);

        /// <summary>Un étage de la cloison : deux lignes horizontales (hauteur, saillie) et la partie de l'image entre elles.</summary>
        private struct Band
        {
            public float Z0, O0, Z1, O1;  // hauteurs comptées du sol, ou (négatives) sous le plafond
            public bool FromRail0, FromRail1; // ... ou de part et d'autre du rail
            public float V0, V1;
            public uint Rgb;
        }

        /// <summary>Construit la cloison d'un pan de mur.</summary>
        private void Dress(DressRun r, float wallH, Builder b)
        {
            int n = r.X.Count;
            // normale de chaque point (moyenne des morceaux voisins) et longueur parcourue
            var nx = new float[n];
            var ny = new float[n];
            var at = new float[n];
            for (int i = 0; i + 1 < n; i++)
            {
                float dx = r.X[i + 1] - r.X[i], dy = r.Y[i + 1] - r.Y[i], l = MathF.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy));
                at[i + 1] = at[i] + l;
                float ax = -dy / l * r.Side, ay = dx / l * r.Side;
                nx[i] += ax; ny[i] += ay; nx[i + 1] += ax; ny[i + 1] += ay;
            }
            float length = at[n - 1];
            for (int i = 0; i < n; i++)
            {
                float l = MathF.Sqrt(nx[i] * nx[i] + ny[i] * ny[i]);
                nx[i] /= l; ny[i] /= l;
            }

            uint main = r.Style?.Main ?? _defaultTint, upper = r.Style?.Upper ?? _defaultTint;
            float rail = r.Style?.Rail ?? _defaultFace;
            rail = M.Clamp(MathF.Round(rail * 20f) / 20f, 0.45f * wallH, MathF.Max(0.45f * wallH, wallH - 0.5f));
            Tint(main, 1f, out float mr, out float mg, out float mb);
            Tint(upper, 1f, out float ur, out float ug, out float ub);
            uint cMain = Pack(mr, mg, mb), cUpper = Pack(ur, ug, ub), cInk = 0x0C0D11;
            uint cRail = Pack(0.10f + 0.42f * mr, 0.10f + 0.42f * mg, 0.11f + 0.42f * mb), cPlinth = Pack(0.07f + 0.20f * mr, 0.07f + 0.20f * mg, 0.08f + 0.20f * mb);
            uint cCornice = Pack(0.08f + 0.28f * ur, 0.08f + 0.28f * ug, 0.09f + 0.28f * ub);

            var bands = new List<Band>();
            if (!r.Face)
            {
                bands.Add(new Band { Z0 = 0f, O0 = PlinthOut, Z1 = Plinth, O1 = PlinthOut, V0 = MetalV0, V1 = MetalV1, Rgb = cPlinth });
                bands.Add(new Band { Z0 = Plinth, O0 = PlinthOut, Z1 = Plinth + Bevel, O1 = Flat, V0 = MetalV0, V1 = MetalV0, Rgb = cInk });
                float half = 0.5f * (Plinth + Bevel + rail - RailLow - Bevel), v = 0.5f * (PanelV0 + PanelV1);
                bands.Add(new Band { Z0 = Plinth + Bevel, O0 = Flat, Z1 = half, O1 = Flat, V0 = PanelV0, V1 = v, Rgb = cMain });
                bands.Add(new Band { Z0 = half, O0 = Flat, Z1 = -RailLow - Bevel, FromRail1 = true, O1 = Flat, V0 = v, V1 = PanelV1, Rgb = cMain });
                bands.Add(new Band { Z0 = -RailLow - Bevel, FromRail0 = true, O0 = Flat, Z1 = -RailLow, FromRail1 = true, O1 = RailOut, V0 = MetalV0, V1 = MetalV0, Rgb = cInk });
                bands.Add(new Band { Z0 = -RailLow, FromRail0 = true, O0 = RailOut, Z1 = RailHigh, FromRail1 = true, O1 = RailOut, V0 = MetalV0, V1 = MetalV1, Rgb = cRail });
            }
            else
            {
                // au-dessus du dessin du jeu : le rail couvre son bord
                bands.Add(new Band { Z0 = -0.012f, FromRail0 = true, O0 = 0f, Z1 = -0.012f, FromRail1 = true, O1 = RailOut, V0 = MetalV0, V1 = MetalV0, Rgb = cInk });
                bands.Add(new Band { Z0 = -0.012f, FromRail0 = true, O0 = RailOut, Z1 = RailHigh, FromRail1 = true, O1 = RailOut, V0 = MetalV0, V1 = MetalV1, Rgb = cRail });
            }
            bands.Add(new Band { Z0 = RailHigh, FromRail0 = true, O0 = RailOut, Z1 = RailHigh + Bevel, FromRail1 = true, O1 = Flat, V0 = MetalV0, V1 = MetalV0, Rgb = cInk });
            float top = r.Face ? 0f : rail;
            if (r.Face) for (int i = 0; i < n; i++) top = MathF.Max(top, r.D[i]);
            float free = wallH - Cornice - top - RailHigh - Bevel;
            int slats = Math.Max(1, (int)MathF.Round(free / SlatHeight));
            // les lames : hauteurs prises entre le rail et la corniche, à chaque point du mur
            for (int k = 0; k < slats; k++) bands.Add(new Band { Z0 = k, Z1 = k + 1, O0 = -1f, O1 = slats, V0 = SlatV0, V1 = SlatV1, Rgb = cUpper });
            bands.Add(new Band { Z0 = -Cornice, O0 = Flat, Z1 = -Cornice + Bevel, O1 = CorniceOut, V0 = MetalV0, V1 = MetalV0, Rgb = cInk });
            bands.Add(new Band { Z0 = -Cornice + Bevel, O0 = CorniceOut, Z1 = -0.001f, O1 = CorniceOut, V0 = MetalV0, V1 = MetalV1, Rgb = cCornice });

            // lumière des lampes, à quelques hauteurs de chaque point
            const int Levels = 5;
            var light = new float[n * Levels];
            for (int i = 0; i < n; i++)
                for (int k = 0; k < Levels; k++)
                {
                    float z = 0.05f + (wallH - 0.15f) * k / (Levels - 1);
                    light[i * Levels + k] = _light != null ? _light.OnWall(r.X[i], r.Y[i], z, nx[i], ny[i])
                                                          : 0.80f + 0.20f * MathF.Abs(nx[i] * -0.4472136f + ny[i] * 0.8944272f);
                }

            // panneaux entiers sur la longueur ; un bout de mur plus court en montre un morceau sans bord
            float turns = length / PanelWidth, start = 0f;
            if (length >= 0.62f * PanelWidth) turns = Math.Max(1, (int)MathF.Round(turns));
            else start = 0.5f - 0.5f * turns;

            foreach (Band q in bands)
            {
                bool slat = q.O0 < 0f;
                int first = b.X.Count;
                for (int i = 0; i < n; i++)
                {
                    float d = r.Face ? r.D[i] : rail;
                    float z0, z1, o0 = q.O0, o1 = q.O1;
                    if (slat)
                    {
                        float lo = MathF.Min(d + RailHigh + Bevel, wallH - Cornice - 0.01f), hi = wallH - Cornice;
                        z0 = lo + (hi - lo) * q.Z0 / q.O1; z1 = lo + (hi - lo) * q.Z1 / q.O1;
                        o0 = o1 = Flat;
                    }
                    else { z0 = Height(q.Z0, q.FromRail0, d); z1 = Height(q.Z1, q.FromRail1, d); }
                    float u = start + turns * at[i] / length;
                    // aux deux bouts, le relief dépasse de sa propre saillie : deux murs voisins se rejoignent au coin
                    int e = i == 0 ? 0 : i == n - 1 ? n - 2 : -1;
                    float tx = 0f, ty = 0f;
                    if (e >= 0)
                    {
                        float l = MathF.Max(1e-5f, at[e + 1] - at[e]), sg = i == 0 ? -1f : 1f;
                        tx = sg * (r.X[e + 1] - r.X[e]) / l; ty = sg * (r.Y[e + 1] - r.Y[e]) / l;
                    }
                    Point(i, z0, o0, u, q.V0); Point(i, z1, o1, u, q.V1);

                    void Point(int p, float z, float o, float uu, float vv)
                    {
                        float shade = At(p, z);
                        if (!r.Face) shade *= 0.72f + 0.28f * M.Clamp01(z / 0.4f); // plus sombre au ras du sol
                        shade *= 0.78f + 0.22f * M.Clamp01((wallH - z) / 0.4f);     // et sous le plafond
                        b.Vertex(r.X[p] + nx[p] * o + tx * o, r.Y[p] + ny[p] * o + ty * o, -z, shade, uu, vv);
                        b.Rgb.Add(q.Rgb);
                    }
                }
                for (int i = 0; i + 1 < n; i++) b.Quad(first + 2 * i, first + 2 * i + 1, first + 2 * i + 2, first + 2 * i + 3);
                if (!slat && (q.O0 > Flat + 0.001f || q.O1 > Flat + 0.001f))
                {
                    Cap(0, first, q);
                    Cap(n - 1, first + 2 * (n - 1), q);
                }
            }

            // trait noir vertical aux angles sortants, comme dans le dessin du jeu (il cache aussi la jonction des deux faces)
            for (int end = 0; end < 2; end++)
            {
                int p = end == 0 ? 0 : n - 1, q = end == 0 ? 1 : n - 2;
                float ex = r.X[p] - r.X[q], ey = r.Y[p] - r.Y[q], l = MathF.Max(1e-5f, MathF.Sqrt(ex * ex + ey * ey));
                ex /= l; ey /= l;
                // angle sortant : la salle continue devant le bout du mur, et aussi derrière lui
                if (r.Col != null && _plan.InRoom(r.X[p] + (ex + nx[p]) * 0.2f, r.Y[p] + (ey + ny[p]) * 0.2f) && _plan.InRoom(r.X[p] + (ex - nx[p]) * 0.2f, r.Y[p] + (ey - ny[p]) * 0.2f))
                    Post(r.X[p] + (ex + nx[p]) * 0.008f, r.Y[p] + (ey + ny[p]) * 0.008f, ex, ey, nx[p], ny[p]);
            }
            if (r.Joint)
            {
                // les couleurs changent ici (deux salles sans porte entre elles) : un pilier, comme aux portes
                float ex = r.X[1] - r.X[0], ey = r.Y[1] - r.Y[0], l = MathF.Max(1e-5f, MathF.Sqrt(ex * ex + ey * ey));
                Pillar(b, r.X[0], r.Y[0], ex / l, ey / l, nx[0], ny[0], 0.075f, CorniceOut + 0.012f, wallH, cRail, light[0], light[Levels - 1]);
            }

            void Post(float x, float y, float ex, float ey, float ox, float oy)
            {
                const float w = 0.013f;
                int first = b.X.Count;
                for (int k = 0; k < 4; k++)
                {
                    float s = k == 0 || k == 3 ? -w : w, t = k < 2 ? w : -w;
                    b.Vertex(x + ex * s + ox * t, y + ey * s + oy * t, 0f, 1f, 0.5f, MetalV0);
                    b.Vertex(x + ex * s + ox * t, y + ey * s + oy * t, -wallH, 1f, 0.5f, MetalV0);
                    b.Rgb.Add(0x07080B); b.Rgb.Add(0x07080B);
                }
                for (int k = 0; k < 4; k++) b.Quad(first + 2 * k, first + 2 * k + 1, first + 2 * ((k + 1) % 4), first + 2 * ((k + 1) % 4) + 1);
            }

            float Height(float z, bool fromRail, float d) => fromRail ? d + z : z < 0f ? wallH + z : z;

            float At(int p, float z)
            {
                float t = M.Clamp((z - 0.05f) / (wallH - 0.15f) * (Levels - 1), 0f, Levels - 1.001f);
                int k = (int)t;
                float a = light[p * Levels + k];
                return a + (light[p * Levels + k + 1] - a) * (t - k);
            }

            // bout d'une moulure : refermé jusqu'au mur
            void Cap(int p, int at0, in Band q)
            {
                float ex = p == 0 ? r.X[0] - r.X[1] : r.X[n - 1] - r.X[n - 2], ey = p == 0 ? r.Y[0] - r.Y[1] : r.Y[n - 1] - r.Y[n - 2];
                float l = MathF.Max(1e-5f, MathF.Sqrt(ex * ex + ey * ey));
                ex /= l; ey /= l;
                float z0 = -b.Z[at0], z1 = -b.Z[at0 + 1], s0 = b.Shade[at0] * 0.8f, s1 = b.Shade[at0 + 1] * 0.8f;
                int a0 = b.Vertex(b.X[at0], b.Y[at0], -z0, s0, 0.2f, MetalV0), a1 = b.Vertex(b.X[at0 + 1], b.Y[at0 + 1], -z1, s1, 0.2f, MetalV1);
                int c0 = b.Vertex(r.X[p] + ex * q.O0, r.Y[p] + ey * q.O0, -z0, s0, 0.25f, MetalV0), c1 = b.Vertex(r.X[p] + ex * q.O1, r.Y[p] + ey * q.O1, -z1, s1, 0.25f, MetalV1);
                for (int k = 0; k < 4; k++) b.Rgb.Add(q.Rgb);
                b.Quad(a0, a1, c0, c1);
            }
        }

        /// <summary>Pilier plat, bordé de noir, contre un mur : « half » de demi-largeur, « relief » de saillie.</summary>
        private static void Pillar(Builder b, float x, float y, float ex, float ey, float nx, float ny, float half, float relief, float height, uint rgb, float low, float high)
        {
            const uint Ink = 0x0C0D11;
            float ax = x - ex * half, ay = y - ey * half, cx = x + ex * half, cy = y + ey * half, o = relief + 0.004f;
            Panel(b, ax + nx * relief, ay + ny * relief, cx + nx * relief, cy + ny * relief, 0f, height, Ink, 1f, 1f);
            Panel(b, ax + ex * 0.014f + nx * o, ay + ey * 0.014f + ny * o, cx - ex * 0.014f + nx * o, cy - ey * 0.014f + ny * o, 0f, height, rgb, low, high);
            Panel(b, ax, ay, ax + nx * relief, ay + ny * relief, 0f, height, rgb, 0.6f * low, 0.6f * high);
            Panel(b, cx + nx * relief, cy + ny * relief, cx, cy, 0f, height, rgb, 0.6f * low, 0.6f * high);
        }

        /// <summary>Plaque de métal verticale entre deux points du sol, de la hauteur z0 à z1.</summary>
        private static void Panel(Builder b, float ax, float ay, float cx, float cy, float z0, float z1, uint rgb, float s0, float s1)
        {
            int k0 = b.Vertex(ax, ay, -z0, s0, 0.02f, MetalV0), k1 = b.Vertex(ax, ay, -z1, s1, 0.02f, MetalV1);
            int k2 = b.Vertex(cx, cy, -z0, s0, 0.12f, MetalV0), k3 = b.Vertex(cx, cy, -z1, s1, 0.12f, MetalV1);
            for (int k = 0; k < 4; k++) b.Rgb.Add(rgb);
            b.Quad(k0, k1, k2, k3);
        }

        /// <summary>Maillage habillé d'une image du mod : un fond opaque, puis la même forme peinte par-dessus.</summary>
        private WallMesh CommitSkinned(Builder b, Collider2D col, int layer, string name, Material skin, bool door = false)
        {
            WallMesh wm = Commit(b, col, U.Col(1f, 1f, 1f), layer, door, name, false);
            if (wm == null) return null;
            wm.Decor = true;
            var uv = new Vector2[wm.VertexCount];
            for (int i = 0; i < uv.Length; i++) uv[i] = U.V2(b.ArtX[i], b.ArtY[i]);
            wm.Mesh.uv = uv;
            MeshRenderer r = wm.Go.GetComponent<MeshRenderer>();
            r.sharedMaterials = new[] { _wallBase, skin };
            r.sortingOrder = -29000;
            return wm;
        }

        // ------------------------------------------------------------------ portes

        /// <summary>
        /// Encadrement de chaque porte : deux montants et un linteau jusqu'au plafond, toujours là ; et, pour les passages est-ouest
        /// (le jeu n'y montre la porte que par la tranche), un vrai battant quand elle est fermée.
        /// </summary>
        private void BuildDoorFrames(float wallH, int layer)
        {
            _framed = false;
            if (_doorFrames.Count == 0) return;
            var b = new Builder();
            var leaf = new Builder();
            foreach (DoorFrame d in _doorFrames)
            {
                float dx = d.X1 - d.X0, dy = d.Y1 - d.Y0, len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 0.3f || d.Open > wallH - 0.25f) continue;
                dx /= len; dy /= len;
                float half = d.Half, mx = 0.5f * (d.X0 + d.X1), my = 0.5f * (d.Y0 + d.Y1);
                b.Clear();
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1f : -1f, nx = -dy * s, ny = dx * s;
                    RoomStyle f = StyleAt(mx + nx * (half + 0.25f), my + ny * (half + 0.25f)); // chaque côté est aux couleurs de sa salle
                    Tint(f?.Main ?? _defaultTint, 1f, out float r, out float g, out float bl);
                    uint dark = Pack(0.10f + 0.30f * r, 0.10f + 0.30f * g, 0.11f + 0.30f * bl), ink = 0x0C0D11;
                    // linteau : comme le haut d'un mur dessiné, son rail souligne l'ouverture
                    var run = new DressRun { Side = s, Face = true, Style = f };
                    int pieces = Math.Max(1, (int)MathF.Ceiling(len / 0.5f));
                    for (int k = 0; k <= pieces; k++)
                    {
                        run.X.Add(d.X0 + dx * len * k / pieces + nx * half); run.Y.Add(d.Y0 + dy * len * k / pieces + ny * half);
                        run.D.Add(d.Open);
                    }
                    Dress(run, wallH, b);
                    // montants, de chaque côté du passage
                    const float width = 0.11f, relief = RailOut;
                    float light0 = LightAt(d.X0 + nx * half, d.Y0 + ny * half, 0.1f, nx, ny), light1 = LightAt(d.X0 + nx * half, d.Y0 + ny * half, d.Open, nx, ny);
                    for (int end = 0; end < 2; end++)
                    {
                        float ex = end == 0 ? d.X0 : d.X1, ey = end == 0 ? d.Y0 : d.Y1, ix = end == 0 ? dx : -dx, iy = end == 0 ? dy : -dy;
                        float ax = ex - ix * 0.02f, ay = ey - iy * 0.02f, cx = ex + ix * width, cy = ey + iy * width, o = half + relief;
                        Panel(b, ax + nx * o, ay + ny * o, cx + nx * o, cy + ny * o, 0f, d.Open, ink, 1f, 1f);                       // face, bordée de noir
                        Panel(b, ax + ix * 0.016f + nx * (o + 0.004f), ay + iy * 0.016f + ny * (o + 0.004f), cx - ix * 0.016f + nx * (o + 0.004f), cy - iy * 0.016f + ny * (o + 0.004f),
                              0f, d.Open - 0.012f, dark, light0, light1);
                        Panel(b, cx + nx * o, cy + ny * o, cx, cy, 0f, d.Open, dark, 0.45f * light0, 0.6f * light1);               // tranche, côté passage
                        Panel(b, ax + nx * o, ay + ny * o, ax + nx * (half - 0.05f), ay + ny * (half - 0.05f), 0f, d.Open, ink, light0, light1);
                    }
                    // dessous du linteau
                    int k0 = b.Vertex(d.X0, d.Y0, -d.Open + 0.012f, 0.6f, 0f, MetalV0), k1 = b.Vertex(d.X0 + nx * (half + relief), d.Y0 + ny * (half + relief), -d.Open + 0.012f, 0.6f, 0f, MetalV1);
                    int k2 = b.Vertex(d.X1, d.Y1, -d.Open + 0.012f, 0.6f, len, MetalV0), k3 = b.Vertex(d.X1 + nx * (half + relief), d.Y1 + ny * (half + relief), -d.Open + 0.012f, 0.6f, len, MetalV1);
                    for (int k = 0; k < 4; k++) b.Rgb.Add(dark);
                    b.Quad(k0, k1, k2, k3);
                }
                if (CommitSkinned(b, null, layer, "AU3D_Encadrement", _wallSkin) != null) _framed = true;

                if (d.Drawn || !LoadDoorSkin()) continue;
                // battants : la même image des deux côtés, en miroir de part et d'autre du milieu quand le passage est large
                leaf.Clear();
                int leaves = len > 1.15f ? 2 : 1;
                for (int side = 0; side < 2; side++)
                {
                    float s = side == 0 ? 1f : -1f, nx = -dy * s, ny = dx * s, o = MathF.Max(0.05f, 0.5f * d.Thick) + 0.015f;
                    for (int l = 0; l < leaves; l++)
                    {
                        float t0 = len * l / leaves, t1 = len * (l + 1) / leaves, u0 = l == 0 ? 0f : 1f;
                        float ax = d.X0 + dx * t0 + nx * o, ay = d.Y0 + dy * t0 + ny * o, cx = d.X0 + dx * t1 + nx * o, cy = d.Y0 + dy * t1 + ny * o;
                        float low = LightAt(ax, ay, 0.1f, nx, ny), high = LightAt(ax, ay, d.Open, nx, ny);
                        leaf.Quad(leaf.Vertex(ax, ay, 0f, low, u0, 0f), leaf.Vertex(ax, ay, -d.Open, high, u0, 1f), leaf.Vertex(cx, cy, 0f, low, 1f - u0, 0f), leaf.Vertex(cx, cy, -d.Open, high, 1f - u0, 1f));
                    }
                }
                CommitSkinned(leaf, d.Col, layer, "AU3D_PorteBattant", _doorSkin, true);
            }
        }

        private float LightAt(float x, float y, float z, float nx, float ny) => _light != null ? _light.OnWall(x, y, z, nx, ny) : 0.85f;

        private bool LoadDoorSkin()
        {
            if (_doorSkin != null) return true;
            try
            {
                _doorSkin = KeepDecor(new Material(Shader.Find("Sprites/Default")) { name = "AU3D_Porte" });
                _doorSkin.mainTexture = KeepDecor(Skins.Load(Skins.Map, "porte.jpg", false));
                return true;
            }
            catch (Exception e)
            {
                Safe.Report("Image des portes", e);
                _doorSkin = null;
                return false;
            }
        }

        /// <summary>
        /// Part du trajet A-B (de la hauteur za à zb) avant de heurter le dessus d'une porte (1 = rien) : la caméra de la vue de
        /// derrière passe dessous, avec le personnage.
        /// </summary>
        public float UnderDoors(float ax, float ay, float za, float bx, float by, float zb, float margin)
        {
            float best = 1f;
            if (!_framed) return best;
            foreach (DoorFrame d in _doorFrames)
                best = MathF.Min(best, M.EnterLintel(ax, ay, za, bx, by, zb, d.X0, d.Y0, d.X1, d.Y1, d.Half + 0.07f, d.Open - margin));
            return best;
        }

        // ------------------------------------------------------------------ lampes

        private void BuildLamps(float wallH, int layer)
        {
            if (_light == null || _light.Lamps.Count == 0) return;
            const float drop = 0.055f, border = 0.055f;
            var frame = new Builder();
            var plate = new Builder();
            foreach (CeilingLamp l in _light.Lamps)
            {
                float x0 = l.X - l.Hx - border, x1 = l.X + l.Hx + border, y0 = l.Y - l.Hy - border, y1 = l.Y + l.Hy + border, z = wallH - drop;
                // cadre : quatre côtés, puis son dessous, percé au milieu
                Side(x0, y0, x1, y0); Side(x1, y0, x1, y1); Side(x1, y1, x0, y1); Side(x0, y1, x0, y0);
                float a0 = x0 + border, a1 = x1 - border, b0 = y0 + border, b1 = y1 - border;
                Ring(x0, y0, x1, y0, a0, b0, a1, b0); Ring(x1, y0, x1, y1, a1, b0, a1, b1);
                Ring(x1, y1, x0, y1, a1, b1, a0, b1); Ring(x0, y1, x0, y0, a0, b1, a0, b0);
                int k = plate.Vertex(a0, b0, -z - 0.006f, 1f, 0f, 0f);
                plate.Vertex(a0, b1, -z - 0.006f, 1f, 0f, 0f); plate.Vertex(a1, b0, -z - 0.006f, 1f, 0f, 0f); plate.Vertex(a1, b1, -z - 0.006f, 1f, 0f, 0f);
                plate.Quad(k, k + 1, k + 2, k + 3);

                void Side(float ax, float ay, float bx, float by) =>
                    frame.Quad(frame.Vertex(ax, ay, -z, 0.8f, 0f, 0f), frame.Vertex(ax, ay, -wallH, 0.5f, 0f, 0f),
                               frame.Vertex(bx, by, -z, 0.8f, 0f, 0f), frame.Vertex(bx, by, -wallH, 0.5f, 0f, 0f));
                void Ring(float ax, float ay, float bx, float by, float cx, float cy, float dx, float dy) =>
                    frame.Quad(frame.Vertex(ax, ay, -z, 0.9f, 0f, 0f), frame.Vertex(cx, cy, -z, 1f, 0f, 0f),
                               frame.Vertex(bx, by, -z, 0.9f, 0f, 0f), frame.Vertex(dx, dy, -z, 1f, 0f, 0f));
            }
            _lampGo = new GameObject("AU3D_Lampes") { layer = layer };
            _lampGo.transform.SetParent(_root.transform, false);
            Hang(Commit(frame, null, U.Col(0.13f, 0.14f, 0.17f), layer, false, "AU3D_LampeCadre", false), false);
            Hang(Commit(plate, null, U.Col(1f, 0.97f, 0.88f), layer, false, "AU3D_Lampe", false), true);
            BuildHalos(wallH, layer);
        }

        private void Hang(WallMesh m, bool glow)
        {
            if (m == null) return;
            m.Decor = true;
            m.Glow = glow;
            m.Go.transform.SetParent(_lampGo.transform, false);
        }

        /// <summary>Lueur douce sur le plafond autour de chaque lampe.</summary>
        private void BuildHalos(float wallH, int layer)
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) return;
            const int Corner = 4;
            var b = new Builder();
            var alpha = new List<byte>();
            float[] outs = { 0.05f, 0.16f, 0.38f, 0.75f, 1.25f }, level = { 0.62f, 0.40f, 0.20f, 0.07f, 0f };
            int around = 4 * (Corner + 1);
            foreach (CeilingLamp l in _light.Lamps)
            {
                int first = b.X.Count;
                for (int ring = 0; ring < outs.Length; ring++)
                    for (int c = 0; c < 4; c++)
                        for (int k = 0; k <= Corner; k++)
                        {
                            float a = (c + (float)k / Corner) * 0.5f * MathF.PI, sx = c == 0 || c == 3 ? 1f : -1f, sy = c < 2 ? 1f : -1f;
                            b.Vertex(l.X + sx * l.Hx + outs[ring] * MathF.Cos(a), l.Y + sy * l.Hy + outs[ring] * MathF.Sin(a), -wallH + 0.004f, 1f, 0f, 0f);
                            alpha.Add(U.ToByte(level[ring]));
                        }
                for (int ring = 0; ring + 1 < outs.Length; ring++)
                    for (int k = 0; k < around; k++)
                    {
                        int p = first + ring * around, q = p + around, n = (k + 1) % around;
                        b.Quad(p + k, q + k, p + n, q + n);
                    }
            }
            WallMesh m = Commit(b, null, U.Col(1f, 0.95f, 0.84f), layer, false, "AU3D_LampeHalo", false);
            if (m == null) return;
            m.A = alpha.ToArray();
            MeshRenderer r = m.Go.GetComponent<MeshRenderer>();
            r.sharedMaterial = KeepDecor(new Material(sh) { name = "AU3D_LampeHalo" });
            r.sortingOrder = -29490; // sur le plafond (-29500), derrière tout le reste
            Hang(m, false);
        }

        /// <summary>Montre ou cache les lampes, avec le plafond (il s'efface quand la caméra passe au-dessus des murs).</summary>
        public void ShowLamps(bool on)
        {
            if (_lampGo != null && _lampGo.activeSelf != on) _lampGo.SetActive(on);
        }

        // ------------------------------------------------------------------ lumière des meubles et du sol

        /// <summary>Un meuble reçoit la lumière de l'endroit où il est.</summary>
        private void LightProp(WallMesh m)
        {
            if (_light == null || !Roofed) return;
            for (int i = 0; i < m.VertexCount; i++) m.Shade[i] *= M.Clamp01(0.12f + _light.InRoom(m.X[i], m.Y[i]));
        }

        /// <summary>Les meubles et les façades dessinées reçoivent la lumière de l'endroit où ils sont.</summary>
        private void LightFurniture()
        {
            if (_light == null || !Roofed) return;
            foreach (WallMesh m in _lowMeshes) LightProp(m);
            foreach (WallMesh m in _propMeshes) LightProp(m);
            foreach (WallMesh m in _faceMeshes)
                for (int i = 0; i + 3 < m.VertexCount; i += 4) // bas, haut, bas, haut (voir BuildSolids)
                {
                    float dx = m.X[i + 2] - m.X[i], dy = m.Y[i + 2] - m.Y[i], l = MathF.Max(1e-5f, MathF.Sqrt(dx * dx + dy * dy));
                    float nx = dy / l, ny = -dx / l;
                    if (ny > 0f) { nx = -nx; ny = -ny; }
                    for (int k = i; k < i + 4; k++) m.Shade[k] = _light.OnWall(m.X[k], m.Y[k], M.Clamp(m.ArtY[k] - m.Y[k], 0f, _plan.WallHeight - 0.1f), nx, ny);
                }
        }

        /// <summary>Ombres du sol : quand leur calcul est fini, elles deviennent une image posée sur le sol.</summary>
        private void FinishLight()
        {
            if (_lightTask == null || !_lightTask.IsCompleted) return;
            Task done = _lightTask;
            _lightTask = null;
            if (done.IsFaulted) { Safe.Report("Ombres du sol", done.Exception?.GetBaseException()); return; }
            if (_light?.Floor == null || _root == null) return;
            try { CreateFloorLight(); }
            catch (Exception e) { Safe.Report("Ombres du sol", e); }
        }

        /// <summary>Attend la fin des calculs en arrière-plan (banc d'essai).</summary>
        public void WaitForDecor()
        {
            _lightTask?.Wait();
            FinishLight();
            _patchTask?.Wait();
            FinishPatches();
        }

        private void CreateFloorLight()
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) return;
            int w = _light.FloorW, h = _light.FloorH;
            var px = new ColorBuffer(w * h);
            byte[] level = _light.Floor;
            for (int i = 0; i < level.Length; i++) px.Data[i] = ColorBuffer.Pack(7, 9, 16, 255 - level[i]);
            var tex = KeepDecor(new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "AU3D_OmbresDuSol" });
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            U.Aniso(tex, Platform.IsMobile ? 1 : 8);
            tex.SetPixels32(px.Flush());
            tex.Apply(true, false);
            Material mat = KeepDecor(new Material(sh) { name = "AU3D_OmbresDuSol" });
            mat.mainTexture = tex;

            float x0 = _light.X0, y0 = _light.Y0, x1 = x0 + w / _light.FloorPpu, y1 = y0 + h / _light.FloorPpu;
            var mesh = KeepDecor(new Mesh { name = "AU3D_OmbresDuSol" });
            mesh.vertices = new[] { U.V3(x0, y0, -0.003f), U.V3(x0, y1, -0.003f), U.V3(x1, y0, -0.003f), U.V3(x1, y1, -0.003f) };
            mesh.uv = new[] { U.V2(0f, 0f), U.V2(0f, 1f), U.V2(1f, 0f), U.V2(1f, 1f) };
            mesh.colors32 = new[] { U.C32(255, 255, 255), U.C32(255, 255, 255), U.C32(255, 255, 255), U.C32(255, 255, 255) };
            mesh.triangles = new[] { 0, 1, 2, 1, 3, 2 };
            mesh.RecalculateBounds();
            _lightGo = new GameObject("AU3D_OmbresDuSol") { layer = _root.layer };
            _lightGo.transform.SetParent(_root.transform, false);
            U.SetMesh(_lightGo.AddComponent<MeshFilter>(), mesh);
            MeshRenderer r = _lightGo.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.sortingOrder = -29950; // après le sol et ses raccords, avant les ombres des meubles
            _lightGo.SetActive(_rendered);
        }

        /// <summary>Lumière reçue par un personnage en (x, y) : un gris proche du blanc, ses couleurs restent lisibles.</summary>
        public float CharacterLight(float x, float y) => _light == null || !Roofed ? 1f : M.Clamp01(0.36f + 0.72f * _light.InRoom(x, y));

        private void ClearDecor()
        {
            _lightTask = null; // un calcul en cours se termine seul : son résultat ne sera pas lu
            _patchTask = null;
            _cutouts.Clear();
            _cutoutYaw = float.NaN;
            _light = null;
            _plan = null;
            _lightGo = _lampGo = null;
            _wallSkin = _wallBase = _doorSkin = null;
            _doorFrames.Clear();
            _framed = false;
            _solids = null;
            _physical = null;
            _lines.Clear();
            _joins.Clear();
            _obstacles.Clear();
            _removed.Clear();
            _propMeshes.Clear();
            _faceMeshes.Clear();
            _lowMeshes.Clear();
            _rooms = null;
            _styles = null;
            foreach (UnityEngine.Object o in _decorAssets) U.SafeDestroy(o);
            _decorAssets.Clear();
        }
    }
}
