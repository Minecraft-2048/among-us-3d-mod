using System;
using System.IO;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Images de décor rangées dans le mod lui-même. Toutes sont dessinées par les scripts du dossier cartes3d :
    /// aucune ne vient du jeu.
    /// </summary>
    internal static class Skins
    {
        /// <summary>Dossier des images du décor habituel (murs, plafond) et de celles de la carte modélisée.</summary>
        public const string Decor = "AmongUs3D.Decor3D.", Map = "AmongUs3D.Carte3D.";

        public static Stream Open(string folder, string file) => typeof(Skins).Assembly.GetManifestResourceStream(folder + file);

        /// <summary>Charge une image avec ses versions réduites (elle reste nette de près et ne scintille pas de loin).</summary>
        public static Texture2D Load(string folder, string file, bool repeat)
        {
            Stream s = Open(folder, file);
            if (s == null) throw new FileNotFoundException(file);
            byte[] bytes;
            using (s)
            using (var ms = new MemoryStream()) { s.CopyTo(ms); bytes = ms.ToArray(); }
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "AU3D_" + file };
            if (!ImageConversion.LoadImage(tex, bytes)) { U.SafeDestroy(tex); throw new InvalidDataException("image illisible : " + file); }
            tex.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Trilinear;
            U.Aniso(tex, Platform.IsMobile ? 2 : 12);
            return tex;
        }
    }
}
