using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Caméra de l'image en cours, pour la carte modélisée (z = hauteur au-dessus du sol).</summary>
    internal struct ModelCamera
    {
        public float X, Y, Z;
        public float Fx, Fy, Fz;   // direction du regard (Fz vers le haut)
    }

    /// <summary>
    /// Décor « carte modélisée » : la carte entière est un modèle 3D (voir <see cref="ModelMap"/>) à la place du décor construit
    /// avec les dessins du jeu. La lumière est rangée dans les sommets ; seuls le rayon de vision du joueur, les reflets du sol,
    /// les halos des lampes, les portes et les surbrillances changent d'une image à l'autre.
    /// Les collisions, la ligne de vue et les règles restent celles du jeu : ce décor n'est qu'une apparence.
    /// </summary>
    internal sealed partial class ModelView
    {
        // Ordre de dessin (les personnages commencent à 100).
        private const int OrderMirror = -30400, OrderFloor = -30300, OrderShadow = -30200, OrderSkin = -29000,
                          OrderGlass = -28900, OrderGlow = -28800, OrderVent = -28700;
        private const int Lit = 0, Dim = 1, Mixed = 2, Fixed = 3;

        private sealed class Part
        {
            public ModelMap.Chunk C;
            public GameObject Go, Mirror;
            public MeshRenderer Renderer, MirrorRenderer;
            public Mesh Mesh;
            public ColorBuffer Colors;
            public Material[] LitSet, DimSet;
            public int State = -1;
            public bool Glossy;       // sol dont l'opacité suit la caméra (reflet)
        }

        private readonly List<Part> _parts = new List<Part>();
        private readonly List<UnityEngine.Object> _assets = new List<UnityEngine.Object>();
        private readonly Dictionary<string, Material[]> _skins = new Dictionary<string, Material[]>();
        private ModelMap _map;
        private GameObject _root, _mirrorRoot;
        private Material _solidLit, _solidDim, _screenBase, _lampMat, _ink, _glassLit, _glassDim;
        private int _layer;
        private bool _shown, _linear, _dirty = true;
        private bool[] _mirrorRoom, _near;
        private List<int>[] _neighbours;
        private float _lightsOn = 1f, _dimLevel = -1f, _screenLevel = -1f, _lampLevel = -1f;
        private float _lastX = float.NaN, _lastY, _lastRadius = -1f, _lastDim = -1f;
        private bool _lastFull;
        private readonly int[] _falloff = new int[Steps + 1];
        private readonly byte[] _clear = new byte[Steps + 1];
        private const int Steps = 1023;

        /// <summary>Vrai quand la carte en cours a son modèle 3D, prêt à être montré.</summary>
        public bool Ready => _map != null && _root != null;
        public bool Shown => _shown;
        public ModelMap Map => _map;
        public string Summary { get; private set; } = "(aucun modèle)";

        // ------------------------------------------------------------------ construction

        /// <summary>
        /// Prépare le modèle de la carte en cours, s'il y en a un et si c'est bien la même carte. Rien n'est encore visible.
        /// </summary>
        public bool Build(MonoBehaviour mapRoot, MapKind kind, WallSystem walls, Transform parent, int layer)
        {
            Clear();
            if (kind != MapKind.Skeld) return false;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                Stream s = Skins.Open(Skins.Map, "skeld.au3c");
                if (s == null) { AmongUs3DPlugin.Logger.LogWarning("Carte modélisée absente du mod."); return false; }
                ModelMap map;
                using (s) map = ModelMap.Read(s);

                var vents = new List<(float X, float Y)>();
                Game.CollectVents(mapRoot, _vents);
                foreach (VentInfo v in _vents) vents.Add((v.X, v.Y));
                int same = map.Match(vents);
                if (same == 0)
                {
                    AmongUs3DPlugin.Logger.LogWarning($"Carte modélisée : les bouches d'aération ({vents.Count}) ne sont pas à leur place habituelle ; " +
                                                      "c'est une autre carte, le décor habituel est gardé.");
                    _vents.Clear();
                    return false;
                }
                if (same < 0) map.Mirror();

                // calage : les murs du modèle là où le joueur bute vraiment, les meubles sur leur vraie collision
                var segs = new List<WallSeg>();
                var boxes = new List<ModelMap.Box>();
                walls.PhysicalShapes(mapRoot, segs, boxes);
                ModelMap.FitReport fit = map.Fit(segs, out float[][] nx, out float[][] ny);
                bool warped = fit.Share > 0.35f;
                if (warped) map.Warp(nx, ny);
                int moved = map.SnapFurniture(boxes);
                map.MeasureTops();

                _map = map;
                _layer = layer;
                CreateObjects(parent);
                BuildDoors(mapRoot, walls);
                BuildVents();
                BuildMarks(mapRoot);
                _mirrorRoom = new bool[map.Rooms.Length];
                _near = new bool[map.Rooms.Length];
                _neighbours = Neighbours(map);
                _root.SetActive(false);
                _shown = false;
                Summary = FormattableString.Invariant(
                    $"{_parts.Count} morceaux, {map.Rooms.Length} salles{(same < 0 ? " (retournées)" : "")}, murs retrouvés {fit.Found}/{fit.Walls}, écart moyen {fit.Mean:0.00} (max {fit.Max:0.00}){(warped ? "" : ", calage ignoré")}, {moved} meubles déplacés sur leur collision, {_doors.Count} portes, {_vents.Count} conduits, {watch.ElapsedMilliseconds} ms");
                AmongUs3DPlugin.Logger.LogInfo("Carte modélisée prête : " + Summary);
                AmongUs3DPlugin.Logger.LogInfo(map.Credit);
                return true;
            }
            catch (Exception e)
            {
                AmongUs3DPlugin.Logger.LogWarning("Carte modélisée impossible à préparer (le décor habituel est gardé) : " + e);
                Clear();
                return false;
            }
        }

        private static List<int>[] Neighbours(ModelMap map)
        {
            var n = new List<int>[map.Rooms.Length];
            for (int i = 0; i < n.Length; i++) n[i] = new List<int>();
            foreach (ModelMap.Passage p in map.Passages)
            {
                if (p.A < 0 || p.B < 0 || p.A >= n.Length || p.B >= n.Length) continue;
                n[p.A].Add(p.B);
                n[p.B].Add(p.A);
            }
            return n;
        }

        private T Keep<T>(T o) where T : UnityEngine.Object { _assets.Add(o); return o; }

        /// <summary>Matériau opaque aux couleurs des sommets (écrit la profondeur).</summary>
        private Material Opaque(string name, float cull, float bias)
        {
            Shader sh = Shader.Find("Hidden/Internal-Colored");
            if (sh == null) throw new InvalidOperationException("Shader 'Hidden/Internal-Colored' introuvable.");
            var m = Keep(new Material(sh) { name = name });
            m.SetFloat("_ZWrite", 1f);
            m.SetFloat("_ZTest", 4f);
            m.SetFloat("_Cull", cull);
            m.SetFloat("_SrcBlend", 1f);
            m.SetFloat("_DstBlend", 0f);
            if (m.HasProperty("_ZBias")) m.SetFloat("_ZBias", bias);
            m.SetColor("_Color", U.Col(1f, 1f, 1f, 1f));
            m.renderQueue = 2000;
            return m;
        }

        private Material Painted(string name, Texture tex)
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (sh == null) throw new InvalidOperationException("Shader 'Sprites/Default' introuvable.");
            var m = Keep(new Material(sh) { name = name });
            if (tex != null) m.mainTexture = tex;
            return m;
        }

        private Texture2D LoadTexture(string file, bool repeat) => Keep(Skins.Load(Skins.Map, file, repeat));

        /// <summary>Matériaux d'une matière : éclairée, dans l'ombre, écran allumé.</summary>
        private Material[] Skin(string name)
        {
            if (_skins.TryGetValue(name, out Material[] m)) return m;
            Texture2D tex = LoadTexture(name + ".jpg", true);
            m = new[] { Painted("AU3D_M_" + name, tex), Painted("AU3D_MS_" + name, tex), Painted("AU3D_ME_" + name, tex) };
            _skins[name] = m;
            return m;
        }

        private GameObject NewObject(string name, Transform parent, Mesh mesh, Material[] mats, int order, out MeshRenderer r)
        {
            var go = new GameObject(name) { layer = _layer };
            go.transform.SetParent(parent, false);
            U.SetMesh(go.AddComponent<MeshFilter>(), mesh);
            r = go.AddComponent<MeshRenderer>();
            SetMaterials(r, mats);
            r.sortingOrder = order;
            return go;
        }

        private static void SetMaterials(MeshRenderer r, Material[] mats)
        {
            if (mats.Length == 1) r.sharedMaterial = mats[0];
            else r.sharedMaterials = mats;
        }

        private void CreateObjects(Transform parent)
        {
            try { _linear = QualitySettings.activeColorSpace == ColorSpace.Linear; } catch { _linear = false; }
            _root = new GameObject("AU3D_CarteModelisee") { layer = _layer };
            _root.transform.SetParent(parent, false);
            _mirrorRoot = new GameObject("AU3D_Reflets") { layer = _layer };
            _mirrorRoot.transform.SetParent(_root.transform, false);
            _mirrorRoot.transform.localScale = U.V3(1f, 1f, -1f);

            _solidLit = Opaque("AU3D_C", 0f, 1f);
            _solidDim = Opaque("AU3D_CS", 0f, 1f);
            _screenBase = Opaque("AU3D_CE", 0f, 1f);
            _lampMat = Opaque("AU3D_Lampe", 0f, 1f);
            _glassLit = Painted("AU3D_Verre", null);
            _glassDim = Painted("AU3D_VerreS", null);
            Material floorShadow = Painted("AU3D_OmbresSol", LoadTexture("ombres.png", false));
            bool ink = ModConfig.BlackOutlines.Value;

            foreach (ModelMap.Chunk c in _map.Chunks)
            {
                if (c.Tris.Length == 0) continue;
                if (c.Kind == ModelMap.Ink)
                {
                    if (!ink) continue;
                    // Coque un peu plus grande que le meuble : on n'en voit que l'intérieur (faces tournées vers la caméra cachées).
                    if (_ink == null) _ink = Opaque("AU3D_Trait", 2f, 0f);
                    CreatePart(c, "AU3D_Trait", new[] { _ink }, null, 0, false).State = Fixed;
                    continue;
                }
                if (_linear) ToLinear(c);
                Material[] skin = c.Texture >= 0 ? Skin(_map.Textures[c.Texture]) : null;
                switch (c.Kind)
                {
                    case ModelMap.Glass:
                        CreatePart(c, "AU3D_Verre", new[] { _glassLit }, new[] { _glassDim }, OrderGlass, true);
                        break;
                    case ModelMap.Lamp:
                        CreatePart(c, "AU3D_Lampe", new[] { _lampMat }, null, 0, false).State = Fixed;
                        break;
                    case ModelMap.Floor:
                        if (skin == null) goto default;
                        CreatePart(c, "AU3D_Sol", new[] { skin[0] }, new[] { skin[1] }, OrderFloor, true);
                        CreateFloorShadow(c, floorShadow);
                        break;
                    default:
                        if (c.Own)
                            CreatePart(c, "AU3D_Ecran", skin != null ? new[] { _screenBase, skin[2] } : new[] { _screenBase }, null, OrderSkin, false).State = Fixed;
                        else
                            CreatePart(c, "AU3D_Decor", skin != null ? new[] { _solidLit, skin[0] } : new[] { _solidLit },
                                       skin != null ? new[] { _solidDim, skin[1] } : new[] { _solidDim }, OrderSkin, true);
                        break;
                }
            }
        }

        private Part CreatePart(ModelMap.Chunk c, string name, Material[] lit, Material[] dim, int order, bool dynamic)
        {
            int n = c.X.Length;
            var part = new Part { C = c, LitSet = lit, DimSet = dim ?? lit, Colors = new ColorBuffer(n) };
            var mesh = Keep(new Mesh { name = name });
            part.Mesh = mesh;
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            var verts = new Vector3[n];
            for (int i = 0; i < n; i++) verts[i] = U.V3(c.X[i], c.Y[i], -c.Z[i]); // « haut » = -Z dans le monde du jeu
            mesh.vertices = verts;
            if (c.Texture >= 0)
            {
                var uv = new Vector2[n];
                for (int i = 0; i < n; i++) uv[i] = U.V2(c.U[i], c.V[i]);
                mesh.uv = uv;
            }
            PaintFlat(part);
            mesh.colors32 = part.Colors.Flush();
            mesh.triangles = c.Tris;
            mesh.RecalculateBounds();
            if (dynamic) mesh.MarkDynamic();
            part.Go = NewObject(name, _root.transform, mesh, lit, order, out part.Renderer);
            _parts.Add(part);
            // ces tableaux ne servent plus
            c.U = c.V = c.Z = null;
            c.Tris = null;
            c.Group = null;
            if (!dynamic) c.R = c.G = c.B = null;
            return part;
        }

        /// <summary>Ombres fines des sols : une image noire plus ou moins opaque, posée sur le sol.</summary>
        private void CreateFloorShadow(ModelMap.Chunk c, Material mat)
        {
            int n = c.X.Length;
            var mesh = Keep(new Mesh { name = "AU3D_OmbreSol" });
            if (n > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            // le maillage du sol a déjà servi : mêmes sommets, mêmes triangles
            Mesh floor = _parts[_parts.Count - 1].Mesh;
            mesh.vertices = floor.vertices;
            var uv = new Vector2[n];
            for (int i = 0; i < n; i++) uv[i] = U.V2(c.ShadowU[i], c.ShadowV[i]);
            mesh.uv = uv;
            mesh.triangles = floor.triangles;
            mesh.RecalculateBounds();
            NewObject("AU3D_OmbreSol", _root.transform, mesh, new[] { mat }, OrderShadow, out _);
            c.ShadowU = c.ShadowV = null;
        }

        private static void ToLinear(ModelMap.Chunk c)
        {
            for (int i = 0; i < c.R.Length; i++) { c.R[i] = Lin(c.R[i]); c.G[i] = Lin(c.G[i]); c.B[i] = Lin(c.B[i]); }
            static byte Lin(byte v) => U.ToByte(MathF.Pow(v / 255f, 2.2f));
        }

        private float Shade(float level) => _linear ? MathF.Pow(level, 2.2f) : level;

        public void Clear()
        {
            _shown = false;
            ClearProps();
            U.SafeDestroy(_root);
            _root = _mirrorRoot = null;
            foreach (UnityEngine.Object o in _assets) U.SafeDestroy(o);
            _assets.Clear();
            _parts.Clear();
            _skins.Clear();
            _ink = null;
            _glowGo = null;
            _glowMesh = null;
            _map = null;
            _dirty = true;
            _lastX = float.NaN;
            _dimLevel = _screenLevel = _lampLevel = -1f;
            Summary = "(aucun modèle)";
        }

        /// <summary>Montre ou cache ce décor.</summary>
        public void Show(bool on)
        {
            if (!Ready) on = false;
            if (on == _shown) return;
            _shown = on;
            _dirty = true;
            try { _root.SetActive(on); } catch { /* ignoré */ }
        }

        // ------------------------------------------------------------------ chaque image

        /// <summary>Met à jour la lumière, les reflets et tout ce qui bouge. « v » : vision du joueur ; « cam » : caméra 3D.</summary>
        public void Update(in VisionParams v, in ModelCamera cam, WallSystem walls, float dt)
        {
            if (!_shown || _map == null) return;
            // Plus le rayon de vision est court (sabotage des lumières), plus la carte s'assombrit et ses lampes s'éteignent.
            float want = v.Full ? 1f : M.Clamp01((v.Radius - 1.2f) / 2.4f);
            _lightsOn = _dirty ? want : _lightsOn + (want - _lightsOn) * (1f - MathF.Exp(-dt * 6f));
            if (MathF.Abs(_lightsOn - want) < 0.004f) _lightsOn = want;
            UpdateLevels(v.Full);
            UpdateFalloff(v);
            UpdateMirrors(cam);
            UpdateColors(v, cam);
            UpdateGlow(v, cam, walls, dt);
            UpdateDoors(v, dt);
            UpdateVents(v);
            UpdateMarks(cam, dt);
            _dirty = false;
        }

        /// <summary>Lumière d'une zone à la distance d du joueur (1 = en pleine vision).</summary>
        private float LevelAt(in VisionParams v, float x, float y)
        {
            if (v.Full) return 1f;
            float dx = x - v.Cx, dy = y - v.Cy;
            return M.VisionBrightness(MathF.Sqrt(dx * dx + dy * dy), v.Radius, false, _dimLevel, 1e8f, 2e8f);
        }

        private void UpdateLevels(bool full)
        {
            float dim = full ? 1f : M.Lerp(0.09f, 0.60f, _lightsOn), screen = M.Lerp(0.70f, 1f, _lightsOn), lamp = M.Lerp(0.10f, 1f, _lightsOn);
            if (MathF.Abs(dim - _dimLevel) > 0.002f)
            {
                _dimLevel = dim;
                Color c = Grey(dim);
                _solidDim.SetColor("_Color", c);
                _glassDim.SetColor("_Color", c);
                foreach (Material[] m in _skins.Values) m[1].SetColor("_Color", c);
            }
            if (MathF.Abs(screen - _screenLevel) > 0.002f)
            {
                _screenLevel = screen;
                Color c = Grey(screen);
                _screenBase.SetColor("_Color", c);
                foreach (Material[] m in _skins.Values) m[2].SetColor("_Color", c);
            }
            if (MathF.Abs(lamp - _lampLevel) > 0.002f)
            {
                _lampLevel = lamp;
                _lampMat.SetColor("_Color", Grey(lamp));
            }

            Color Grey(float level) { float g = Shade(level); return U.Col(g, g, g, 1f); }
        }

        private float _falloffScale, _inner, _outer;

        /// <summary>Lumière selon le carré de la distance au joueur : table toute prête (évite une racine carrée par sommet).</summary>
        private void UpdateFalloff(in VisionParams v)
        {
            _inner = v.Radius * 0.8f;
            _outer = v.Radius * 1.05f + 0.15f;
            _falloffScale = Steps / MathF.Max(0.01f, _outer * _outer);
            if (v.Full) { for (int i = 0; i <= Steps; i++) _falloff[i] = 256; return; }
            for (int i = 0; i <= Steps; i++)
                _falloff[i] = (int)(256f * Shade(M.VisionBrightness(MathF.Sqrt(i / _falloffScale), v.Radius, false, _dimLevel, 1e8f, 2e8f)) + 0.5f);
        }

        private void UpdateColors(in VisionParams v, in ModelCamera cam)
        {
            bool moved = _dirty || float.IsNaN(_lastX) || MathF.Abs(v.Cx - _lastX) > 0.012f || MathF.Abs(v.Cy - _lastY) > 0.012f
                         || MathF.Abs(v.Radius - _lastRadius) > 0.004f || v.Full != _lastFull || MathF.Abs(_dimLevel - _lastDim) > 0.002f;
            if (moved) { _lastX = v.Cx; _lastY = v.Cy; _lastRadius = v.Radius; _lastFull = v.Full; _lastDim = _dimLevel; }
            BuildClearTable(cam);
            foreach (Part p in _parts)
            {
                if (p.State == Fixed) continue;
                bool glossy = p.C.Kind == ModelMap.Floor && _mirrorRoom[p.C.Room] && _map.Rooms[p.C.Room].Shine > 0.001f;
                if (glossy) { PaintFloor(p, v, cam); continue; }
                if (!moved && !p.Glossy) continue;
                p.Glossy = false;
                ModelMap.Chunk c = p.C;
                int want = Lit;
                if (!v.Full)
                {
                    float fx = MathF.Max(MathF.Abs(c.MinX - v.Cx), MathF.Abs(c.MaxX - v.Cx)), fy = MathF.Max(MathF.Abs(c.MinY - v.Cy), MathF.Abs(c.MaxY - v.Cy));
                    if (fx * fx + fy * fy > _inner * _inner)
                        want = WallGeometry.DistanceToBox(v.Cx, v.Cy, c.MinX, c.MinY, c.MaxX, c.MaxY) >= _outer ? Dim : Mixed;
                }
                if (want == Mixed) PaintMixed(p, v);
                else if (p.State != Lit && p.State != Dim) { PaintFlat(p); p.Mesh.colors32 = p.Colors.Flush(); }
                SetState(p, want);
            }
        }

        private static void SetState(Part p, int state)
        {
            bool dim = state == Dim, was = p.State == Dim;
            p.State = state;
            if (dim == was) return;
            SetMaterials(p.Renderer, dim ? p.DimSet : p.LitSet);
            if (p.MirrorRenderer != null) SetMaterials(p.MirrorRenderer, dim ? p.DimSet : p.LitSet);
        }

        private const int GlassAlpha = 70;

        private static void PaintFlat(Part p)
        {
            ModelMap.Chunk c = p.C;
            int[] d = p.Colors.Data;
            int a = (c.Kind == ModelMap.Glass ? GlassAlpha : 255) << 24;
            for (int i = 0; i < d.Length; i++) d[i] = c.R[i] | (c.G[i] << 8) | (c.B[i] << 16) | a;
        }

        private void PaintMixed(Part p, in VisionParams v)
        {
            ModelMap.Chunk c = p.C;
            int[] d = p.Colors.Data;
            float[] x = c.X, y = c.Y;
            byte[] r = c.R, g = c.G, b = c.B;
            float cx = v.Cx, cy = v.Cy, k = _falloffScale;
            int a = (c.Kind == ModelMap.Glass ? GlassAlpha : 255) << 24;
            for (int i = 0; i < d.Length; i++)
            {
                float dx = x[i] - cx, dy = y[i] - cy, q = (dx * dx + dy * dy) * k;
                int l = _falloff[q < Steps ? (int)q : Steps];
                d[i] = (r[i] * l >> 8) | ((g[i] * l >> 8) << 8) | ((b[i] * l >> 8) << 16) | a;
            }
            p.Mesh.colors32 = p.Colors.Flush();
        }

        // ------------------------------------------------------------------ reflets du sol

        private const float MirrorReach = 20f, ClearReach = 24f;
        private readonly List<int> _queue = new List<int>();
        private readonly bool[] _seen = new bool[256];
        private readonly byte[] _hops = new byte[256];

        private static bool ReflectionsWanted()
        {
            switch (ModConfig.FloorReflections.Value)
            {
                case ToggleMode.Always: return true;
                case ToggleMode.Never: return false;
                default: return !Platform.IsMobile;
            }
        }

        /// <summary>
        /// Reflets : le sol laisse voir, un peu, une copie retournée des salles proches. Seules celles que l'on peut apercevoir
        /// d'ici (deux passages au plus) sont dessinées une seconde fois.
        /// </summary>
        private void UpdateMirrors(in ModelCamera cam)
        {
            int rooms = _map.Rooms.Length;
            Array.Clear(_seen, 0, rooms);
            int start = _map.RoomAt(cam.X, cam.Y, 2f);
            if (start >= 0)
            {
                _queue.Clear();
                _queue.Add(start);
                _seen[start] = true;
                _hops[start] = 0;
                for (int i = 0; i < _queue.Count; i++)
                {
                    int r = _queue[i];
                    if (_hops[r] >= 2) continue;
                    foreach (int n in _neighbours[r])
                    {
                        ModelMap.Room room = _map.Rooms[n];
                        if (_seen[n] || WallGeometry.DistanceToBox(cam.X, cam.Y, room.MinX, room.MinY, room.MaxX, room.MaxY) > MirrorReach) continue;
                        _seen[n] = true;
                        _hops[n] = (byte)(_hops[r] + 1);
                        _queue.Add(n);
                    }
                }
            }
            Array.Copy(_seen, _near, rooms);
            if (!ReflectionsWanted()) Array.Clear(_seen, 0, rooms);
            bool changed = false;
            for (int i = 0; i < rooms; i++) changed |= _mirrorRoom[i] != _seen[i];
            if (!changed) return;
            Array.Copy(_seen, _mirrorRoom, rooms);
            foreach (Part p in _parts)
            {
                ModelMap.Chunk c = p.C;
                if (c.Kind == ModelMap.Floor || c.Kind == ModelMap.Ink || c.Kind == ModelMap.Glass || _map.Rooms[c.Room].Pit) continue;
                bool on = _mirrorRoom[c.Room];
                if (p.Mirror == null)
                {
                    if (!on) continue;
                    p.Mirror = NewObject(p.Go.name + "_Reflet", _mirrorRoot.transform, p.Mesh, p.State == Dim ? p.DimSet : p.LitSet, OrderMirror, out p.MirrorRenderer);
                }
                if (p.Mirror.activeSelf != on) p.Mirror.SetActive(on);
            }
        }

        private float _clearHeight = float.NaN;

        /// <summary>Part du regard qui se reflète sur une surface polie, selon le carré de la distance à la caméra (Schlick).</summary>
        private void BuildClearTable(in ModelCamera cam)
        {
            float h = MathF.Max(0.05f, cam.Z);
            if (MathF.Abs(h - _clearHeight) < 0.004f) return;
            _clearHeight = h;
            for (int i = 0; i <= Steps; i++)
            {
                float d2 = i * (ClearReach * ClearReach / Steps), cos = h / MathF.Sqrt(h * h + d2), q = 1f - cos, q2 = q * q;
                _clear[i] = U.ToByte(q2 * q2 * q);
            }
        }

        /// <summary>Sol brillant : plus on le regarde de loin, plus il laisse voir le reflet (il devient un peu transparent).</summary>
        private void PaintFloor(Part p, in VisionParams v, in ModelCamera cam)
        {
            ModelMap.Chunk c = p.C;
            int[] d = p.Colors.Data;
            float[] x = c.X, y = c.Y;
            byte[] r = c.R, g = c.G, b = c.B;
            float cx = v.Cx, cy = v.Cy, k = _falloffScale, ex = cam.X, ey = cam.Y, k2 = Steps / (ClearReach * ClearReach);
            float shine = _map.Rooms[c.Room].Shine;
            int low = (int)(shine * 256f), high = (int)((1f - shine) * 0.6f * 256f);
            for (int i = 0; i < d.Length; i++)
            {
                float dx = x[i] - cx, dy = y[i] - cy, q = (dx * dx + dy * dy) * k;
                int l = _falloff[q < Steps ? (int)q : Steps];
                float gx = x[i] - ex, gy = y[i] - ey, q2 = (gx * gx + gy * gy) * k2;
                int mirror = low + (high * _clear[q2 < Steps ? (int)q2 : Steps] >> 8);
                int a = 255 - (mirror > 230 ? 230 : mirror);
                d[i] = (r[i] * l >> 8) | ((g[i] * l >> 8) << 8) | ((b[i] * l >> 8) << 16) | (a << 24);
            }
            p.Mesh.colors32 = p.Colors.Flush();
            p.Glossy = true;
            SetState(p, Mixed);
        }

        // ------------------------------------------------------------------ halos des lampes

        private GameObject _glowGo;
        private Mesh _glowMesh;
        private float[] _glowLevel;
        private ColorBuffer _glowColors;
        private Vector3[] _glowVerts;
        private int _glowTurn;
        private const int GlowSides = 14, GlowMax = 40;

        /// <summary>Halo autour des lampes allumées proches, comme l'éblouissement d'un vrai plafonnier.</summary>
        private void UpdateGlow(in VisionParams v, in ModelCamera cam, WallSystem walls, float dt)
        {
            bool on = ModConfig.LampGlow.Value && _lampLevel > 0.2f && _map.Lamps.Length > 0;
            if (!on)
            {
                if (_glowGo != null && _glowGo.activeSelf) _glowGo.SetActive(false);
                return;
            }
            const int per = GlowSides + 1;
            if (_glowGo == null)
            {
                Material m = Opaque("AU3D_Halo", 0f, 0f);
                m.SetFloat("_ZWrite", 0f);
                m.SetFloat("_ZTest", 8f);    // toujours visible : la lampe est vérifiée à part, et un halo déborde de tout
                m.SetFloat("_SrcBlend", 5f); // s'ajoute à l'image, dosé par l'opacité
                m.SetFloat("_DstBlend", 1f);
                m.renderQueue = 3000;
                _glowMesh = Keep(new Mesh { name = "AU3D_Halos" });
                _glowVerts = new Vector3[GlowMax * per];
                _glowColors = new ColorBuffer(GlowMax * per);
                var tris = new int[GlowMax * GlowSides * 3];
                int t = 0;
                for (int k = 0; k < GlowMax; k++)
                    for (int s = 0; s < GlowSides; s++)
                    {
                        tris[t++] = k * per;
                        tris[t++] = k * per + 1 + s;
                        tris[t++] = k * per + 1 + (s + 1) % GlowSides;
                    }
                _glowMesh.vertices = _glowVerts;
                _glowMesh.colors32 = _glowColors.Flush();
                _glowMesh.triangles = tris;
                _glowMesh.MarkDynamic();
                _glowGo = NewObject("AU3D_Halos", _root.transform, _glowMesh, new[] { m }, OrderGlow, out _);
                _glowLevel = new float[_map.Lamps.Length];
            }
            if (!_glowGo.activeSelf) _glowGo.SetActive(true);

            // axes de l'écran
            float rx = cam.Fy, ry = -cam.Fx, rl = MathF.Max(1e-4f, MathF.Sqrt(rx * rx + ry * ry));
            rx /= rl; ry /= rl;
            float ux = ry * cam.Fz, uy = -rx * cam.Fz, uz = rx * cam.Fy - ry * cam.Fx;
            _glowTurn = (_glowTurn + 1) & 3;
            int n = 0;
            for (int i = 0; i < _map.Lamps.Length && n < GlowMax; i++)
            {
                ModelMap.LampInfo l = _map.Lamps[i];
                float dx = l.X - cam.X, dy = l.Y - cam.Y, dz = l.Z - cam.Z, dist = MathF.Sqrt(dx * dx + dy * dy + dz * dz);
                bool seen = dist < 15f && dx * cam.Fx + dy * cam.Fy + dz * cam.Fz > 0.1f;
                if (!seen) { _glowLevel[i] = 0f; continue; }
                if ((i & 3) == _glowTurn || _dirty)
                {
                    // cachée par un mur, ou par une poutre du plafond
                    bool clear = !walls.LineBlocked(cam.X, cam.Y, l.X, l.Y) && !_map.HighBlocked(cam.X, cam.Y, cam.Z, l.X, l.Y, l.Z - 0.03f, _near);
                    float goal = clear ? 1f : 0f;
                    _glowLevel[i] = _dirty ? goal : _glowLevel[i] + (goal - _glowLevel[i]) * (1f - MathF.Exp(-dt * 40f));
                }
                float level = _glowLevel[i] * _lampLevel * LevelAt(v, l.X, l.Y) * M.Clamp01((15f - dist) / 5f);
                if (level < 0.02f) continue;
                // la lampe est au plafond : vue presque à plat, son halo s'écrase
                float size = 0.30f + 0.5f * MathF.Max(l.W, l.D), flat = 0.45f + 0.55f * MathF.Abs(dz) / dist;
                int at = n * per;
                float px = l.X - dx / dist * 0.05f, py = l.Y - dy / dist * 0.05f, pz = l.Z - 0.02f;
                _glowVerts[at] = U.V3(px, py, -pz);
                int r = (int)(255f * l.R), g = (int)(255f * l.G), b = (int)(255f * l.B);
                _glowColors.Data[at] = ColorBuffer.Pack(r, g, b, (int)(95f * level));
                for (int s = 0; s < GlowSides; s++)
                {
                    float a = 2f * MathF.PI * s / GlowSides, u = MathF.Cos(a) * size, w = MathF.Sin(a) * size * flat;
                    _glowVerts[at + 1 + s] = U.V3(px + rx * u + ux * w, py + ry * u + uy * w, -(pz + uz * w));
                    _glowColors.Data[at + 1 + s] = ColorBuffer.Pack(r, g, b, 0);
                }
                n++;
            }
            for (int k = n * per; k < _glowVerts.Length; k++) _glowVerts[k] = U.V3(cam.X, cam.Y, -cam.Z);
            _glowMesh.vertices = _glowVerts;
            _glowMesh.colors32 = _glowColors.Flush();
            _glowMesh.RecalculateBounds();
        }

        // ------------------------------------------------------------------ pour le reste du mod

        /// <summary>Teinte à donner à un personnage selon la lumière de l'endroit (proche du blanc : ses couleurs restent lisibles).</summary>
        public void CharacterLight(float x, float y, out float r, out float g, out float b)
        {
            r = g = b = 1f;
            if (!_shown || _map == null) return;
            _map.LightAt(x, y, out r, out g, out b);
            float top = MathF.Max(0.05f, MathF.Max(r, MathF.Max(g, b)));
            float level = 0.50f + 0.55f * MathF.Sqrt(top) * M.Lerp(0.65f, 1f, _lightsOn);
            if (level > 1f) level = 1f;
            const float hue = 0.6f; // on garde un peu de la teinte de la lampe, pas toute
            r = level * (1f - hue + hue * r / top);
            g = level * (1f - hue + hue * g / top);
            b = level * (1f - hue + hue * b / top);
        }
    }
}
