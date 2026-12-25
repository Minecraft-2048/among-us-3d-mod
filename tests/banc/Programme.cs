// Banc d'essai du décor 3D : construit la carte d'essai avec le vrai code du mod et enregistre des photos (PNG).
//   dotnet run --project tests/banc -c Release -- <dossier> [vue,vue...] [Reglage=valeur ...]
//   plan=<fichier> : carte lue dans un fichier (voir Carte.DepuisFichier), montrée avec son modèle 3D
//   vue=nom:x,y,lacet,tangage[,hauteur de caméra (3e personne)[,rayon de vision]] : vue de plus ; portes=1 : portes fermées
//   camera=1 : essaie la vue de derrière partout sur la carte (elle ne doit entrer ni dans un mur, ni dans un plafond, ni dans une porte)
//   photo=vide : la caméra ne voit rien pendant une première construction (formes par défaut), puis tout est reconstruit normalement
//   bascule=1 : avec un plan, passe d'un décor à l'autre et revient (photos -dessins et -retour en plus)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using AmongUs3D;
using UnityEngine;

namespace Banc
{
    internal static class Programme
    {
        private struct Vue
        {
            public string Nom;
            public float X, Y, Lacet, Tangage, Haut, Rayon;
            public bool Porte, Complet;
        }

        private static readonly Vue[] Vues =
        {
            new Vue { Nom = "refectoire-nord", X = -1.2f, Y = -2.6f, Lacet = -8f, Tangage = -4f },
            new Vue { Nom = "refectoire-est", X = -4.6f, Y = 1.6f, Lacet = 108f, Tangage = -6f },
            new Vue { Nom = "refectoire-sud", X = 1.6f, Y = 3.2f, Lacet = 205f, Tangage = -6f },
            new Vue { Nom = "distributeur", X = -1.9f, Y = 2.2f, Lacet = -42f, Tangage = -2f },
            new Vue { Nom = "couloir", X = 6.6f, Y = -0.3f, Lacet = 88f, Tangage = -3f },
            new Vue { Nom = "machines", X = 13.2f, Y = -2.6f, Lacet = 42f, Tangage = 0f },
            new Vue { Nom = "machines-ouest", X = 18.2f, Y = 2.6f, Lacet = 238f, Tangage = -4f },
            new Vue { Nom = "reserve", X = 0.6f, Y = -13.3f, Lacet = -38f, Tangage = -4f },
            new Vue { Nom = "reserve-bidons", X = 1.4f, Y = -11.2f, Lacet = 52f, Tangage = -8f },
            new Vue { Nom = "porte", X = 0.2f, Y = -7.6f, Lacet = 0f, Tangage = 0f, Porte = true },
            new Vue { Nom = "troisieme", X = 13.4f, Y = -2.9f, Lacet = 40f, Tangage = -14f, Haut = 1.35f },
            new Vue { Nom = "vision-courte", X = 13.2f, Y = -2.6f, Lacet = 42f, Tangage = 0f, Rayon = 3.2f },
        };

        private static int Main(string[] args)
        {
            CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
            string dossier = args.Length > 0 ? args[0] : "photos";
            Directory.CreateDirectory(dossier);
            ModConfig.Bind(new BepInEx.Configuration.ConfigFile());
            HashSet<string> choix = null;
            string plan = null;
            float[] ici = null;
            bool fermees = false, schema = false, bascule = false, camera = false, vide = false;
            var vues = new List<Vue>(Vues);
            int w = 960, h = 540;
            for (int i = 1; i < args.Length; i++)
            {
                string[] kv = args[i].Split('=');
                if (args[i] == "-v") AmongUs3DPlugin.Log.Verbose = true;
                else if (kv.Length == 1) choix = new HashSet<string>(args[i].Split(','));
                else if (kv[0] == "taille") { string[] s = kv[1].Split('x'); w = int.Parse(s[0]); h = int.Parse(s[1]); }
                else if (kv[0] == "lissage") Rendu.Smooth = int.Parse(kv[1]);
                else if (kv[0] == "carte") Game.Kind = Enum.Parse<MapKind>(kv[1], true);
                else if (kv[0] == "plan") { plan = kv[1]; vues.Clear(); }
                else if (kv[0] == "portes") fermees = kv[1] == "1";
                else if (kv[0] == "schema") schema = kv[1] == "1";
                else if (kv[0] == "bascule") bascule = kv[1] == "1";
                else if (kv[0] == "photo") vide = kv[1] == "vide";
                else if (kv[0] == "camera") camera = kv[1] == "1";
                else if (kv[0] == "ici") ici = Array.ConvertAll(kv[1].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
                else if (kv[0] == "sonde") Rendu.Probe = Array.ConvertAll(kv[1].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
                else if (kv[0] == "vue")
                {
                    string[] n = kv[1].Split(':');
                    float[] v = Array.ConvertAll(n[1].Split(','), s => float.Parse(s, CultureInfo.InvariantCulture));
                    vues.Add(new Vue { Nom = n[0], X = v[0], Y = v[1], Lacet = v[2], Tangage = v[3], Haut = v.Length > 4 ? v[4] : 0f, Rayon = v.Length > 5 ? v[5] : 0f });
                }
                else Regler(kv[0], kv[1]);
            }

            var chrono = Stopwatch.StartNew();
            MonoBehaviour carte = plan != null ? Carte.DepuisFichier(plan) : Carte.Construire();
            System.Console.WriteLine($"carte dessinée en {chrono.ElapsedMilliseconds} ms");

            var mainGo = new GameObject("Main Camera");
            Camera main = mainGo.AddComponent<Camera>();
            main.orthographic = true;
            main.transform.position = new Vector3(0f, 0f, -10f);
            main.backgroundColor = new Color(0.05f, 0.06f, 0.09f);

            const int calque3D = 31, calqueMini = 28;
            Rig rig = Rig.Create(main, calque3D, calqueMini);
            var walls = new WallSystem();
            var proxies = new ProxySystem();
            if (vide)
            {
                Camera.Muette = true;
                Construire();
                walls.WaitForDecor();
                Camera.Muette = false;
            }
            Construire();
            chrono.Restart();
            walls.WaitForDecor();
            System.Console.WriteLine($"ombres du sol prêtes {chrono.ElapsedMilliseconds} ms plus tard");
            Compter();
            if (schema) Schema(walls, Path.Combine(dossier, "schema.png"));
            var modele = new ModelView();
            bool modelise = plan != null && ModConfig.ModeledMap.Value;
            if (modelise)
            {
                Carte.FermerPorte(false);
                chrono.Restart();
                if (!modele.Build(carte, Game.Kind, walls, rig.Root.transform, calque3D)) return 1;
                modele.Show(true);
                walls.SetRendered(false);
                rig.ShowFloor(false);
                System.Console.WriteLine($"carte modélisée préparée en {chrono.ElapsedMilliseconds} ms : {modele.Summary}");
                Dechirures();
                if (ici != null) Dessus(ici[0], ici[1]);
            }
            if (camera)
            {
                Carte.FermerPorte(false);
                walls.UpdateVisibility();
                EssaiCamera.Lancer(walls, modelise ? modele.Map : null);
            }
            rig.SetActive(true);

            CrewKit kit = CrewKit.Create();
            CrewModel perso = CrewModel.Create(kit, rig.Root.transform, calque3D, ModelKind.Crew), autre = CrewModel.Create(kit, rig.Root.transform, calque3D, ModelKind.Crew);
            perso.SetColor(0); autre.SetColor(1);

            foreach (Vue v in vues)
            {
                if (choix != null && !choix.Contains(v.Nom)) continue;
                Photo(v, "");
                if (!modelise || !bascule) continue;
                Changer(false); Photo(v, "-dessins");
                Changer(true); Photo(v, "-retour");
            }
            if (choix != null && choix.Contains("sol")) rig.DumpFloorTextures(dossier);
            return 0;

            void Construire()
            {
                chrono.Restart();
                walls.Build(carte, false, rig.Root.transform, calque3D, rig.FloorMaterial, rig.GroundMaterial, rig.MapCamera(~(1 << U.Layer("Shadow"))));
                System.Console.WriteLine($"décor construit en {chrono.ElapsedMilliseconds} ms{(walls.BlankPhoto ? " (photo vide)" : "")} : {walls.Summary}");
            }

            // comme View3D.ApplyMapStyle
            void Changer(bool vers)
            {
                modelise = vers;
                modele.Show(vers);
                walls.SetRendered(!vers);
                rig.ShowFloor(!vers);
            }

            void Photo(in Vue v, string suite)
            {
                chrono.Restart();
                Time.unscaledTime += 1f;
                Carte.FermerPorte(v.Porte || fermees);
                bool troisieme = v.Haut > 0f;
                float yeux = troisieme ? v.Haut : ModConfig.EyeHeight.Value, px = v.X, py = v.Y;
                M.YawBasis(v.Lacet, out float fx, out float fy, out float rx, out float ry);
                if (troisieme) { px += fx * 2.2f; py += fy * 2.2f; }
                float half = modelise ? 24f : rig.ViewHalf;
                var vision = new VisionParams
                {
                    Cx = px, Cy = py, Radius = v.Rayon > 0f ? v.Rayon : 1000f, Full = v.Rayon <= 0f, Ambient = ModConfig.AmbientInDarkness.Value,
                    FadeStart = half * 0.6f, FadeEnd = half * 0.97f,
                };
                float cp = MathF.Cos(v.Tangage * M.Deg2Rad), sp = MathF.Sin(v.Tangage * M.Deg2Rad);
                main.transform.position = new Vector3(px, py, -10f);

                // même ordre que View3D.LateUpdate
                rig.UpdateCameras(v.X, v.Y, -yeux, fx * cp, fy * cp, -sp, U.Col(0.02f, 0.03f, 0.05f));
                bool plafond = !modelise && walls.Roofed && (!troisieme || yeux < ModConfig.WallHeight.Value - 0.06f);
                rig.UpdateCeiling(plafond, px, py, ModConfig.WallHeight.Value, vision, walls.Light);
                walls.ShowLamps(plafond);
                walls.UpdateVisibility();
                walls.FaceCutouts(v.Lacet);
                walls.UpdateLighting(vision);
                if (modelise)
                {
                    var oeil = new ModelCamera { X = v.X, Y = v.Y, Z = yeux, Fx = fx * cp, Fy = fy * cp, Fz = sp };
                    var chronoImage = new Stopwatch();
                    for (int i = 0; i < 12; i++) // plusieurs images : les halos et les portes arrivent en douceur
                    {
                        if (i == 11) chronoImage.Start();
                        modele.Update(vision, oeil, walls, 0.06f);
                    }
                    System.Console.WriteLine($"  mise à jour d'une image : {chronoImage.Elapsed.TotalMilliseconds:0.00} ms");
                }
                else
                {
                    rig.UpdateFloor(px, py, vision, ~(1 << U.Layer("Shadow")), walls.Ground);
                    walls.UpdateFaceUvs(rig.FloorCenterX, rig.FloorCenterY, rig.FloorHalf);
                    rig.RenderFloor(proxies, walls);
                }

                perso.Show(troisieme);
                perso.SetOrder(200);
                perso.Update(px, py, 0.8f, fx, fy, true, 0.1f, 1f);
                autre.Show(true);
                autre.SetOrder(100);
                float ax = v.X + fx * 3.4f + rx * 1.1f, ay = v.Y + fy * 3.4f + ry * 1.1f;
                if (modelise)
                {
                    modele.CharacterLight(px, py, out float lr, out float lg, out float lb); perso.SetLight(lr, lg, lb);
                    modele.CharacterLight(ax, ay, out lr, out lg, out lb); autre.SetLight(lr, lg, lb);
                }
                else
                {
                    float l = walls.CharacterLight(px, py); perso.SetLight(l, l, l);
                    l = walls.CharacterLight(ax, ay); autre.SetLight(l, l, l);
                }
                autre.Update(ax, ay, 0.8f, -fx + 0.5f * rx, -fy + 0.5f * ry, true, 0.1f, 1f);

                rig.SaveViewPhoto(Path.Combine(dossier, v.Nom + suite + ".png"), w, h);
                System.Console.WriteLine($"{v.Nom}{suite} : {chrono.ElapsedMilliseconds} ms");
            }
        }

        /// <summary>Plan lu par le mod, vu de dessus : sol et sa lumière, meubles (bleu), murs, lampes ; traits : murs à habiller.</summary>
        private static void Schema(WallSystem walls, string fichier)
        {
            WalkGrid g = walls.Plan;
            if (g == null) { System.Console.WriteLine("pas de plan"); return; }
            RoomLight light = walls.Light;
            const int e = 2;
            float ppu = e / g.Cell;
            int w = g.W * e, h = g.H * e;
            var px = new Color32[w * h];
            void Point(int i, int j, int r, int v, int b)
            {
                if (i < 0 || j < 0 || i >= w || j >= h) return;
                px[j * w + i] = new Color32 { r = (byte)r, g = (byte)v, b = (byte)b, a = 255 };
            }
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = g.X0 + (i + 0.5f) / ppu, y = g.Y0 + (j + 0.5f) / ppu, haut = g.HeightAt(x, y);
                int l = 200;
                if (light?.Floor != null)
                    l = light.Floor[Math.Min(light.FloorH - 1, (int)((y - g.Y0) * light.FloorPpu)) * light.FloorW + Math.Min(light.FloorW - 1, (int)((x - g.X0) * light.FloorPpu))];
                if (haut >= g.WallHeight - 1e-3f) Point(i, j, 40, 20, 20);
                else if (haut > 0f) Point(i, j, 30, 60, 90 + (int)(80f * haut));
                else
                {
                    int salle = walls.RoomNumber(x, y); // chaque salle a sa teinte
                    float t = salle < 0 ? 0f : 0.35f, a = salle * 2.4f;
                    Point(i, j, (int)(l * (1f - t + t * MathF.Cos(a))), (int)(l * (1f - t + t * MathF.Cos(a + 2.1f))), (int)(l * (1f - t + t * MathF.Cos(a + 4.2f))));
                }
            }
            foreach ((float ax, float ay, float bx, float by, bool face) in walls.Lines)
                for (int k = 0; k <= 200; k++)
                    Point((int)((ax + (bx - ax) * k / 200f - g.X0) * ppu), (int)((ay + (by - ay) * k / 200f - g.Y0) * ppu), 255, face ? 200 : 60, 60);
            if (light != null)
                foreach (CeilingLamp l in light.Lamps)
                    for (float y = -l.Hy; y <= l.Hy; y += 0.04f)
                    for (float x = -l.Hx; x <= l.Hx; x += 0.04f)
                        Point((int)((l.X + x - g.X0) * ppu), (int)((l.Y + y - g.Y0) * ppu), 255, 255, 80);
            File.WriteAllBytes(fichier, Png.Write(new Image(w, h, px)));
            System.Console.WriteLine($"schéma : {fichier} ({w} x {h}), praticable {100f * g.OpenShare:0} %");
        }

        /// <summary>Arêtes démesurées de la carte modélisée : signe d'une déformation ratée.</summary>
        private static void Dechirures()
        {
            foreach (GameObject go in GameObject.All)
            {
                Mesh m = go.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null || go.transform.parent == null || go.transform.parent.gameObject.name != "AU3D_CarteModelisee") continue;
                var v = m.vertices;
                var t = m.triangles;
                int n = 0;
                string ou = "";
                for (int i = 0; i < t.Length; i++)
                {
                    Vector3 a = v[t[i]], b = v[t[i % 3 == 2 ? i - 2 : i + 1]];
                    if (MathF.Abs(a.x - b.x) + MathF.Abs(a.y - b.y) + MathF.Abs(a.z - b.z) < 1f) continue;
                    if (n++ < 2) ou += $" ({a.x:0.00} {a.y:0.00} {-a.z:0.00} -> {b.x:0.00} {b.y:0.00} {-b.z:0.00})";
                }
                if (n > 0) System.Console.WriteLine($"  arêtes trop longues : {go.name} {n} {ou}");
            }
        }

        /// <summary>Tout ce que la carte modélisée a au-dessus d'un point du sol.</summary>
        private static void Dessus(float x, float y)
        {
            foreach (GameObject go in GameObject.All)
            {
                Mesh m = go.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null || go.transform.parent == null || go.transform.parent.gameObject.name != "AU3D_CarteModelisee") continue;
                var v = m.vertices;
                var t = m.triangles;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 a = v[t[i]], b = v[t[i + 1]], c = v[t[i + 2]];
                    float d = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
                    if (MathF.Abs(d) < 1e-5f) continue;
                    float u = ((b.x - x) * (c.y - y) - (b.y - y) * (c.x - x)) / d, w = ((c.x - x) * (a.y - y) - (c.y - y) * (a.x - x)) / d;
                    if (u < 0f || w < 0f || u + w > 1f) continue;
                    System.Console.WriteLine($"  au-dessus : {go.name} / {go.GetComponent<MeshRenderer>().sharedMaterial.name} ({a.x:0.00} {a.y:0.00} {-a.z:0.00}) ({b.x:0.00} {b.y:0.00} {-b.z:0.00}) ({c.x:0.00} {c.y:0.00} {-c.z:0.00})");
                }
            }
        }

        /// <summary>Nombre d'objets, de sommets et de triangles du décor (coût du rendu).</summary>
        private static void Compter()
        {
            int objets = 0, sommets = 0, triangles = 0;
            foreach (GameObject go in GameObject.All)
            {
                Mesh m = go.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null || go.transform.parent == null || go.transform.parent.gameObject.name != "AU3D_Walls") continue;
                objets++; sommets += m.vertices.Length; triangles += m.triangles.Length / 3;
            }
            System.Console.WriteLine($"décor : {objets} maillages, {sommets} sommets, {triangles} triangles");
        }

        private static void Regler(string nom, string valeur)
        {
            FieldInfo f = typeof(ModConfig).GetField(nom, BindingFlags.Public | BindingFlags.Static) ?? throw new ArgumentException("réglage inconnu : " + nom);
            object entree = f.GetValue(null);
            PropertyInfo p = entree.GetType().GetProperty("Value");
            Type t = p.PropertyType;
            p.SetValue(entree, t.IsEnum ? Enum.Parse(t, valeur, true) : Convert.ChangeType(valeur, t, CultureInfo.InvariantCulture));
        }
    }
}
