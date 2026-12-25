using System;

namespace AmongUs3D
{
    /// <summary>
    /// Vue de derrière : la caméra tourne autour de la tête du personnage. Regarder vers le bas la fait monter (et inversement), comme
    /// la vue arrière de Minecraft. Elle ne traverse ni mur ni plafond, et passe sous le dessus des portes : au besoin, elle se rapproche.
    /// </summary>
    internal static class ChaseCamera
    {
        /// <summary>Hauteur du point autour duquel elle tourne : la tête du personnage.</summary>
        public const float Pivot = 0.55f;

        internal struct Place
        {
            public float Cos, Sin;   // du personnage vers la caméra : à plat, et vers le haut
            public float Pitch;      // inclinaison du regard, en degrés
            public float Target;     // distance voulue, dessus des portes compris
            public float Limit;      // distance à ne dépasser à aucun moment : mur ou plafond
        }

        /// <param name="fx">direction du regard sur la carte (longueur 1)</param>
        /// <param name="dist">distance et hauteur voulues, sans obstacle</param>
        /// <param name="roofed">il y a un plafond : la caméra reste dessous</param>
        /// <param name="model">carte modélisée affichée, ou null pour le décor fait avec les dessins du jeu</param>
        public static Place Find(float px, float py, float fx, float fy, float pitch, float dist, float height, float wallsTop, bool roofed, WallSystem walls, ModelMap model)
        {
            float rest = MathF.Atan2(height - Pivot, dist) / M.Deg2Rad;
            float reach = MathF.Sqrt(dist * dist + (height - Pivot) * (height - Pivot));
            float er = M.Clamp(rest - pitch, -8f, 84f) * M.Deg2Rad, cos = MathF.Cos(er), sin = MathF.Sin(er);
            float back = reach * cos, rise = reach * sin;
            float k = 1f;
            if (back > 0.05f && (roofed || Pivot + rise < wallsTop)) // sans plafond, elle peut monter au-dessus des murs
            {
                float t = walls.ClipFractionWide(px, py, px - fx * back, py - fy * back, 0.14f);
                if (t < 1f) k = MathF.Max(0.03f, t - 0.22f / back);
            }
            // chaque salle de la carte modélisée a son plafond
            if (model != null) k = Shorten(k, model.UnderCeilings(px, py, Pivot, px - fx * back * k, py - fy * back * k, Pivot + rise * k, 0.13f));
            else if (roofed && rise > 0.01f) k = MathF.Min(k, MathF.Max(0.03f, (wallsTop - 0.16f - Pivot) / rise));
            float limit = k;
            if (model != null) k = Shorten(k, model.UnderDoors(px, py, Pivot, px - fx * back * k, py - fy * back * k, Pivot + rise * k, 0.13f));
            else if (roofed) k = Shorten(k, walls.UnderDoors(px, py, Pivot, px - fx * back * k, py - fy * back * k, Pivot + rise * k, 0.13f));
            return new Place { Cos = cos, Sin = sin, Pitch = pitch - rest, Target = reach * k, Limit = reach * limit }; // regarde toujours la tête
        }

        private static float Shorten(float k, float t) => t < 1f ? MathF.Max(0.03f, k * t - 0.02f) : k;

        /// <summary>
        /// Distance de l'image suivante. Un mur la réduit tout de suite ; sinon elle glisse, pour que la caméra ne saute pas quand le
        /// personnage passe une porte ou un coin. Une valeur négative (première image) prend directement la bonne distance.
        /// </summary>
        public static float Glide(float current, in Place p, float dt)
        {
            if (current < 0f) return p.Target;
            current += (p.Target - current) * (1f - MathF.Exp(-dt * (p.Target < current ? 16f : 7f)));
            return MathF.Min(current, p.Limit);
        }

        /// <summary>Position de la caméra à cette distance du personnage ; « height » : au-dessus du sol où il se tient.</summary>
        public static void At(in Place p, float distance, float px, float py, float fx, float fy, out float x, out float y, out float height)
        {
            x = px - fx * p.Cos * distance;
            y = py - fy * p.Cos * distance;
            height = MathF.Max(0.12f, Pivot + p.Sin * distance);
        }
    }
}
