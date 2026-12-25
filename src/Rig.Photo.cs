using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Photos de la carte vue de dessus, prises avec la caméra du sol pendant la construction du décor 3D.</summary>
    internal sealed partial class Rig
    {
        /// <param name="floorMask">calques que montre le sol 3D (le même masque que pour <see cref="UpdateFloor"/>)</param>
        public IMapCamera MapCamera(int floorMask) => new Photographer(this, floorMask);

        /// <summary>
        /// Emprunte la caméra du sol, la règle comme pour le sol, puis lit ses images. Les images ne quittent pas la mémoire :
        /// le mod n'en tire que des mesures et des couleurs.
        /// </summary>
        private sealed class Photographer : IMapCamera
        {
            private readonly Rig _rig;
            private readonly int _mask;
            private readonly Dictionary<int, (RenderTexture Rt, Texture2D Tex)> _sizes = new Dictionary<int, (RenderTexture, Texture2D)>();
            private MeshRenderer _shadow;
            private bool _shadowWasOn, _ready, _rootWasOff;
            private Vector3 _oldPos;
            private float _oldSize;

            public Photographer(Rig rig, int mask) { _rig = rig; _mask = mask; }

            public bool Begin()
            {
                Camera cam = _rig._floorCam, main = _rig.Main;
                if (_rig._autoFloor || cam == null || main == null) return false;
                // À la construction d'une carte, la vue 3D est encore éteinte : une caméra éteinte pourrait ne rien photographier.
                _rootWasOff = !_rig.Root.activeSelf;
                if (_rootWasOff) _rig.Root.SetActive(true);
                Transform t = cam.transform;
                _oldPos = t.position;
                _oldSize = cam.orthographicSize;
                t.rotation = U.Quat(0f, 0f, 0f, 1f);
                cam.nearClipPlane = main.nearClipPlane;
                cam.farClipPlane = main.farClipPlane;
                cam.transparencySortMode = main.transparencySortMode;
                cam.transparencySortAxis = main.transparencySortAxis;
                Color bg = main.backgroundColor;
                bg.a = 1f;
                cam.backgroundColor = bg;
                // Personnages exclus par leur calque : à cet instant ils ne sont pas encore suivis par le mod.
                cam.cullingMask = _mask & ~(1 << _rig.Layer3D) & ~(1 << _rig.LayerMini) & ~_rig.EntityLayersMask();
                _shadow = Game.ShadowQuad;
                try { _shadowWasOn = _shadow != null && _shadow.enabled; if (_shadowWasOn) _shadow.enabled = false; }
                catch { _shadowWasOn = false; }
                _ready = true;
                return true;
            }

            public MapPhoto Take(float x0, float y0, float side, int px)
            {
                if (!_ready || side <= 0f) return null;
                if (!_sizes.TryGetValue(px, out (RenderTexture Rt, Texture2D Tex) s))
                {
                    s.Rt = new RenderTexture(px, px, 16) { name = "AU3D_PhotoCarte" };
                    s.Rt.Create();
                    s.Tex = new Texture2D(px, px, TextureFormat.RGBA32, false) { name = "AU3D_PixelsCarte" };
                    _sizes[px] = s;
                }
                Camera cam = _rig._floorCam;
                cam.targetTexture = s.Rt;
                cam.orthographicSize = side * 0.5f;
                cam.transform.position = U.V3(x0 + side * 0.5f, y0 + side * 0.5f, _rig.Main.transform.position.z);
                cam.Render();

                RenderTexture prev = RenderTexture.active;
                try
                {
                    RenderTexture.active = s.Rt;
                    s.Tex.ReadPixels(new Rect(0f, 0f, px, px), 0, 0);
                    s.Tex.Apply(false);
                }
                finally { RenderTexture.active = prev; }
                Il2CppStructArray<Color32> data = s.Tex.GetPixels32();
                int n = px * px;
                if (data == null || data.Length < n) return null;
                var rgb = new byte[3 * n];
                for (int k = 0, q = 0; k < n; k++)
                {
                    Color32 c = data[k];
                    rgb[q++] = c.r; rgb[q++] = c.g; rgb[q++] = c.b;
                }
                return new MapPhoto(x0, y0, px / side, px, px, rgb);
            }

            public void End()
            {
                Camera cam = _rig._floorCam;
                try
                {
                    cam.targetTexture = _rig._floorRT;
                    cam.orthographicSize = _oldSize;
                    cam.transform.position = _oldPos;
                }
                catch (Exception e) { Safe.Report("Photo de la carte : fin", e); }
                if (_shadowWasOn)
                {
                    try { _shadow.enabled = true; } catch { /* ignoré */ }
                }
                foreach ((RenderTexture rt, Texture2D tex) in _sizes.Values)
                {
                    try { rt.Release(); } catch { /* ignoré */ }
                    U.SafeDestroy(rt);
                    U.SafeDestroy(tex);
                }
                _sizes.Clear();
                _ready = false;
                if (_rootWasOff && U.Alive(_rig.Root)) _rig.Root.SetActive(false);
            }
        }
    }
}
