using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Corrections des formes 3D d'une carte, préparées et vérifiées dans Blender (blender/cartes/&lt;carte&gt;.json, intégré
    /// au mod ; réglage CorrectionsDesCartes). « retirer » enlève les morceaux faux d'une zone (couronne de plaques autour
    /// d'un tas de caisses, muret d'un moteur...), « prisme » (ou « bloc ») pose un volume qui suit un contour, peint avec
    /// le dessin du jeu (chaque coin reçoit son point du dessin en bas et en haut), « objet » pose un objet de la bibliothèque.
    /// Ces fichiers ne contiennent que des contours et des hauteurs : ils s'appliquent à la 3D construite à partir du jeu
    /// de chaque joueur. Un modèle de carte local (LoadModel) les contient déjà : ils ne s'appliquent alors pas.
    /// </summary>
    internal sealed partial class WallSystem
    {
        private static readonly string[] CorrectablePrefixes =
        {
            "AU3D_Wall", "AU3D_Mur", "AU3D_Face", "AU3D_DessusMur", "AU3D_Muret", "AU3D_Couvercle", "AU3D_Raccord",
            "AU3D_Obstacle", "AU3D_Tas",
            "AU3D_Meuble3D", // meuble modelé (et sa peau peinte) : remplacé par un volume peint quand sa forme ne va pas
        };

        /// <summary>Applique les corrections intégrées pour la carte en cours ; renvoie le nombre de corrections faites.</summary>
        private int ApplyCorrections(int layer)
        {
            if (!ModConfig.MapCorrections.Value) return 0;
            Stream s = typeof(WallSystem).Assembly.GetManifestResourceStream("AmongUs3D.Cartes." + Kind.ToString().ToLowerInvariant() + ".json");
            if (s == null) return 0;
            int count = 0, faces = 0;
            try
            {
                using (s)
                using (JsonDocument doc = JsonDocument.Parse(s))
                {
                    foreach (JsonElement c in doc.RootElement.GetProperty("corrections").EnumerateArray())
                    {
                        string type = c.GetProperty("type").GetString();
                        if (type == "retirer")
                        {
                            faces += RemoveInZone(Points(c.GetProperty("zone")), Number(c, "marge", 0f), Names(c, "collisions"),
                                                  Names(c, "morceaux"));
                            count++;
                        }
                        else if (type == "objet")
                        {
                            float[] e = c.TryGetProperty("echelle", out JsonElement ee) ? Floats(ee) : new[] { 1f, 1f, 1f };
                            float[] t = c.TryGetProperty("teinte", out JsonElement te) ? Floats(te) : null;
                            if (PlaceObject(c.GetProperty("modele").GetString(), Number(c, "x", 0f), Number(c, "y", 0f), Number(c, "angle", 0f),
                                            e, Number(c, "base", 0f), t, Number(c, "k", 1f), layer))
                                count++;
                        }
                        else if (type == "bloc" || type == "prisme")
                        {
                            // « bloc » : contour peint en entier ; « prisme » : coins du sol et points du dessin en bas / en haut
                            List<(float X, float Y)> sol = Points(c.GetProperty(c.TryGetProperty("sol", out _) ? "sol" : "contour"));
                            List<(float X, float Y)> bas = c.TryGetProperty("dessin_bas", out JsonElement db) ? Points(db) : null;
                            List<(float X, float Y)> haut = c.TryGetProperty("dessin_haut", out JsonElement dh) ? Points(dh) : null;
                            float[] cotes = c.TryGetProperty("cotes", out JsonElement ce) ? Floats(ce) : null;
                            // « dessin » : « complet » = la carte entière (avec les consoles et les objets à part), sinon le sol seul
                            bool complet = c.TryGetProperty("dessin", out JsonElement de) && de.ValueKind == JsonValueKind.String &&
                                           de.GetString() == "complet";
                            if (AddPrism(c.GetProperty("nom").GetString(), sol, bas, haut, Number(c, "base", 0f), Number(c, "hauteur", 1f),
                                         Number(c, "k", 1f), cotes, layer, complet))
                                count++;
                        }
                        else if (type == "sol")
                        {
                            float[] d = c.TryGetProperty("decalage", out JsonElement dd) ? Floats(dd) : new[] { 0f, 0f };
                            // « couleur_de » : la couleur d'un seul point du dessin couvre toute la zone (sol fait d'aplats,
                            // comme le violet de Polus) ; sinon le sol pris à côté (« decalage »), bord fondu
                            float[] p = c.TryGetProperty("couleur_de", out JsonElement pe) ? Floats(pe) : null;
                            string nom = c.GetProperty("nom").GetString();
                            List<(float X, float Y)> zone = Points(c.GetProperty("zone"));
                            if (p != null && p.Length >= 2 ? AddFlatPatch(nom, zone, p[0], p[1], layer)
                                                            : AddFloorPatch(nom, zone, d.Length > 0 ? d[0] : 0f, d.Length > 1 ? d[1] : 0f, layer))
                                count++;
                        }
                    }
                }
            }
            catch (Exception e)
            {
                AmongUs3DPlugin.Logger.LogWarning("Corrections de la carte illisibles : " + e.Message);
            }
            _lightDirty = true;
            if (count > 0) AmongUs3DPlugin.Logger.LogInfo($"Corrections de la carte : {count} appliquées ({faces} faces retirées).");
            return count;
        }

        private static List<(float X, float Y)> Points(JsonElement a)
        {
            var list = new List<(float, float)>();
            foreach (JsonElement p in a.EnumerateArray()) list.Add(((float)p[0].GetDouble(), (float)p[1].GetDouble()));
            return list;
        }

        private static float[] Floats(JsonElement a)
        {
            var list = new List<float>();
            foreach (JsonElement v in a.EnumerateArray()) list.Add((float)v.GetDouble());
            return list.ToArray();
        }

        private static float Number(JsonElement c, string name, float fallback) =>
            c.TryGetProperty(name, out JsonElement v) ? (float)v.GetDouble() : fallback;

        private static HashSet<string> Names(JsonElement c, string name)
        {
            var set = new HashSet<string>();
            if (c.TryGetProperty(name, out JsonElement a))
                foreach (JsonElement n in a.EnumerateArray()) set.Add(n.GetString());
            return set;
        }

        /// <summary>Dans le polygone, ou à moins de marge de son bord.</summary>
        private static bool NearZone(float px, float py, List<(float X, float Y)> zone, float marge)
        {
            int n = zone.Count;
            bool inside = false;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                (float ax, float ay) = zone[i];
                (float bx, float by) = zone[j];
                if ((ay > py) != (by > py) && px < ax + (bx - ax) * (py - ay) / (by - ay)) inside = !inside;
            }
            if (inside || marge <= 0f) return inside;
            for (int i = 0; i < n; i++)
            {
                (float ax, float ay) = zone[i];
                (float bx, float by) = zone[(i + 1) % n];
                if (Geo.DistPointSeg(px, py, ax, ay, bx, by) <= marge) return true;
            }
            return false;
        }

        /// <summary>
        /// Retire les triangles dont un coin est dans la zone, sur les murs, façades, dessus, murets, couvercles et meubles
        /// modelés venus des collisions nommées (et les raccords, communs à toute la carte). « morceaux » (facultatif, vide =
        /// tous) limite aux morceaux de ces noms (« AU3D_Mur », « AU3D_Raccord »...) : par exemple les plaques de 2,0 d'un
        /// bureau proche d'un mur, sans toucher au bureau modelé. Renvoie le nombre de triangles retirés.
        /// </summary>
        private int RemoveInZone(List<(float X, float Y)> zone, float marge, HashSet<string> collisions, HashSet<string> pieces)
        {
            if (zone.Count < 3) return 0;
            float zx0 = float.MaxValue, zy0 = float.MaxValue, zx1 = float.MinValue, zy1 = float.MinValue;
            foreach ((float x, float y) in zone)
            {
                zx0 = MathF.Min(zx0, x); zx1 = MathF.Max(zx1, x);
                zy0 = MathF.Min(zy0, y); zy1 = MathF.Max(zy1, y);
            }
            int removed = 0;
            foreach (WallMesh m in _meshes)
            {
                if (m.Dynamic || m.Replaced) continue;
                if (m.MaxX < zx0 - marge || m.MinX > zx1 + marge || m.MaxY < zy0 - marge || m.MinY > zy1 + marge) continue;
                string name, col;
                try { name = m.Go.name; col = m.Col != null ? m.Col.gameObject.name : ""; }
                catch { continue; }
                bool joins = name.StartsWith("AU3D_Raccord", StringComparison.Ordinal);
                if (!joins && !collisions.Contains(col)) continue;
                if (pieces.Count > 0 && !pieces.Contains(name)) continue;
                bool known = false;
                foreach (string p in CorrectablePrefixes) known |= name.StartsWith(p, StringComparison.Ordinal);
                if (!known) continue;

                var src = m.Mesh.triangles;
                var kept = new List<int>(src.Length);
                int before = removed;
                for (int t = 0; t + 2 < src.Length; t += 3)
                {
                    int a = src[t], b = src[t + 1], c = src[t + 2];
                    if (NearZone(m.X[a], m.Y[a], zone, marge) || NearZone(m.X[b], m.Y[b], zone, marge) || NearZone(m.X[c], m.Y[c], zone, marge))
                    {
                        removed++;
                        continue;
                    }
                    kept.Add(a); kept.Add(b); kept.Add(c);
                }
                if (removed == before) continue;
                if (kept.Count == 0)
                {
                    m.Replaced = true;
                    m.Visible = false;
                    try { m.Go.SetActive(false); } catch { /* ignoré */ }
                }
                else m.Mesh.triangles = kept.ToArray();
            }
            return removed;
        }

        // ------------------------------------------------------------------ objets 3D (blender/objets)

        private readonly Dictionary<string, List<ModelMesh>> _objectModels = new Dictionary<string, List<ModelMesh>>();
        private readonly Dictionary<string, Material> _objectMaterials = new Dictionary<string, Material>();

        /// <summary>
        /// Pose un objet de la bibliothèque (blender/objets/&lt;modele&gt;.au3m, formes originales intégrées au mod) :
        /// échelle (x, y, z), rotation de « angle » degrés (sens direct) autour de la verticale, posé en (x, y) à la hauteur
        /// « base ». Corps opaques (couleurs x teinte), peaux à texture propre (blender/textures), peaux peintes avec le
        /// dessin du jeu (recalé sur la position : un point à la hauteur z montre la carte en (x, y + z * k)).
        /// </summary>
        private bool PlaceObject(string modele, float px, float py, float angle, float[] echelle, float baseZ, float[] teinte, float k, int layer)
        {
            List<ModelMesh> model = ObjectModel(modele);
            if (model == null) return false;
            float sx = echelle.Length > 0 ? echelle[0] : 1f, sy = echelle.Length > 1 ? echelle[1] : sx, sz = echelle.Length > 2 ? echelle[2] : sx;
            float a = angle * MathF.PI / 180f, ca = MathF.Cos(a), sa = MathF.Sin(a);
            bool tinted = teinte != null && teinte.Length >= 3;
            float tr = tinted ? teinte[0] : 1f, tg = tinted ? teinte[1] : 1f, tb = tinted ? teinte[2] : 1f;
            bool any = false;
            foreach (ModelMesh mm in model)
            {
                bool own = (mm.Flags & 16) != 0 && mm.Art != null;
                bool art = !own && (mm.Flags & 1) != 0;
                Builder b = art ? _bt : _b;
                b.Clear();
                int n = mm.Shade.Length;
                for (int i = 0; i < n; i++)
                {
                    float lx = mm.P[3 * i] * sx, ly = mm.P[3 * i + 1] * sy, lz = mm.P[3 * i + 2] * sz;
                    float x = px + lx * ca - ly * sa, y = py + lx * sa + ly * ca, z = lz - baseZ;
                    b.Vertex(x, y, z, mm.Shade[i], x, y - z * k);
                    if (!art && !own && mm.Own != null)
                        b.Rgb.Add(((uint)U.ToByte(mm.Own[3 * i] * tr) << 16) | ((uint)U.ToByte(mm.Own[3 * i + 1] * tg) << 8) | U.ToByte(mm.Own[3 * i + 2] * tb));
                }
                b.Tris.AddRange(mm.Tris);
                Color col = own ? U.Col(tr, tg, tb) : U.Col(1f, 1f, 1f);
                WallMesh wm = Commit(b, null, col, layer, false, mm.Name, art, art);
                if (wm == null) continue;
                any = true;
                if (!own) continue;
                // texture propre : coordonnées fixes, matériau des sprites (la couleur des sommets donne l'éclairage)
                Material mat = ObjectMaterial(mm.Collider);
                if (mat == null) continue;
                try
                {
                    var uvs = new Il2CppInterop.Runtime.InteropTypes.Arrays.Il2CppStructArray<Vector2>(n);
                    for (int i = 0; i < n; i++) uvs[i] = U.V2(mm.Art[2 * i], mm.Art[2 * i + 1]);
                    wm.Mesh.uv = uvs;
                    MeshRenderer r = wm.Go.GetComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.sortingOrder = -29000;
                }
                catch (Exception e) { AmongUs3DPlugin.Logger.LogDebug("Objet " + modele + " : " + e.Message); }
            }
            return any;
        }

        private List<ModelMesh> ObjectModel(string name)
        {
            if (_objectModels.TryGetValue(name, out List<ModelMesh> m)) return m;
            m = null;
            try
            {
                Stream s = typeof(WallSystem).Assembly.GetManifestResourceStream("AmongUs3D.Objets." + name + ".au3m");
                if (s != null) { using (s) m = ReadModel(s); }
                else AmongUs3DPlugin.Logger.LogWarning("Objet 3D inconnu : " + name);
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogWarning("Objet 3D illisible (" + name + ") : " + e.Message); }
            _objectModels[name] = m;
            return m;
        }

        /// <summary>Matériau d'une texture propre (« tex:caisse » -> blender/textures/caisse.png, intégrée au mod).</summary>
        private Material ObjectMaterial(string key)
        {
            if (string.IsNullOrEmpty(key) || !key.StartsWith("tex:", StringComparison.Ordinal)) return null;
            if (_objectMaterials.TryGetValue(key, out Material mat) && mat != null) return mat;
            mat = null;
            try
            {
                Stream s = typeof(WallSystem).Assembly.GetManifestResourceStream("AmongUs3D.Textures." + key.Substring(4) + ".png");
                if (s != null)
                {
                    byte[] bytes;
                    using (s)
                    using (var ms = new MemoryStream()) { s.CopyTo(ms); bytes = ms.ToArray(); }
                    var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "AU3D_" + key.Substring(4) };
                    if (ImageConversion.LoadImage(tex, bytes))
                    {
                        tex.wrapMode = TextureWrapMode.Clamp;
                        tex.filterMode = FilterMode.Bilinear;
                        Shader sh = Shader.Find("Sprites/Default");
                        if (sh != null) mat = new Material(sh) { name = "AU3D_Objet_" + key.Substring(4), mainTexture = tex };
                    }
                }
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogWarning("Texture illisible (" + key + ") : " + e.Message); }
            _objectMaterials[key] = mat;
            return mat;
        }

        /// <summary>Luminosité d'une face selon sa normale (lumière d'en haut, un peu du nord-ouest), comme dans Blender.</summary>
        private static float BlockShade(float nx, float ny, float nz) => 0.55f + 0.45f * MathF.Max(0f, -0.30f * nx + 0.45f * ny + 0.84f * nz);

        /// <summary>
        /// Prisme droit posé sur le contour « sol », de la hauteur « base » à base + h, peint avec le dessin du jeu.
        /// Chaque coin a son point du dessin en bas (dessinBas, par défaut le coin lui-même) et en haut (dessinHaut, par
        /// défaut le coin décalé de h * k vers le nord) : une face avant montre exactement la face dessinée entre son bord
        /// du bas et son bord du haut, le dessus montre le dessus dessiné, même quand le dessin n'est pas une vraie
        /// projection (dessus « tassé », caisse de biais, bidon rond). Avec une couleur « cotes », seules les faces
        /// tournées vers le sud (celles que le dessin montre) et le dessus sont peintes ; les autres côtés, jamais dessinés
        /// dans le jeu, prennent cette couleur unie. Faces nettes (sommets propres à chaque face). La peau peinte n'écrit
        /// pas la profondeur (matériau des sprites) : un corps opaque, exactement dessous, cache ses faces du fond.
        /// </summary>
        private bool AddPrism(string name, List<(float X, float Y)> sol, List<(float X, float Y)> dessinBas, List<(float X, float Y)> dessinHaut,
                              float z0, float h, float k, float[] cotes, int layer, bool fullArt = false)
        {
            int n = sol.Count;
            if (n < 3 || h <= 0.01f) return false;
            if (dessinBas != null && dessinBas.Count != n) dessinBas = null;
            if (dessinHaut != null && dessinHaut.Count != n) dessinHaut = null;
            var xs = new List<float>(n);
            var ys = new List<float>(n);
            var ax = new List<float>(n);
            var ay = new List<float>(n);
            var tx = new List<float>(n);
            var ty = new List<float>(n);
            for (int i = 0; i < n; i++)
            {
                xs.Add(sol[i].X); ys.Add(sol[i].Y);
                ax.Add(dessinBas != null ? dessinBas[i].X : sol[i].X); ay.Add(dessinBas != null ? dessinBas[i].Y : sol[i].Y);
                tx.Add(dessinHaut != null ? dessinHaut[i].X : sol[i].X); ty.Add(dessinHaut != null ? dessinHaut[i].Y : sol[i].Y + h * k);
            }
            if (Geo.SignedArea(xs, ys) < 0f) // sens direct : normales des côtés vers l'extérieur
            {
                xs.Reverse(); ys.Reverse(); ax.Reverse(); ay.Reverse(); tx.Reverse(); ty.Reverse();
            }
            var tris = new List<int>();
            if (!Geo.Triangulate(xs, ys, tris)) return false;

            bool plain = cotes != null && cotes.Length >= 3;
            uint body = PackRgb(0.32f, 0.33f, 0.37f), side = plain ? PackRgb(cotes[0], cotes[1], cotes[2]) : body;
            float zb = -z0, zt = -(z0 + h); // repère du mod : haut = -Z
            float top = BlockShade(0f, 0f, 1f);
            _b.Clear();
            _bt.Clear();
            for (int i = 0; i < n; i++)
            {
                _b.Vertex(xs[i], ys[i], zt, top, tx[i], ty[i]);
                _b.Rgb.Add(body);
                _bt.Vertex(xs[i], ys[i], zt, top, tx[i], ty[i]);
            }
            _b.Tris.AddRange(tris);
            _bt.Tris.AddRange(tris);
            for (int i = 0; i < n; i++)
            {
                int j = (i + 1) % n;
                float dx = xs[j] - xs[i], dy = ys[j] - ys[i], len = MathF.Sqrt(dx * dx + dy * dy);
                if (len < 1e-4f) continue;
                float nx = dy / len, ny = -dx / len;
                float shade = BlockShade(nx, ny, 0f);
                bool drawn = !plain || ny < -0.05f; // face tournée vers le sud : le dessin du jeu la montre
                foreach (Builder b in drawn ? new[] { _b, _bt } : new[] { _b })
                {
                    int b0 = b.Vertex(xs[i], ys[i], zb, shade, ax[i], ay[i]);
                    int t0 = b.Vertex(xs[i], ys[i], zt, shade, tx[i], ty[i]);
                    int b1 = b.Vertex(xs[j], ys[j], zb, shade, ax[j], ay[j]);
                    int t1 = b.Vertex(xs[j], ys[j], zt, shade, tx[j], ty[j]);
                    b.Quad(b0, t0, b1, t1);
                    if (b == _b) for (int q = 0; q < 4; q++) _b.Rgb.Add(drawn ? body : side);
                }
            }
            // corps opaque (écrit la profondeur, couleurs propres) puis peau peinte, sur les mêmes sommets ; peinte avec le sol
            // seul, ou avec la carte entière (fullArt) pour montrer un objet à part, comme le dessin d'une console
            if (Commit(_b, null, U.Col(1f, 1f, 1f), layer, false, name + "Corps", false) == null) return false;
            return Commit(_bt, null, U.Col(1f, 1f, 1f), layer, false, name, true, !fullArt) != null;
        }

        private const float FloorPatchFeather = 0.08f, FloorPatchCell = 0.04f;

        /// <summary>
        /// Morceau de sol propre, posé à plat juste au-dessus du sol sur un dessin resté au sol (le dessus d'une caisse
        /// dessiné derrière son volume 3D) : il montre le sol pris ailleurs (zone + décalage, un nombre entier de carreaux
        /// pour que le carrelage se raccorde), éclairé comme le sol (pas d'ombrage de face). Son bord est fondu sur
        /// FloorPatchFeather : il ne coupe pas net une ombre dessinée au sol autour.
        /// </summary>
        private bool AddFloorPatch(string name, List<(float X, float Y)> zone, float dx, float dy, int layer)
        {
            if (zone.Count < 3) return false;
            float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
            foreach ((float x, float y) in zone)
            {
                x0 = MathF.Min(x0, x); x1 = MathF.Max(x1, x);
                y0 = MathF.Min(y0, y); y1 = MathF.Max(y1, y);
            }
            x0 -= FloorPatchFeather; y0 -= FloorPatchFeather; x1 += FloorPatchFeather; y1 += FloorPatchFeather;
            int nx = Math.Max(2, (int)MathF.Ceiling((x1 - x0) / FloorPatchCell)), ny = Math.Max(2, (int)MathF.Ceiling((y1 - y0) / FloorPatchCell));
            _bt.Clear();
            var alpha = new List<byte>((nx + 1) * (ny + 1));
            for (int j = 0; j <= ny; j++)
            for (int i = 0; i <= nx; i++)
            {
                float x = x0 + (x1 - x0) * i / nx, y = y0 + (y1 - y0) * j / ny;
                _bt.Vertex(x, y, -0.006f, 1f, x + dx, y + dy);
                alpha.Add(U.ToByte(PatchCover(zone, x, y)));
            }
            for (int j = 0; j < ny; j++)
            for (int i = 0; i < nx; i++)
            {
                int k = j * (nx + 1) + i;
                _bt.Tris.Add(k); _bt.Tris.Add(k + nx + 1); _bt.Tris.Add(k + 1);
                _bt.Tris.Add(k + 1); _bt.Tris.Add(k + nx + 1); _bt.Tris.Add(k + nx + 2);
            }
            WallMesh wm = Commit(_bt, null, U.Col(1f, 1f, 1f), layer, false, name, true, true);
            if (wm == null) return false;
            wm.A = alpha.ToArray();
            try { wm.Go.GetComponent<MeshRenderer>().sortingOrder = -29800; } // après le sol et les ombres, avant le reste
            catch { /* ordre par défaut */ }
            return true;
        }

        /// <summary>
        /// Morceau de sol d'une seule couleur, prise au point (sx, sy) du dessin du sol : sur un sol fait d'aplats (le violet
        /// clair et le violet de l'ombre du vaisseau sur Polus), il recouvre exactement la zone, bords nets et sans fondu, là
        /// où aucun morceau de sol assez grand n'est libre pour être recopié. Éclairé comme le sol, posé comme AddFloorPatch.
        /// </summary>
        private bool AddFlatPatch(string name, List<(float X, float Y)> zone, float sx, float sy, int layer)
        {
            int n = zone.Count;
            if (n < 3) return false;
            var xs = new List<float>(n);
            var ys = new List<float>(n);
            foreach ((float x, float y) in zone) { xs.Add(x); ys.Add(y); }
            if (Geo.SignedArea(xs, ys) < 0f) { xs.Reverse(); ys.Reverse(); }
            var tris = new List<int>();
            if (!Geo.Triangulate(xs, ys, tris)) return false;
            _bt.Clear();
            for (int i = 0; i < n; i++) _bt.Vertex(xs[i], ys[i], -0.006f, 1f, sx, sy);
            _bt.Tris.AddRange(tris);
            WallMesh wm = Commit(_bt, null, U.Col(1f, 1f, 1f), layer, false, name, true, true);
            if (wm == null) return false;
            try { wm.Go.GetComponent<MeshRenderer>().sortingOrder = -29800; } // comme les autres morceaux de sol
            catch { /* ordre par défaut */ }
            return true;
        }

        /// <summary>Opacité d'un morceau de sol en (x, y) : pleine dans la zone, fondue jusqu'à 0 à FloorPatchFeather de son bord.</summary>
        internal static float PatchCover(List<(float X, float Y)> zone, float x, float y)
        {
            if (NearZone(x, y, zone, 0f)) return 1f;
            float d = float.MaxValue;
            for (int i = 0; i < zone.Count; i++)
            {
                (float ax, float ay) = zone[i];
                (float bx, float by) = zone[(i + 1) % zone.Count];
                d = MathF.Min(d, Geo.DistPointSeg(x, y, ax, ay, bx, by));
            }
            return M.Clamp01(1f - d / FloorPatchFeather);
        }

        private static uint PackRgb(float r, float g, float b) => ((uint)U.ToByte(r) << 16) | ((uint)U.ToByte(g) << 8) | U.ToByte(b);
    }
}
