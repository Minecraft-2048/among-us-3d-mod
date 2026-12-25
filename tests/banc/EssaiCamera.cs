using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using AmongUs3D;

namespace Banc
{
    /// <summary>
    /// Essaie la vue de derrière depuis tous les endroits où l'on marche, dans toutes les directions : la caméra ne doit entrer ni dans
    /// un mur, ni dans un plafond, ni dans le dessus d'une porte, et elle ne doit pas sauter quand on passe une porte.
    /// </summary>
    internal static class EssaiCamera
    {
        public static void Lancer(WallSystem walls, ModelMap modele)
        {
            WalkGrid plan = walls.Plan;
            if (plan == null) { System.Console.WriteLine("caméra : pas de plan"); return; }
            float mur = M.Clamp(ModConfig.WallHeight.Value, 0.3f, 10f);
            var linteaux = new List<(float X0, float Y0, float X1, float Y1, float Open, float Half)>();
            if (modele == null) linteaux.AddRange(walls.Lintels);
            else foreach (ModelMap.Passage p in modele.Passages) linteaux.Add((p.X0, p.Y0, p.X1, p.Y1, ModelMap.DoorHeight, ModelMap.DoorHalf));

            // 1) partout, dans toutes les directions
            plan.ToWall(0f, 0f);
            int pas = Math.Max(1, (int)MathF.Round(0.4f / plan.Cell));
            long essais = 0, dansMur = 0, dansPlafond = 0, dansPorte = 0;
            var exemples = new List<string>();
            object verrou = new object();
            Parallel.For(0, plan.H / pas, j =>
            {
                long n = 0, m = 0, h = 0, l = 0;
                var ex = new List<string>();
                for (int i = 0; i < plan.W / pas; i++)
                {
                    float px = plan.X(i * pas), py = plan.Y(j * pas);
                    if (!plan.IsOpen(px, py) || plan.ToWall(px, py) < 0.2f) continue; // le personnage a un rayon de 0,22
                    for (int lacet = 0; lacet < 360; lacet += 20)
                    for (int tangage = -60; tangage <= 40; tangage += 20)
                    for (int z = 0; z < 3; z++)
                    {
                        ChaseCamera.Place c = Place(walls, modele, px, py, lacet, tangage, z == 0 ? 1f : z == 1 ? 0.5f : 1.8f, mur, out float fx, out float fy);
                        ChaseCamera.At(c, c.Target, px, py, fx, fy, out float x, out float y, out float haut);
                        n++;
                        string faute = Faute(plan, modele, linteaux, x, y, haut, mur);
                        if (faute == null) continue;
                        if (faute == "mur") m++; else if (faute == "plafond") h++; else l++;
                        ex.Add(FormattableString.Invariant($"{faute,-8}({px:0.0},{py:0.0}) lacet {lacet} tangage {tangage} zoom {z} -> ({x:0.00},{y:0.00}) hauteur {haut:0.00}"));
                    }
                }
                lock (verrou) { essais += n; dansMur += m; dansPlafond += h; dansPorte += l; exemples.AddRange(ex); }
            });
            System.Console.WriteLine(FormattableString.Invariant($"caméra : {essais} positions essayées ; dans un mur {dansMur}, dans un plafond {dansPlafond}, dans le dessus d'une porte {dansPorte} ({linteaux.Count} portes)"));
            for (int i = 0; i < exemples.Count; i += Math.Max(1, exemples.Count / 12)) System.Console.WriteLine("  " + exemples[i]);

            // 2) en marchant à travers chaque porte, 60 images par seconde : la caméra avance sans sauter
            const float dt = 1f / 60f, vitesse = 3f;
            float pire = 0f;
            string ou = "";
            int sauts = 0, marches = 0, images = 0, dedans = 0, long_ = 0;
            foreach (var d in linteaux)
            {
                float dx = d.X1 - d.X0, dy = d.Y1 - d.Y0, len = MathF.Sqrt(dx * dx + dy * dy), mx = 0.5f * (d.X0 + d.X1), my = 0.5f * (d.Y0 + d.Y1);
                if (len < 0.1f) continue;
                for (int sens = -1; sens <= 1; sens += 2)
                for (int tangage = -40; tangage <= 20; tangage += 10)
                {
                    float nx = -dy / len * sens, ny = dx / len * sens, lacet = MathF.Atan2(nx, ny) / M.Deg2Rad, distance = -1f;
                    marches++;
                    int suite = 0;
                    for (float s = -1f; s < 3.5f; s += vitesse * dt)
                    {
                        float px = mx + nx * s, py = my + ny * s, avant = distance;
                        if (!plan.IsOpen(px, py) || plan.ToWall(px, py) < 0.2f) break;
                        ChaseCamera.Place c = Place(walls, modele, px, py, lacet, tangage, 1f, mur, out float fx, out float fy);
                        distance = ChaseCamera.Glide(distance, c, dt);
                        ChaseCamera.At(c, distance, px, py, fx, fy, out float x, out float y, out float haut);
                        images++;
                        if (Faute(plan, modele, linteaux, x, y, haut, mur) != null) { dedans++; long_ = Math.Max(long_, ++suite); } else suite = 0;
                        if (avant < 0f) continue;
                        float saut = MathF.Abs(distance - avant);
                        if (saut > 0.3f) sauts++;
                        if (saut > pire) { pire = saut; ou = FormattableString.Invariant($"porte ({mx:0.0},{my:0.0}) lacet {lacet:0} tangage {tangage}, {s:0.00} après elle"); }
                    }
                }
            }
            System.Console.WriteLine(FormattableString.Invariant($"caméra : {marches} passages de porte, {images} images ; {sauts} sauts de plus de 0,3 ; plus grand saut {pire:0.00} {ou} ; {dedans} images dans un obstacle, {long_} de suite au plus"));
        }

        /// <summary>Ce dans quoi se trouve la caméra : « mur », « plafond », « porte », ou null si elle est à l'air libre.</summary>
        private static string Faute(WalkGrid plan, ModelMap modele, List<(float X0, float Y0, float X1, float Y1, float Open, float Half)> linteaux, float x, float y, float haut, float mur)
        {
            if (Muree(plan, x, y, mur)) return "mur";
            if (haut > (modele != null ? modele.CeilingAt(x, y, mur) : mur) - 0.05f) return "plafond";
            foreach (var d in linteaux)
                if (haut > d.Open - 0.03f && Ecart(x, y, d.X0, d.Y0, d.X1, d.Y1) < d.Half + 0.02f) return "porte";
            return null;
        }

        private static ChaseCamera.Place Place(WallSystem walls, ModelMap modele, float px, float py, float lacet, float tangage, float zoom, float mur, out float fx, out float fy)
        {
            M.YawBasis(lacet, out fx, out fy, out _, out _);
            float dist = ModConfig.ThirdPersonDistance.Value * zoom, h = ChaseCamera.Pivot + (ModConfig.ThirdPersonHeight.Value - ChaseCamera.Pivot) * zoom;
            return ChaseCamera.Find(px, py, fx, fy, tangage, dist, h, mur, modele != null || walls.Roofed, walls, modele);
        }

        /// <summary>Vrai au cœur d'un mur ou hors de la carte : la case et toutes ses voisines sont pleines.</summary>
        private static bool Muree(WalkGrid plan, float x, float y, float mur)
        {
            for (int b = -1; b <= 1; b++)
            for (int a = -1; a <= 1; a++)
                if (plan.HeightAt(x + a * plan.Cell, y + b * plan.Cell) < mur - 0.01f) return false;
            return true;
        }

        private static float Ecart(float x, float y, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy, t = l2 > 0f ? M.Clamp01(((x - ax) * dx + (y - ay) * dy) / l2) : 0f;
            float ex = x - ax - t * dx, ey = y - ay - t * dy;
            return MathF.Sqrt(ex * ex + ey * ey);
        }
    }
}
