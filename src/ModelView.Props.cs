using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Bouche d'aération du jeu : sa place et son dessin animé.</summary>
    internal struct VentInfo { public float X, Y; public SpriteRenderer Image; }

    /// <summary>Porte du jeu : sa collision (active = fermée) et le bord au sol du passage qu'elle barre.</summary>
    internal struct DoorInfo { public Collider2D Col; public float X0, Y0, X1, Y1; }

    /// <summary>Carte modélisée : portes coulissantes, bouches d'aération et objets à utiliser, qui suivent l'état du jeu.</summary>
    internal sealed partial class ModelView
    {
        // ------------------------------------------------------------------ portes

        private sealed class Door
        {
            public Collider2D Col;
            public GameObject Go, Mirror;
            public Transform Left, Right, MirrorLeft, MirrorRight;
            public int RoomA = -1, RoomB = -1;
            public Mesh Mesh;
            public ColorBuffer Colors;
            public float X, Y, Half, Open = 1f, Level = -1f;
            public float R, G, B;
        }

        private readonly List<Door> _doors = new List<Door>();
        private const float DoorThick = 0.07f;

        private void BuildDoors(MonoBehaviour mapRoot, WallSystem walls)
        {
            var found = new List<DoorInfo>();
            walls.CollectDoors(mapRoot, found);
            if (found.Count == 0) return;
            Material skin = Painted("AU3D_M_porte", LoadTexture("porte.jpg", false));
            foreach (DoorInfo d in found)
            {
                float x0 = d.X0, y0 = d.Y0, x1 = d.X1, y1 = d.Y1, mx = (x0 + x1) * 0.5f, my = (y0 + y1) * 0.5f;
                bool across = MathF.Abs(x1 - x0) >= MathF.Abs(y1 - y0);
                // le passage du modèle le plus proche, dans le même sens
                float best = 1.6f;
                int roomA = -1, roomB = -1;
                foreach (ModelMap.Passage p in _map.Passages)
                {
                    if (MathF.Abs(p.X1 - p.X0) >= MathF.Abs(p.Y1 - p.Y0) != across) continue;
                    float dx = (p.X0 + p.X1) * 0.5f - mx, dy = (p.Y0 + p.Y1) * 0.5f - my, dist = MathF.Sqrt(dx * dx + dy * dy);
                    if (dist >= best) continue;
                    best = dist;
                    x0 = p.X0; y0 = p.Y0; x1 = p.X1; y1 = p.Y1;
                    roomA = p.A; roomB = p.B;
                }
                float ux = x1 - x0, uy = y1 - y0, len = MathF.Sqrt(ux * ux + uy * uy);
                if (len < 0.2f) continue;
                ux /= len; uy /= len;
                var door = new Door { Col = d.Col, X = (x0 + x1) * 0.5f, Y = (y0 + y1) * 0.5f, Half = len * 0.5f, RoomA = roomA, RoomB = roomB };
                door.Mesh = LeafMesh(out door.Colors);
                door.Go = Group("AU3D_Porte3D", _root.transform);
                door.Left = Leaf(door.Go, x0, y0, ux, uy, OrderSkin);
                door.Right = Leaf(door.Go, x1, y1, -ux, -uy, OrderSkin);
                door.Mirror = Group("AU3D_Porte3D_Reflet", _mirrorRoot.transform); // cache aussi le reflet de la salle d'après
                door.MirrorLeft = Leaf(door.Mirror, x0, y0, ux, uy, OrderMirror);
                door.MirrorRight = Leaf(door.Mirror, x1, y1, -ux, -uy, OrderMirror);
                _map.LightAt(door.X, door.Y, out door.R, out door.G, out door.B);
                _doors.Add(door);

                GameObject Group(string name, Transform parent)
                {
                    var go = new GameObject(name) { layer = _layer };
                    go.transform.SetParent(parent, false);
                    go.SetActive(false);
                    return go;
                }

                Transform Leaf(GameObject group, float x, float y, float dx, float dy, int order)
                {
                    GameObject go = NewObject("AU3D_Battant", group.transform, door.Mesh, new[] { _solidLit, skin }, order, out _);
                    go.transform.localPosition = U.V3(x, y, 0f);
                    // tourne autour de la verticale : l'axe X du battant suit le passage
                    float a = MathF.Atan2(dy, dx) * 0.5f;
                    go.transform.localRotation = U.Quat(0f, 0f, MathF.Sin(a), MathF.Cos(a));
                    return go.transform;
                }
            }
        }

        /// <summary>Battant : x de 0 à 1 (largeur, mise à l'échelle ensuite), hauteur des passages, tranche du bout comprise.</summary>
        private Mesh LeafMesh(out ColorBuffer colors)
        {
            const float h = ModelMap.DoorHeight, t = DoorThick * 0.5f;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tris = new List<int>();
            for (int side = -1; side <= 1; side += 2)
            {
                Add(0f, side * t, 0f, 0f); Add(1f, side * t, 0f, 1f); Add(1f, side * t, h, 1f); Add(0f, side * t, h, 0f);
                Quad();
            }
            Add(1f, -t, 0f, 0f); Add(1f, t, 0f, 0.01f); Add(1f, t, h, 0.01f); Add(1f, -t, h, 0f);
            Quad();
            var mesh = Keep(new Mesh { name = "AU3D_Battant" });
            mesh.vertices = v.ToArray();
            mesh.uv = uv.ToArray();
            colors = new ColorBuffer(v.Count);
            mesh.colors32 = colors.Flush();
            mesh.triangles = tris.ToArray();
            mesh.RecalculateBounds();
            return mesh;

            void Add(float x, float y, float z, float u) { v.Add(U.V3(x, y, -z)); uv.Add(U.V2(u, z / h)); }
            void Quad() { int k = v.Count - 4; tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k); tris.Add(k + 2); tris.Add(k + 3); }
        }

        private void UpdateDoors(in VisionParams v, float dt)
        {
            foreach (Door d in _doors)
            {
                bool closed;
                try { closed = U.Alive(d.Col) && d.Col.enabled && d.Col.gameObject.activeInHierarchy && !d.Col.isTrigger; }
                catch { closed = false; }
                float goal = closed ? 0f : 1f;
                bool mirror = d.Open < 0.999f && (d.RoomA >= 0 && _mirrorRoom[d.RoomA] || d.RoomB >= 0 && _mirrorRoom[d.RoomB]);
                if (d.Mirror.activeSelf != mirror) d.Mirror.SetActive(mirror);
                if (d.Open == goal && !closed && !_dirty) continue;
                d.Open = _dirty ? goal : d.Open + M.Clamp(goal - d.Open, -dt * 4.5f, dt * 4.5f); // un peu moins d'un quart de seconde
                bool show = d.Open < 0.999f;
                if (d.Go.activeSelf != show) d.Go.SetActive(show);
                if (!show) continue;
                float w = d.Half * (1f - d.Open);
                d.Left.localScale = d.Right.localScale = d.MirrorLeft.localScale = d.MirrorRight.localScale = U.V3(w, 1f, 1f);
                float level = LevelAt(v, d.X, d.Y);
                if (MathF.Abs(level - d.Level) < 0.004f) continue;
                d.Level = level;
                float k = 255f * Shade(level);
                int c = ColorBuffer.Pack((int)(k * MathF.Min(1f, 0.25f + d.R)), (int)(k * MathF.Min(1f, 0.25f + d.G)), (int)(k * MathF.Min(1f, 0.25f + d.B)), 255);
                for (int i = 0; i < d.Colors.Data.Length; i++) d.Colors.Data[i] = c;
                d.Mesh.colors32 = d.Colors.Flush();
            }
        }

        // ------------------------------------------------------------------ dessins du jeu repris dans la 3D

        /// <summary>Double d'un dessin du jeu (conduit, console...) : même image, même matériau (donc même contour jaune).</summary>
        private sealed class Twin
        {
            public SpriteRenderer Src, Dst;
            public GameObject Go;
            public bool On;
            public float X, Y, R = 1f, G = 1f, B = 1f;
            // objets à utiliser
            public bool Always, OnWall;
            public float Bottom;
        }

        private readonly List<VentInfo> _vents = new List<VentInfo>();
        private readonly List<Twin> _ventTwins = new List<Twin>(), _marks = new List<Twin>();
        private int _markTurn;

        private Twin MakeTwin(SpriteRenderer src, string name, int order)
        {
            var t = new Twin { Src = src, Go = new GameObject(name) { layer = _layer } };
            t.Go.transform.SetParent(_root.transform, false);
            t.Dst = t.Go.AddComponent<SpriteRenderer>();
            t.Dst.sortingOrder = order;
            return t;
        }

        private static bool CopySprite(Twin t)
        {
            SpriteRenderer s = t.Src;
            if (!U.Alive(s) || s.sprite == null) return false;
            t.Dst.sprite = s.sprite;
            t.Dst.flipX = s.flipX;
            t.Dst.flipY = s.flipY;
            Material m = s.sharedMaterial;
            if (m != null) t.Dst.sharedMaterial = m;
            return true;
        }

        /// <summary>Les conduits du jeu, posés à plat sur le sol : leur animation et leur contour restent ceux du jeu.</summary>
        private void BuildVents()
        {
            foreach (VentInfo v in _vents)
            {
                if (v.Image == null) continue;
                Twin t = MakeTwin(v.Image, "AU3D_Conduit3D", OrderVent);
                Vector3 p = v.Image.transform.position;
                t.X = p.x; t.Y = p.y;
                t.Go.transform.localPosition = U.V3(p.x, p.y, -0.012f);
                t.Go.transform.localScale = v.Image.transform.lossyScale;
                _map.LightAt(v.X, v.Y, out t.R, out t.G, out t.B);
                _ventTwins.Add(t);
            }
        }

        private void UpdateVents(in VisionParams v)
        {
            foreach (Twin t in _ventTwins)
            {
                try
                {
                    if (!CopySprite(t)) { t.Dst.enabled = false; continue; }
                    float k = Shade(LevelAt(v, t.X, t.Y));
                    Color c = t.Src.color;
                    c.r *= k * MathF.Min(1f, 0.3f + t.R); c.g *= k * MathF.Min(1f, 0.3f + t.G); c.b *= k * MathF.Min(1f, 0.3f + t.B);
                    t.Dst.color = c;
                    t.Dst.enabled = t.Src.enabled && t.Src.gameObject.activeInHierarchy;
                }
                catch (Exception e) { Safe.Report("Conduit de la carte modélisée", e); }
            }
        }

        // ------------------------------------------------------------------ objets à utiliser

        /// <summary>
        /// Consoles des tâches et du vaisseau. Quand le jeu en entoure une de jaune (tâche à faire tout près), son dessin apparaît
        /// dans la 3D : sur le mur s'il y est accroché, sinon flottant au-dessus du meuble.
        /// </summary>
        private void BuildMarks(MonoBehaviour mapRoot)
        {
            var images = new List<(SpriteRenderer Image, bool Always)>();
            Game.CollectConsoles(mapRoot, images);
            foreach ((SpriteRenderer image, bool always) in images)
            {
                if (image == null) continue;
                Twin t = MakeTwin(image, "AU3D_Reperes", 60);
                t.Always = always;
                t.Go.SetActive(false);
                _marks.Add(t);
            }
        }

        private static bool Wanted(Twin t)
        {
            SpriteRenderer s = t.Src;
            if (!U.Alive(s) || !s.enabled || !s.gameObject.activeInHierarchy || s.sprite == null) return false;
            if (t.Always) return true;
            Material m = s.sharedMaterial;
            return m != null && m.HasProperty("_Outline") && m.GetFloat("_Outline") > 0.01f;
        }

        /// <summary>Où montrer ce dessin : à sa vraie hauteur sur le mur du fond, ou au-dessus du meuble qui est à cet endroit.</summary>
        private void Place(Twin t)
        {
            Bounds b = t.Src.bounds;
            Vector3 mn = b.min, mx = b.max;
            float cx = (mn.x + mx.x) * 0.5f, w = mx.x - mn.x, h = mx.y - mn.y;
            t.X = cx;
            t.OnWall = false;
            if (_map.RoomAt(cx, mn.y + 0.04f, 0f) < 0)
                for (float d = 0.03f; d < 1.6f; d += 0.03f)
                {
                    if (_map.RoomAt(cx, mn.y - d, 0f) < 0) continue;
                    t.OnWall = true;
                    t.Y = mn.y - d;
                    t.Bottom = d;
                    break;
                }
            if (!t.OnWall)
            {
                t.Y = mn.y + MathF.Min(0.5f * h, 0.3f);
                t.Bottom = MathF.Max(0.55f, _map.TopAt(cx, t.Y) + 0.12f);
            }
            Vector3 s = t.Src.transform.lossyScale;
            float k = t.OnWall ? MathF.Min(1f, 1.3f / MathF.Max(0.1f, h)) : MathF.Min(1f, 0.55f / MathF.Max(0.1f, MathF.Max(w, h)));
            t.Go.transform.localScale = U.V3(s.x * k, s.y * k, 1f);
            // le dessin est placé par son point d'attache : on garde l'écart entre ce point et le bas de l'image
            Vector3 p = t.Src.transform.position;
            t.R = (p.x - cx) * k;
            t.G = (p.y - mn.y) * k;
        }

        private void UpdateMarks(in ModelCamera cam, float dt)
        {
            _markTurn = (_markTurn + 1) & 7;
            for (int i = 0; i < _marks.Count; i++)
            {
                Twin t = _marks[i];
                if (!t.On && (i & 7) != _markTurn && !_dirty) continue;
                try
                {
                    bool on = Wanted(t);
                    if (on != t.On)
                    {
                        t.On = on;
                        if (on) Place(t);
                        t.Go.SetActive(on);
                    }
                    if (!on || !CopySprite(t)) continue;
                    t.Dst.color = t.Src.color;
                    float dx = t.X - cam.X, dy = t.Y - cam.Y, d = MathF.Sqrt(dx * dx + dy * dy);
                    if (t.OnWall)
                    {
                        // à plat contre le mur du fond (tourné vers le sud), comme sur le dessin du jeu
                        t.Go.transform.localPosition = U.V3(t.X + t.R, t.Y - 0.05f, -(t.Bottom + t.G));
                        t.Go.transform.localRotation = U.LookRotation(0f, 1f, 0f, 0f, 0f, -1f);
                    }
                    else
                    {
                        if (d < 0.05f) continue;
                        dx /= d; dy /= d;
                        float bob = 0.03f * MathF.Sin(Time.time * 2.4f + i);
                        t.Go.transform.localPosition = U.V3(t.X + dy * t.R, t.Y - dx * t.R, -(t.Bottom + t.G + bob));
                        t.Go.transform.localRotation = U.LookRotation(dx, dy, 0f, 0f, 0f, -1f);
                    }
                }
                catch (Exception e) { Safe.Report("Repère d'une console", e); }
            }
        }

        private void ClearProps()
        {
            _doors.Clear();
            _vents.Clear();
            _ventTwins.Clear();
            _marks.Clear();
        }
    }
}
