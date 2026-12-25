using System;
using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Couleurs des sommets d'un maillage souvent recalculées : remplies ici, puis copiées d'un bloc dans la mémoire du jeu
    /// (une écriture case par case passe par un appel protégé à chaque couleur, bien plus lent sur de gros maillages).
    /// </summary>
    internal sealed class ColorBuffer
    {
        /// <summary>Couleurs au format 0xAABBGGRR.</summary>
        public readonly int[] Data;
        private readonly Il2CppStructArray<Color32> _native;
        private static int _bulk; // 0 = pas encore essayé, 1 = copie d'un bloc possible, -1 = impossible

        public ColorBuffer(int count)
        {
            Data = new int[count];
            _native = new Il2CppStructArray<Color32>(count);
        }

        public static int Pack(int r, int g, int b, int a) => r | (g << 8) | (b << 16) | (a << 24);

        /// <summary>Copie les couleurs et rend le tableau à donner au maillage.</summary>
        public Il2CppStructArray<Color32> Flush()
        {
            if (_bulk == 0) _bulk = Probe(_native) ? 1 : -1;
            if (_bulk > 0)
            {
                Marshal.Copy(Data, 0, Start(_native), Data.Length);
                return _native;
            }
            for (int i = 0; i < Data.Length; i++)
            {
                int c = Data[i];
                _native[i] = U.C32((byte)c, (byte)(c >> 8), (byte)(c >> 16), (byte)(c >> 24));
            }
            return _native;
        }

        /// <summary>Première case d'un tableau du jeu : après l'en-tête (type, verrou, bornes, longueur).</summary>
        private static IntPtr Start(Il2CppStructArray<Color32> a) => IntPtr.Add(a.Pointer, 4 * IntPtr.Size);

        /// <summary>Vérifie une fois que les cases sont bien là où on les attend : écrites par la voie normale, relues directement.</summary>
        private static bool Probe(Il2CppStructArray<Color32> a)
        {
            try
            {
                if (a.Pointer == IntPtr.Zero || a.Length < 2) return false;
                int last = a.Length - 1;
                Color32 first = a[0], end = a[last];
                a[0] = U.C32(1, 2, 3, 4);
                a[last] = U.C32(201, 202, 203, 204);
                bool ok = Marshal.ReadInt32(Start(a)) == Pack(1, 2, 3, 4) && Marshal.ReadInt32(IntPtr.Add(Start(a), 4 * last)) == Pack(201, 202, 203, 204);
                a[0] = first;
                a[last] = end;
                return ok;
            }
            catch (Exception e)
            {
                Safe.Report("Copie rapide des couleurs", e);
                return false;
            }
        }
    }
}
