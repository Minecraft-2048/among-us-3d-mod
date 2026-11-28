using System;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Le « tampon » des mods qu'exigent les règles d'Innersloth pour les mods d'Among Us
    /// (https://www.innersloth.com/among-us-mod-policy/) : le jeu l'affiche lui-même en haut à droite, pendant toute la
    /// partie, une fois que ModManager.ShowModStamp() a été appelé. Appelé chaque seconde dès que le ModManager existe
    /// (créé à l'écran de démarrage), pour qu'il reste affiché même si le jeu recrée le ModManager.
    /// </summary>
    internal static class ModStamp
    {
        private static float _next;
        private static bool _reported, _failureReported;

        public static void Tick()
        {
            if (Time.unscaledTime < _next) return;
            _next = Time.unscaledTime + 1f;
            try
            {
                // InstanceExists d'abord : Instance créerait un ModManager vide s'il n'y en a pas encore
                if (!DestroyableSingleton<ModManager>.InstanceExists) return;
                ModManager m = DestroyableSingleton<ModManager>.Instance;
                if (m is null) return;
                m.ShowModStamp();
                if (!_reported)
                {
                    _reported = true;
                    AmongUs3DPlugin.Logger.LogInfo("Tampon des mods d'Among Us affiché en haut à droite (exigé par les règles d'Innersloth).");
                }
            }
            catch (Exception e)
            {
                if (!_failureReported)
                {
                    _failureReported = true;
                    AmongUs3DPlugin.Logger.LogWarning("Tampon des mods impossible à afficher : " + e.Message);
                }
            }
        }
    }
}
