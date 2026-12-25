// Carte d'essai du banc : un petit vaisseau inventé (réfectoire, couloirs, salle des machines, réserve), construit comme
// les cartes du jeu (murs "vision" et murs physiques, meubles avec ou sans dessin à part, porte) mais entièrement original.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Banc
{
    public sealed class Vaisseau : MonoBehaviour { }

    internal static class Carte
    {
        private const float D = 1.2f; // hauteur dessinée des murs
        private const uint Noir = Toile.Noir;
        private static GameObject _racine;

        public static MonoBehaviour Construire()
        {
            _racine = new GameObject("Vaisseau");
            var carte = _racine.AddComponent<Vaisseau>();
            Fond();
            Murs();
            Meubles();
            Porte();
            return carte;
        }

        /// <summary>
        /// Carte vide lue dans un fichier texte (pour essayer une carte modélisée) : « vision x y x y... », « bord x y x y... »,
        /// « porte x0 y0 x1 y1 », « bouche x y », « boite x0 y0 x1 y1 », « console x y l h » (dessin entouré).
        /// </summary>
        public static MonoBehaviour DepuisFichier(string fichier)
        {
            _racine = new GameObject("Vaisseau");
            var carte = _racine.AddComponent<Vaisseau>();
            foreach (string ligne in System.IO.File.ReadAllLines(fichier))
            {
                string[] m = ligne.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (m.Length < 3) continue;
                var v = new float[m.Length - 1];
                for (int i = 0; i < v.Length; i++) v[i] = float.Parse(m[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                switch (m[0])
                {
                    case "vision": Bord("Vision", "Shadow", v); break;
                    case "bord": Bord("Mur", "Ship", v); break;
                    case "boite": Polygone("Caisse", "Objects", new[] { v[0], v[1], v[2], v[1], v[2], v[3], v[0], v[3] }); break;
                    case "porte":
                    {
                        GameObject go = Objet("Porte", "Objects", (v[0] + v[2]) * 0.5f, (v[1] + v[3]) * 0.5f);
                        var porte = go.AddComponent<SomeKindaDoor>();
                        go.AddComponent<SpriteRenderer>();
                        var taille = new Vector2(MathF.Max(0.15f, v[2] - v[0]), MathF.Max(0.15f, v[3] - v[1]));
                        var box = Objet("PorteCorps", "Ship", go.transform.position.x, go.transform.position.y, go.transform).AddComponent<BoxCollider2D>();
                        var sh = Objet("PorteOmbre", "Shadow", go.transform.position.x, go.transform.position.y, go.transform).AddComponent<BoxCollider2D>();
                        box.size = sh.size = taille;
                        porte.Box = box; porte.ShadowBox = sh;
                        break;
                    }
                    case "bouche":
                    {
                        var t = new Toile(v[0] - 0.5f, v[1] - 0.35f, v[0] + 0.5f, v[1] + 0.35f);
                        t.RectT(0x8E99A3, v[0] - 0.42f, v[1] - 0.27f, v[0] + 0.42f, v[1] + 0.27f);
                        for (int i = 0; i < 4; i++) t.RectT(0x39424C, v[0] - 0.33f, v[1] - 0.20f + 0.11f * i, v[0] + 0.33f, v[1] - 0.14f + 0.11f * i);
                        GameObject go = Objet("Vent", "Objects", v[0], v[1]);
                        go.AddComponent<Vent>().myRend = Dessin(go, t, 0f);
                        break;
                    }
                    case "console":
                    {
                        var t = new Toile(v[0] - v[2] * 0.5f, v[1] - v[3] * 0.5f, v[0] + v[2] * 0.5f, v[1] + v[3] * 0.5f);
                        t.RectT(0xF2D63C, v[0] - v[2] * 0.48f, v[1] - v[3] * 0.48f, v[0] + v[2] * 0.48f, v[1] + v[3] * 0.48f);
                        t.RectT(0x3C5A78, v[0] - v[2] * 0.40f, v[1] - v[3] * 0.40f, v[0] + v[2] * 0.40f, v[1] + v[3] * 0.40f);
                        GameObject go = Objet("Console", "Objects", v[0], v[1]);
                        SpriteRenderer image = go.AddComponent<global::Console>().Image = Dessin(go, t, 0f);
                        image.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
                        image.sharedMaterial.SetFloat("_Outline", 1f);
                        break;
                    }
                }
            }
            return carte;
        }

        // ------------------------------------------------------------------ outils

        private static GameObject Objet(string nom, string calque, float x = 0f, float y = 0f, Transform parent = null)
        {
            var go = new GameObject(nom) { layer = LayerMask.NameToLayer(calque) };
            go.transform.SetParent(parent ?? _racine.transform, false);
            go.transform.position = new Vector3(x, y, 0f);
            return go;
        }

        private static SpriteRenderer Dessin(GameObject go, Toile t, float z)
        {
            var sr = go.AddComponent<SpriteRenderer>();
            Vector3 p = go.transform.position;
            sr.sprite = new Sprite { texture = t.Texture(), pivot = new Vector2((p.x - t.X0) * Toile.Ppu, (p.y - t.Y0) * Toile.Ppu), name = go.name };
            go.transform.position = new Vector3(p.x, p.y, z);
            return sr;
        }

        private static Vector2[] Pts(float[] p)
        {
            var v = new Vector2[p.Length / 2];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector2(p[2 * i], p[2 * i + 1]);
            return v;
        }

        private static void Bord(string nom, string calque, params float[] p) => Objet(nom, calque).AddComponent<EdgeCollider2D>().points = Pts(p);

        private static float[] Cercle(float cx, float cy, float r, int n)
        {
            var p = new float[2 * n];
            for (int i = 0; i < n; i++)
            {
                float a = 2f * MathF.PI * i / n;
                p[2 * i] = cx + r * MathF.Cos(a); p[2 * i + 1] = cy + r * MathF.Sin(a);
            }
            return p;
        }

        /// <summary>
        /// Colonne ronde dessinée comme dans le jeu : le flanc entre l'ellipse du bas et celle du haut (écrasées : k), puis le dessus.
        /// </summary>
        private static void Colonne(Toile t, float cx, float cy, float r, float z0, float z1, uint flanc, uint dessus, float k = 1f)
        {
            t.Ell(Noir, cx, cy + z0, r + 0.0225f, k * r + 0.0225f);
            t.Rect(Noir, cx - r - 0.0225f, cy + z0, cx + r + 0.0225f, cy + z1);
            t.Ell(flanc, cx, cy + z0, r - 0.0225f, k * r - 0.0225f);
            t.Rect(flanc, cx - r + 0.0225f, cy + z0, cx + r - 0.0225f, cy + z1);
            t.EllT(dessus, cx, cy + z1, r, k * r);
        }

        /// <summary>Bande peinte sur le flanc d'une colonne, entre deux hauteurs et deux abscisses : elle suit l'arrondi, comme dans le jeu.</summary>
        private static void Bande(Toile t, uint c, float gonfle, float cx, float cy, float r, float k, float x0, float x1, float z0, float z1)
        {
            const int N = 16;
            var p = new float[4 * (N + 1)];
            for (int i = 0; i <= N; i++)
            {
                float a = x0 + (x1 - x0) * i / N, b = x0 + (x1 - x0) * (N - i) / N;
                p[2 * i] = cx + a; p[2 * i + 1] = cy + z0 - k * MathF.Sqrt(MathF.Max(0f, r * r - a * a));
                p[2 * (N + 1) + 2 * i] = cx + b; p[2 * (N + 1) + 2 * i + 1] = cy + z1 - k * MathF.Sqrt(MathF.Max(0f, r * r - b * b));
            }
            t.Poly(c, gonfle, p);
        }

        /// <summary>Boîte droite dessinée comme dans le jeu : face avant de hauteur h, puis dessus de la profondeur p.</summary>
        private static void Boite(Toile t, float x0, float y0, float x1, float p, float h, uint avant, uint dessus)
        {
            t.RectT(dessus, x0, y0 + h, x1, y0 + h + p);
            t.RectT(avant, x0, y0, x1, y0 + h);
        }

        // ------------------------------------------------------------------ salles

        private static uint Joint(float u, float pas, float l, uint trait, uint fond)
        {
            float m = MathF.Abs(u / pas - MathF.Round(u / pas)) * pas;
            return m < l * 0.5f ? trait : fond;
        }

        private static uint FacadeRefectoire(float u, float v)
        {
            if (v < 0.04f || v > D - 0.06f) return Noir;
            if (v < 0.17f) return 0x3A424D;
            if (v > D - 0.16f) return 0x2C323B;
            // fenêtres
            float m = u - 2.4f * MathF.Round(u / 2.4f), av = MathF.Abs(v - 0.72f);
            if (MathF.Abs(m) < 0.75f && av < 0.27f)
            {
                if (MathF.Abs(m) > 0.70f || av > 0.22f) return Noir;
                if (MathF.Abs(m) > 0.64f || av > 0.17f) return 0x8E99A3;
                float r = (m + (v - 0.72f)) * 4f;
                return r > 0.4f && r < 1.0f ? 0xA9D2E8u : Toile.Melange(0x5E9CC0, 0x9CCBE2, (v - 0.5f) / 0.45f);
            }
            if (v < 0.42f) return 0xAE5A4C;
            if (v < 0.46f) return Noir;
            return 0x4E8E8A;
        }

        private static uint FacadeCouloir(float u, float v)
        {
            if (v < 0.04f || v > D - 0.06f) return Noir;
            if (v < 0.17f) return 0x343B45;
            if (v > D - 0.16f) return 0x2C323B;
            if (v > 0.56f && v < 0.68f) return Noir == Joint(u, 1f, 0.04f, Noir, 0) ? Noir : 0xD9A441;
            return Joint(u, 1f, 0.04f, Noir, 0x67798C);
        }

        private static uint FacadeMachines(float u, float v)
        {
            if (v < 0.04f || v > D - 0.06f) return Noir;
            if (v < 0.15f) return 0x2E3A38;
            if (v > D - 0.16f) return 0x26302E;
            float c = u - 2f * MathF.Round(u / 2f), r = MathF.Sqrt(c * c + (v - 0.6f) * (v - 0.6f));
            if (r < 0.40f)
            {
                if (r > 0.36f) return Noir;
                if (r > 0.29f) return 0x81958E;
                if (r > 0.26f) return Noir;
                float a = MathF.Atan2(v - 0.6f, c), pale = MathF.Abs(MathF.Sin(1.5f * a + 4f * r));
                return r < 0.07f ? 0x24352Eu : pale > 0.55f ? 0x5FE08Fu : 0x2C8A57u;
            }
            return Joint(u + 1f, 2f, 0.05f, Noir, v < 0.3f ? 0x4C6259u : 0x637F73u);
        }

        private static uint FacadeReserve(float u, float v)
        {
            if (v < 0.04f || v > D - 0.06f) return Noir;
            if (v < 0.17f) return 0x3B3A38;
            if (v > D - 0.16f) return 0x2E2D2B;
            if (v < 0.36f) return Joint(u + v, 0.36f, 0.18f, 0x2B2A28, 0xD8A53A);
            if (v < 0.40f) return Noir;
            return Joint(u, 1.5f, 0.05f, Noir, 0x9A8A63);
        }

        private static void Sol(Toile t, Func<float, float, uint> motif, params float[] p) => t.Poly(motif, 0f, p);

        private static void Fond()
        {
            var t = new Toile(-9f, -17f, 23f, 8f);
            t.Rect(0x0C1018, -9f, -17f, 23f, 8f);

            // sols
            Sol(t, (x, y) =>
                {
                    uint c = (((int)MathF.Floor(x) + (int)MathF.Floor(y)) & 1) == 0 ? 0xBDC1B3u : 0xB1B6A8u;
                    return Joint(x, 1f, 0.03f, 0x9A9F92, Joint(y, 1f, 0.03f, 0x9A9F92, c));
                }, -6f, -2.5f, -4.5f, -4f, 4.5f, -4f, 6f, -2.5f, 6f, 2.5f, 4.5f, 4f, -4.5f, 4f, -6f, 2.5f);
            Sol(t, (x, y) => MathF.Abs(y) < 0.06f ? 0xD9A441u : Joint(x, 1.5f, 0.03f, 0x6C747C, 0x838C94), 6f, -1f, 12f, -1f, 12f, 1f, 6f, 1f);
            Sol(t, (x, y) => Joint(y, 0.5f, 0.035f, 0x47544F, Joint(x + 1.3f * MathF.Floor(y * 2f), 2.6f, 0.03f, 0x47544F, 0x61726C)),
                12f, -3.5f, 20f, -3.5f, 20f, 3.5f, 12f, 3.5f);
            Sol(t, (x, y) => MathF.Abs(x) < 0.06f ? 0xD9A441u : Joint(y, 1.5f, 0.03f, 0x6C747C, 0x838C94), -1f, -8f, 1f, -8f, 1f, -4f, -1f, -4f);
            Sol(t, (x, y) => Joint(x + y, 1.4f, 0.03f, 0x757468, Joint(x - y, 1.4f, 0.03f, 0x757468, 0x8D8C80)), -5f, -14f, 5f, -14f, 5f, -8f, -5f, -8f);

            // façades (murs nord de chaque salle)
            t.Facade(-6f, 2.5f, -4.5f, 4f, D, FacadeRefectoire);
            t.Facade(-4.5f, 4f, 4.5f, 4f, D, FacadeRefectoire);
            t.Facade(4.5f, 4f, 6f, 2.5f, D, FacadeRefectoire);
            t.Facade(6f, 1f, 12f, 1f, D, FacadeCouloir);
            t.Facade(12f, 3.5f, 20f, 3.5f, D, FacadeMachines);
            t.Facade(-5f, -8f, -1f, -8f, D, FacadeReserve);
            t.Facade(1f, -8f, 5f, -8f, D, FacadeReserve);

            // dessus des autres murs : un gros trait noir, comme dans le jeu
            Trait(t, 12f, 1f, 12f, 4.7f); Trait(t, 20f, 4.7f, 20f, -3.5f, 12f, -3.5f, 12f, -1f, 6f, -1f, 6f, -2.5f, 4.5f, -4f, 1f, -4f, 1f, -8f);
            Trait(t, 6f, 1f, 6f, 3.7f); Trait(t, -6f, 3.7f, -6f, -2.5f, -4.5f, -4f, -1f, -4f, -1f, -8f);
            Trait(t, 5f, -6.8f, 5f, -14f, -5f, -14f, -5f, -6.8f);

            // meubles dessinés dans l'image du fond (comme certaines tables du jeu)
            Table(t, 0f, 0f);
            Table(t, -3.6f, -1.6f);
            Lit(t, -4.3f, -12.9f);
            Comptoir(t);
            // papiers au sol, sans collision
            t.RectT(0xE9E9E2, 2.2f, -2.6f, 2.5f, -2.25f);
            t.RectT(0xE9E9E2, 2.45f, -2.75f, 2.8f, -2.5f);

            Dessin(Objet("Fond", "Ship"), t, 5f);
        }

        private static void Trait(Toile t, params float[] p)
        {
            for (int i = 0; i + 3 < p.Length; i += 2) t.Ligne(Noir, 0.13f, p[i], p[i + 1], p[i + 2], p[i + 3]);
        }

        private static void Murs()
        {
            // là où le personnage bute
            Bord("Murs", "Ship",
                 -6f, 2.5f, -4.5f, 4f, 4.5f, 4f, 6f, 2.5f, 6f, 1f, 12f, 1f, 12f, 3.5f, 20f, 3.5f, 20f, -3.5f, 12f, -3.5f, 12f, -1f, 6f, -1f,
                 6f, -2.5f, 4.5f, -4f, 1f, -4f, 1f, -8f, 5f, -8f, 5f, -14f, -5f, -14f, -5f, -8f, -1f, -8f, -1f, -4f, -4.5f, -4f, -6f, -2.5f, -6f, 2.5f);
            // là où le jeu coupe la vue
            Bord("Ombres nord", "Shadow",
                 -6f, -2.5f, -6f, 3.7f, -4.5f, 5.2f, 4.5f, 5.2f, 6f, 3.7f, 6f, 2.2f, 12f, 2.2f, 12f, 4.7f, 20f, 4.7f, 20f, -3.5f, 12f, -3.5f, 12f, -1f, 6f, -1f,
                 6f, -2.5f, 4.5f, -4f, 1f, -4f, 1f, -6.8f, 5f, -6.8f, 5f, -14f, -5f, -14f, -5f, -6.8f, -1f, -6.8f, -1f, -4f, -4.5f, -4f, -6f, -2.5f);
        }

        // ------------------------------------------------------------------ meubles

        private static void Table(Toile t, float cx, float cy)
        {
            // bancs en arc de cercle, puis plateau rond
            for (int b = 0; b < 4; b++)
            {
                float mid = MathF.PI * (0.25f + 0.5f * b);
                foreach ((float z, uint c, float g) in new[] { (0f, Noir, 0.022f), (0.18f, Noir, 0.022f), (0.06f, 0x2B5466u, -0.022f), (0.18f, 0x4B8296u, -0.022f) })
                {
                    var p = new float[4 * 11];
                    for (int i = 0; i <= 10; i++)
                    {
                        float a = mid - 0.5f + 0.1f * i, a2 = mid + 0.5f - 0.1f * i;
                        p[2 * i] = cx + 1.35f * MathF.Cos(a); p[2 * i + 1] = cy + z + 1.35f * MathF.Sin(a);
                        p[22 + 2 * i] = cx + 1.05f * MathF.Cos(a2); p[23 + 2 * i] = cy + z + 1.05f * MathF.Sin(a2);
                    }
                    t.Poly(c, g, p);
                }
            }
            Colonne(t, cx, cy, 0.86f, 0.12f, 0.36f, 0x2B5466, 0x3E86A2);
            t.Ell(0x2F6D86, cx, cy + 0.36f, 0.72f, 0.72f);
            t.Ell(0x4A97B4, cx, cy + 0.36f, 0.66f, 0.66f);
            t.PolyT(0xDDE3E6, cx - 0.35f, cy + 0.2f, cx + 0.05f, cy + 0.12f, cx + 0.12f, cy + 0.42f, cx - 0.28f, cy + 0.5f);
            t.Rect(0x6FD39A, cx - 0.22f, cy + 0.27f, cx - 0.02f, cy + 0.36f);
            t.EllT(0xE0B14A, cx + 0.38f, cy + 0.62f, 0.09f, 0.09f);
        }

        private static void Lit(Toile t, float x, float y)
        {
            Boite(t, x, y, x + 1f, 1.9f, 0.3f, 0x7C8894, 0xDCE4EA);
            t.RectT(0x4C86B8, x, y + 0.3f, x + 1f, y + 1.55f);
            t.RectT(0xF3F5F7, x + 0.15f, y + 1.72f, x + 0.85f, y + 2.08f);
        }

        private static readonly float[] ComptoirSol = { 3.4f, -2.0f, 5.2f, -2.0f, 5.2f, -0.2f, 4.6f, -0.2f, 4.6f, -1.4f, 3.4f, -1.4f };

        private static void Comptoir(Toile t)
        {
            const float h = 0.4f;
            var haut = new float[ComptoirSol.Length];
            for (int i = 0; i < haut.Length; i += 2) { haut[i] = ComptoirSol[i]; haut[i + 1] = ComptoirSol[i + 1] + h; }
            t.PolyT(0xC7B08A, haut);
            t.RectT(0x7E5F47, 3.4f, -2f, 5.2f, -2f + h);
            for (int i = 1; i < 3; i++) t.Ligne(Noir, 0.03f, 3.4f + 0.6f * i, -1.98f, 3.4f + 0.6f * i, -1.62f);
            t.EllT(0xE8ECEE, 3.9f, -1.3f, 0.14f, 0.14f);
        }

        private static void Meubles()
        {
            // --- dessinés dans le fond
            Polygone("Table", "ShortObjects", Cercle(0f, 0f, 1.35f, 14));
            Polygone("Table", "ShortObjects", Cercle(-3.6f, -1.6f, 1.35f, 14));
            Polygone("Bed", "ShortObjects", new[] { -4.3f, -12.9f, -3.3f, -12.9f, -3.3f, -11f, -4.3f, -11f });
            Polygone("Comptoir", "ShortObjects", ComptoirSol);
            Objet("EmergencyConsole", "Objects", 0f, 0.05f).AddComponent<SystemConsole>().MinigamePrefab = _racine.AddComponent<EmergencyMinigame>();

            // --- distributeur (dessin à part), contre le mur nord du réfectoire
            var t = new Toile(-3.9f, 3.3f, -2.7f, 5.4f);
            Boite(t, -3.75f, 3.45f, -2.85f, 0.4f, 1.25f, 0xC2503C, 0xD9705A);
            t.RectT(0x24303A, -3.65f, 3.95f, -3.1f, 4.58f);
            uint[] canettes = { 0xE8C547, 0x5FB878, 0x5C93D6, 0xE07A5F };
            for (int i = 0; i < 12; i++) t.Rect(canettes[(i * 7) % 4], -3.6f + 0.16f * (i % 3), 4.02f + 0.14f * (i / 3), -3.5f + 0.16f * (i % 3), 4.12f + 0.14f * (i / 3));
            t.RectT(0x3C454E, -3.02f, 4.25f, -2.93f, 4.5f);
            t.RectT(0x24303A, -3.6f, 3.58f, -3.1f, 3.76f);
            Boite2D("VendingMachine", t, -3.3f, 3.65f, 0.9f, 0.4f);

            // --- cuve ronde (dessin à part) au milieu de la salle des machines
            t = new Toile(14.5f, -0.8f, 16.5f, 2.8f);
            Colonne(t, 15.5f, 0.3f, 0.75f, 0f, 1.35f, 0x72828A, 0x8FA0A8, 0.6f);
            Bande(t, 0x4C5A61, 0f, 15.5f, 0.3f, 0.75f, 0.6f, -0.72f, 0.72f, 0.03f, 0.2f);
            Bande(t, Noir, 0f, 15.5f, 0.3f, 0.75f, 0.6f, -0.72f, 0.72f, 0.2f, 0.235f);
            Bande(t, Noir, 0.022f, 15.5f, 0.3f, 0.75f, 0.6f, -0.5f, 0.5f, 0.36f, 1.16f);
            Bande(t, 0x3FBF74, -0.022f, 15.5f, 0.3f, 0.75f, 0.6f, -0.5f, 0.5f, 0.36f, 1.16f);
            Bande(t, 0x7BEBA4, 0f, 15.5f, 0.3f, 0.75f, 0.6f, -0.4f, -0.28f, 0.46f, 1.06f);
            t.Ell(0xA9F5C4, 15.6f, 0.5f, 0.06f, 0.06f); t.Ell(0xA9F5C4, 15.8f, 0.75f, 0.04f, 0.04f);
            t.EllT(0x4C5A61, 15.5f, 1.65f, 0.45f, 0.27f);
            t.EllT(0x56D98A, 15.5f, 1.65f, 0.28f, 0.17f);
            GameObject cuve = Objet("Cuve", "Objects", 15.5f, 0.3f);
            Dessin(cuve, t, 0f);
            cuve.AddComponent<PolygonCollider2D>().Paths.Add(Pts(Cercle(0f, 0f, 0.75f, 16)));

            // --- pupitre (dessin à part) contre le mur est
            t = new Toile(18.4f, -1.3f, 20.1f, 1.7f);
            Boite(t, 18.9f, -1f, 19.9f, 2f, 0.45f, 0x4F5B66, 0x7C8A96);
            for (int i = 0; i < 3; i++)
            {
                t.RectT(0x1D2A33, 19.05f, -0.4f + 0.62f * i, 19.75f, 0.05f + 0.62f * i);
                t.Rect(i == 1 ? 0xE8A33Du : 0x5FD0E0u, 19.12f, -0.33f + 0.62f * i, 19.5f, -0.02f + 0.62f * i);
            }
            t.RectT(0x36414B, 19.1f, -0.9f, 19.7f, -0.68f);
            Boite2D("ConsoleMoteur", t, 19.4f, 0f, 1f, 2f);
            Objet("TacheMoteur", "Objects", 19.4f, 0f).AddComponent<global::Console>();

            // --- caisses et bidons de la réserve (dessins à part)
            t = new Toile(-4.5f, -10.1f, -3f, -8f);
            Boite(t, -4.3f, -9.8f, -3.2f, 0.75f, 0.75f, 0xA9824E, 0xC9A268);
            t.Ligne(0x7B5B33, 0.06f, -4.2f, -9.7f, -3.3f, -9.15f);
            t.Ligne(0x7B5B33, 0.06f, -4.2f, -9.15f, -3.3f, -9.7f);
            t.Ligne(0x8E6B3E, 0.05f, -4.2f, -8.68f, -3.3f, -8.68f);
            Boite2D("Crate", t, -3.75f, -9.425f, 1.1f, 0.75f);
            t = new Toile(-3.1f, -10.3f, -1.6f, -8.6f);
            Boite(t, -2.9f, -10.1f, -1.9f, 0.6f, 0.5f, 0x4F7F86, 0x6FA3AA);
            t.RectT(0xE9E4D3, -2.6f, -9.97f, -2.2f, -9.75f);
            Boite2D("Crate", t, -2.4f, -9.8f, 1f, 0.6f);
            CaisseTournee();
            Bidon(3.3f, -9.2f, 0xB8483A); Bidon(4.15f, -9.45f, 0x4B79A8); Bidon(3.75f, -10.2f, 0xB8483A);

            // --- table rectangulaire (dessin à part)
            t = new Toile(0.3f, -13f, 3.2f, -11f);
            foreach (float x in new[] { 0.65f, 2.75f }) t.RectT(0x4A4F57, x, -12.6f, x + 0.12f, -12.2f);
            t.RectT(0x9C7A55, 0.55f, -12.28f, 2.95f, -12.14f);
            t.RectT(0xC59C6C, 0.55f, -12.14f, 2.95f, -11.2f);
            t.RectT(0xE8ECEE, 1.2f, -11.9f, 1.7f, -11.55f);
            Boite2D("StorageTable", t, 1.75f, -12.05f, 2.4f, 0.95f);

            // --- plante en pot (dessin à part)
            t = new Toile(4f, 0.9f, 5.6f, 3.1f);
            Colonne(t, 4.8f, 1.5f, 0.24f, 0f, 0.32f, 0xB06A44, 0x5A3B28, 0.6f);
            for (int i = 0; i < 9; i++)
            {
                float a = MathF.PI * (0.1f + 0.1f * i), l = 0.55f + 0.18f * MathF.Sin(i * 2.4f);
                float ex = 4.8f + l * MathF.Cos(a) * 0.75f, ey = 1.95f + l * MathF.Sin(a);
                t.Ligne(Noir, 0.2f, 4.8f, 1.85f, ex, ey);
                t.Ligne(i % 2 == 0 ? 0x4F9E58u : 0x3E8A4Cu, 0.12f, 4.8f, 1.85f, ex, ey);
            }
            GameObject plante = Objet("Plante", "Objects", 4.8f, 1.5f);
            Dessin(plante, t, 0f);
            plante.AddComponent<CircleCollider2D>().radius = 0.24f;
        }

        private static void Polygone(string nom, string calque, float[] p) => Objet(nom, calque).AddComponent<PolygonCollider2D>().Paths.Add(Pts(p));

        private static void Boite2D(string nom, Toile t, float cx, float cy, float w, float h)
        {
            GameObject go = Objet(nom, "Objects", cx, cy);
            Dessin(go, t, 0f);
            go.AddComponent<BoxCollider2D>().size = new Vector2(w, h);
        }

        private static void Bidon(float x, float y, uint c)
        {
            var t = new Toile(x - 0.6f, y - 0.6f, x + 0.6f, y + 1.3f);
            Colonne(t, x, y, 0.36f, 0f, 0.62f, c, Toile.Melange(c, 0xFFFFFF, 0.25f), 0.55f);
            foreach (float z in new[] { 0.18f, 0.42f }) Bande(t, Toile.Melange(c, 0, 0.45f), 0f, x, y, 0.36f, 0.55f, -0.34f, 0.34f, z, z + 0.05f);
            t.EllT(Toile.Melange(c, 0, 0.35f), x + 0.12f, y + 0.68f, 0.07f, 0.045f);
            GameObject go = Objet("Barrel", "Objects", x, y);
            Dessin(go, t, 0f);
            go.AddComponent<CircleCollider2D>().radius = 0.36f;
        }

        private static void CaisseTournee()
        {
            // base tournée de 28 degrés
            const float cx = -1.2f, cy = -12.4f, a = 28f * MathF.PI / 180f, hx = 0.6f, hy = 0.45f, h = 0.6f;
            var b = new float[8];
            for (int i = 0; i < 4; i++)
            {
                float u = i == 0 || i == 3 ? -hx : hx, v = i < 2 ? -hy : hy;
                b[2 * i] = cx + u * MathF.Cos(a) - v * MathF.Sin(a); b[2 * i + 1] = cy + u * MathF.Sin(a) + v * MathF.Cos(a);
            }
            var t = new Toile(-2.3f, -13.5f, 0f, -11f);
            t.PolyT(0xD0AE73, b[0], b[1] + h, b[2], b[3] + h, b[4], b[5] + h, b[6], b[7] + h);
            t.PolyT(0xAD8A53, b[0], b[1], b[2], b[3], b[2], b[3] + h, b[0], b[1] + h);
            t.PolyT(0x8F6F40, b[6], b[7], b[0], b[1], b[0], b[1] + h, b[6], b[7] + h);
            // l'autre flanc, tourné vers le nord-est, n'est pas visible
            GameObject go = Objet("Crate", "Objects", cx, cy);
            Dessin(go, t, 0f);
            var local = new float[8];
            for (int i = 0; i < 8; i += 2) { local[i] = b[i] - cx; local[i + 1] = b[i + 1] - cy; }
            go.AddComponent<PolygonCollider2D>().Paths.Add(Pts(local));
        }

        private static void Porte()
        {
            GameObject go = Objet("Porte", "Objects", 0f, -6f);
            var porte = go.AddComponent<SomeKindaDoor>();
            var t = new Toile(-1.1f, -6.2f, 1.1f, -4.6f);
            t.RectT(0x8C97A2, -1f, -6f, 0f, -4.9f);
            t.RectT(0x8C97A2, 0f, -6f, 1f, -4.9f);
            for (int i = -1; i <= 1; i += 2) t.RectT(0xD9A441, i * 0.5f - 0.3f, -5.6f, i * 0.5f + 0.3f, -5.45f);
            Dessin(go, t, 0f);
            GameObject corps = Objet("PorteCorps", "Ship", 0f, -5.9f, go.transform);
            corps.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            var box = corps.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2f, 0.2f);
            GameObject ombre = Objet("PorteOmbre", "Shadow", 0f, -4.95f, go.transform);
            ombre.transform.localPosition = new Vector3(0f, 1.05f, 0f);
            var sh = ombre.AddComponent<BoxCollider2D>();
            sh.size = new Vector2(2f, 0.1f);
            porte.Box = box; porte.ShadowBox = sh;
        }

        /// <summary>Ferme ou ouvre la porte du couloir sud.</summary>
        public static void FermerPorte(bool fermee)
        {
            foreach (SomeKindaDoor d in _racine.transform.GetComponentsInChildren<SomeKindaDoor>(true))
            {
                d.Box.enabled = d.ShadowBox.enabled = fermee;
                d.gameObject.GetComponent<SpriteRenderer>().enabled = fermee;
            }
        }
    }
}
