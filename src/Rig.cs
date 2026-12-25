using System;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Ensemble des caméras ajoutées par le mod :
    ///  - FloorCam : vue de dessus (orthographique) de la carte autour du joueur, rendue dans une texture
    ///               appliquée sur le sol 3D. Les personnages en sont exclus (ils sont en 3D).
    ///  - Cam3D    : caméra perspective à hauteur des yeux ; dessine murs, sol et personnages.
    ///  - MiniCam  : petite copie exacte de la vue 2D d'origine (avec l'obscurité du jeu) + flèche de direction.
    ///  - UiCam    : redessine l'interface du jeu (calque UI) par-dessus la 3D, exactement comme la caméra 2D.
    /// La caméra principale du jeu n'est jamais modifiée (elle continue de servir aux clics, au HUD, etc.).
    /// </summary>
    internal sealed partial class Rig
    {
        public Camera Main { get; private set; }
        public GameObject Root { get; private set; }
        public int Layer3D { get; private set; }
        public int LayerMini { get; private set; }

        private Camera _cam3D, _floorCam, _uiCam, _miniCam;
        private RenderTexture _floorRT;  // la carte entière vue de dessus : elle peint aussi les murs et les meubles 3D
        private RenderTexture _groundRT; // le sol seul : sans les dessins déjà dressés en 3D (meubles, portes)
        private Material _groundMat;
        private int _rtSize;
        private float _floorHalf;
        private GameObject _floorGo;
        private Mesh _floorMesh;
        private Material _floorMat;
        private ColorBuffer _floorColors;
        private float[] _floorX, _floorY;                           // place de chaque sommet autour du centre du sol
        private float _floorPx = float.NaN, _floorPy;
        private bool _floorStale = true, _floorTurn, _twoPass;      // textures du sol à refaire toutes les deux, ou une fois sur deux
        private int _floorMask;
        /// <summary>Le sol n'avance que par pas de cette taille : ses textures restent valables entre deux pas.</summary>
        private const float FloorStep = 1.5f;
        // relief : place de chaque sommet du sol autour de son centre, et sommets mis à jour quand le sol se déplace
        private Il2CppStructArray<Vector3> _floorVerts;
        private float _floorZx = float.NaN, _floorZy;
        private bool _floorRaised;
        private float _lastRadius = -1f, _lastAmbient = -1f;
        private bool _lastFull;
        private GameObject _arrowGo;
        private Mesh _arrowMesh;
        private Material _arrowMat;
        // plafond : grille calée sur son motif (dalles), éclairée comme le sol
        private const float CeilTile = 4f;
        private GameObject _ceilGo;
        private Mesh _ceilMesh;
        private Material _ceilMat;
        private Texture2D _ceilTex;
        private ColorBuffer _ceilColors;
        private float[] _ceilX, _ceilY;
        private float _ceilHalf = -1f, _ceilTile = CeilTile;
        private bool _ceilPlates;                                   // dalles nettes (les lampes sont alors de vrais objets)
        private float _ceilCx = float.NaN, _ceilCy, _ceilRadius, _ceilAmbient;
        private RoomLight _ceilLight;
        private int _previousAA = -1;
        // flèches posées sur le sol autour du conduit où se trouve le joueur
        private readonly System.Collections.Generic.List<GameObject> _ventArrows = new System.Collections.Generic.List<GameObject>();
        private Mesh _ventArrowMesh;
        private MeshRenderer _swappedShadowQuad;
        private int _shadowQuadLayer = -1;
        private int _uiLayer = -2;

        public Shader SpriteShader { get; private set; }

        public bool IsAlive => U.Alive(Root) && U.Alive(Main) && U.Alive(_uiCam) && U.Alive(_cam3D);

        public static Rig Create(Camera main, int layer3D, int layerMini)
        {
            var rig = new Rig { Main = main, Layer3D = layer3D, LayerMini = layerMini };
            try
            {
                rig.Build();
                return rig;
            }
            catch
            {
                rig.Destroy();
                throw;
            }
        }

        private void Build()
        {
            SpriteShader = Shader.Find("Sprites/Default");
            if (SpriteShader == null) throw new InvalidOperationException("Shader 'Sprites/Default' introuvable.");

            Root = new GameObject("AmongUs3D_World");
            Root.layer = Layer3D;

            // ---- caméra 3D
            _cam3D = NewCamera("AU3D_Camera3D", Root.transform);
            _cam3D.orthographic = false;
            _cam3D.nearClipPlane = 0.02f;
            _cam3D.farClipPlane = 150f;
            _cam3D.clearFlags = CameraClearFlags.SolidColor;
            _cam3D.cullingMask = 1 << Layer3D;
            // Lissage des bords (réglage AntiCrenelage) : l'écran entier passe en multi-échantillonnage.
            int aa = ModConfig.AntiAliasing.Value;
            if (aa == 2 || aa == 4 || aa == 8)
            {
                try
                {
                    _previousAA = QualitySettings.antiAliasing;
                    if (_previousAA != aa) QualitySettings.antiAliasing = aa;
                    _cam3D.allowMSAA = true;
                }
                catch (Exception e) { Safe.Report("QualitySettings.antiAliasing", e); }
            }

            bool mobile = Platform.IsMobile;
            if (!mobile) Anisotropy.Enable();

            // ---- sol : caméra orthographique vers une texture
            int size = ModConfig.FloorTextureSize.Value;
            if (size <= 0) size = mobile ? 1024 : Safe.Get("SystemInfo", BestFloorSize, 2048);
            _rtSize = Math.Max(256, Math.Min(4096, size));
            _floorRT = new RenderTexture(_rtSize, _rtSize, 16) { name = "AU3D_Floor" };
            U.Mips(_floorRT);
            _floorRT.filterMode = FilterMode.Trilinear;
            _floorRT.wrapMode = TextureWrapMode.Clamp;
            U.Aniso(_floorRT, mobile ? 2 : 16);
            _floorRT.Create();
            _groundRT = new RenderTexture(_rtSize, _rtSize, 16) { name = "AU3D_Ground" };
            U.Mips(_groundRT);
            _groundRT.filterMode = FilterMode.Trilinear;
            _groundRT.wrapMode = TextureWrapMode.Clamp;
            U.Aniso(_groundRT, mobile ? 2 : 16);
            _groundRT.Create();

            _floorCam = NewCamera("AU3D_FloorCamera", Root.transform);
            _floorCam.enabled = false; // rendu manuel (voir RenderFloor)
            _floorCam.orthographic = true;
            _floorCam.clearFlags = CameraClearFlags.SolidColor;
            _floorCam.targetTexture = _floorRT;

            _floorMat = new Material(SpriteShader) { name = "AU3D_FloorMat" };
            _floorMat.mainTexture = _floorRT;
            _groundMat = new Material(SpriteShader) { name = "AU3D_GroundMat" };
            _groundMat.mainTexture = _groundRT;
            _floorGo = new GameObject("AU3D_Floor");
            _floorGo.layer = Layer3D;
            _floorGo.transform.SetParent(Root.transform, false);
            _floorMesh = new Mesh { name = "AU3D_FloorMesh" };
            _floorGo.AddComponent<MeshFilter>().sharedMesh = _floorMesh;
            var floorRenderer = _floorGo.AddComponent<MeshRenderer>();
            floorRenderer.sharedMaterial = _groundMat;
            floorRenderer.sortingOrder = -30000;
            FitFloor();

            // ---- caméras attachées à la caméra du jeu (même point de vue que la 2D)
            _uiCam = NewCamera("AU3D_UiCamera", Main.transform);
            _uiCam.clearFlags = CameraClearFlags.Depth;

            _miniCam = NewCamera("AU3D_MinimapCamera", Main.transform);
            _miniCam.clearFlags = CameraClearFlags.SolidColor;

            // ---- flèche de direction (visible seulement dans la mini-carte)
            _arrowMat = new Material(SpriteShader) { name = "AU3D_ArrowMat" };
            _arrowGo = new GameObject("AU3D_MinimapArrow");
            _arrowGo.layer = LayerMini;
            _arrowGo.transform.SetParent(Root.transform, false);
            _arrowMesh = BuildArrowMesh();
            _arrowGo.AddComponent<MeshFilter>().sharedMesh = _arrowMesh;
            var ar = _arrowGo.AddComponent<MeshRenderer>();
            ar.sharedMaterial = _arrowMat;
            ar.sortingOrder = 32000;

            SetActive(false);
        }

        private static Camera NewCamera(string name, Transform parent)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = U.V3(0f, 0f, 0f);
            go.transform.localRotation = U.Quat(0f, 0f, 0f, 1f);
            Camera c = go.AddComponent<Camera>();
            c.useOcclusionCulling = false;
            c.allowHDR = false;
            c.allowMSAA = false;
            return c;
        }

        /// <summary>4096 quand la carte graphique a sa propre mémoire et assez de place, sinon 2048.</summary>
        private static int BestFloorSize()
        {
            if (SystemInfo.maxTextureSize < 4096 || SystemInfo.graphicsMemorySize < 3500) return 2048;
            // puce intégrée au processeur : elle annonce la mémoire du PC, mais n'a pas la vitesse d'une carte graphique
            string name = SystemInfo.graphicsDeviceName ?? "";
            bool shared = SystemInfo.graphicsDeviceVendorID == 0x8086 && name.IndexOf("Arc", StringComparison.OrdinalIgnoreCase) < 0
                          || name.EndsWith("Radeon(TM) Graphics", StringComparison.OrdinalIgnoreCase) || name.IndexOf("Vega", StringComparison.OrdinalIgnoreCase) >= 0;
            return shared ? 2048 : 4096;
        }

        /// <summary>Distance de vue (réglage DistanceDeVueDuSol) ; en automatique, plus loin quand la texture du sol est grande.</summary>
        private float WantedView()
        {
            float d = ModConfig.FloorViewDistance.Value;
            return d < 1f ? (_rtSize >= 4096 ? 18f : 14f) : M.Clamp(d, 6f, 40f);
        }

        /// <summary>(Re)construit le sol si la distance de vue a changé.</summary>
        private void FitFloor()
        {
            float view = WantedView();
            if (MathF.Abs(view - ViewHalf) < 0.01f) return;
            ViewHalf = view;
            BuildFloorMesh(view + 0.5f * FloorStep, Platform.IsMobile ? 48 : 96); // un demi-pas de plus : le joueur n'est pas toujours au centre
        }

        /// <summary>Grille du sol : la couleur des sommets assombrit le sol hors du rayon de vision.</summary>
        private void BuildFloorMesh(float half, int grid)
        {
            _floorHalf = half;
            int n = (grid + 1) * (grid + 1);
            var verts = new Vector3[n];
            var uvs = new Vector2[n];
            _floorX = new float[n];
            _floorY = new float[n];
            for (int j = 0; j <= grid; j++)
            for (int i = 0; i <= grid; i++)
            {
                int k = j * (grid + 1) + i;
                float u = (float)i / grid, v = (float)j / grid;
                float x = -half + 2f * half * u, y = -half + 2f * half * v;
                verts[k] = U.V3(x, y, 0f);
                uvs[k] = U.V2(u, v);
                _floorX[k] = x; _floorY[k] = y;
            }
            var tris = new int[grid * grid * 6];
            int t = 0;
            for (int j = 0; j < grid; j++)
            for (int i = 0; i < grid; i++)
            {
                int a = j * (grid + 1) + i, b = a + 1, c = a + grid + 1, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            _floorColors = new ColorBuffer(n);
            _floorVerts = new Il2CppStructArray<Vector3>(n);
            for (int k = 0; k < n; k++) _floorVerts[k] = verts[k];
            _floorZx = float.NaN;
            _floorRaised = false;
            _floorMesh.Clear();
            _floorMesh.vertices = verts;
            _floorMesh.uv = uvs;
            _floorMesh.colors32 = _floorColors.Flush();
            _floorMesh.triangles = tris;
            _floorMesh.RecalculateBounds();
            _floorMesh.MarkDynamic();
            _floorPx = float.NaN;
            _floorStale = true;
        }

        private static Mesh BuildArrowMesh()
        {
            var m = new Mesh { name = "AU3D_Arrow" };
            m.vertices = new[]
            {
                U.V3(0f, 0.5f, 0f), U.V3(-0.32f, -0.32f, 0f), U.V3(0f, -0.12f, 0f), U.V3(0.32f, -0.32f, 0f),
            };
            var yellow = U.C32(255, 225, 40);
            var orange = U.C32(255, 140, 0);
            m.colors32 = new[] { yellow, orange, orange, orange };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            return m;
        }

        // ------------------------------------------------------------------ état

        public void SetActive(bool on)
        {
            if (U.Alive(Root)) Root.SetActive(on);
            if (U.Alive(_uiCam)) _uiCam.enabled = on && _ownUi;
            if (U.Alive(_miniCam)) _miniCam.enabled = on;
            if (!on) RestoreShadowQuad();
            _floorStale = true; // la carte a pu changer pendant ce temps
        }

        public void Destroy()
        {
            RestoreShadowQuad();
            if (U.Alive(_uiCam)) U.SafeDestroy(_uiCam.gameObject);
            if (U.Alive(_miniCam)) U.SafeDestroy(_miniCam.gameObject);
            U.SafeDestroy(Root);
            if (U.Alive(_floorRT))
            {
                try { _floorRT.Release(); } catch { /* ignoré */ }
                U.SafeDestroy(_floorRT);
            }
            if (U.Alive(_groundRT))
            {
                try { _groundRT.Release(); } catch { /* ignoré */ }
                U.SafeDestroy(_groundRT);
            }
            U.SafeDestroy(_floorMesh);
            U.SafeDestroy(_floorMat);
            U.SafeDestroy(_groundMat);
            U.SafeDestroy(_arrowMesh);
            U.SafeDestroy(_arrowMat);
            U.SafeDestroy(_ventArrowMesh);
            _ventArrows.Clear();
            U.SafeDestroy(_ceilMesh);
            U.SafeDestroy(_ceilMat);
            U.SafeDestroy(_ceilTex);
            _ceilGo = null;
            Anisotropy.Restore();
            if (_previousAA >= 0)
            {
                try { if (QualitySettings.antiAliasing != _previousAA) QualitySettings.antiAliasing = _previousAA; } catch { /* ignoré */ }
                _previousAA = -1;
            }
            Root = null;
        }

        // ------------------------------------------------------------------ masques de calques

        public int UiMask()
        {
            if (_uiLayer == -2) _uiLayer = U.Layer("UI");
            int mask = _uiLayer >= 0 ? 1 << _uiLayer : 0;
            HudManager hud = Game.Hud;
            if (hud != null)
            {
                try { mask |= 1 << hud.gameObject.layer; } catch { /* ignoré */ }
            }
            mask |= U.MaskFromNames(ModConfig.ExtraUiLayers.Value);
            if (mask == 0) mask = 1 << 5; // calque UI standard de Unity
            return mask & ~(1 << Layer3D) & ~(1 << LayerMini);
        }

        /// <summary>
        /// Si l'obscurité 2D du jeu (HudManager.ShadowQuad) est sur le calque de l'interface, on la déplace
        /// sur le calque de la mini-carte : elle reste visible dans la mini-carte mais ne recouvre pas la 3D.
        /// </summary>
        private void SwapShadowQuad(int uiMask)
        {
            if (_swappedShadowQuad != null && U.Alive(_swappedShadowQuad)) return;
            _swappedShadowQuad = null;
            MeshRenderer sq = Game.ShadowQuad;
            if (sq == null) return;
            try
            {
                int layer = sq.gameObject.layer;
                if ((uiMask & (1 << layer)) == 0) return;
                _shadowQuadLayer = layer;
                sq.gameObject.layer = LayerMini;
                _swappedShadowQuad = sq;
            }
            catch { /* ignoré */ }
        }

        private void RestoreShadowQuad()
        {
            if (_swappedShadowQuad == null) return;
            try
            {
                if (U.Alive(_swappedShadowQuad) && _shadowQuadLayer >= 0) _swappedShadowQuad.gameObject.layer = _shadowQuadLayer;
            }
            catch { /* ignoré */ }
            _swappedShadowQuad = null;
        }

        // ------------------------------------------------------------------ mise à jour par image

        public void UpdateCameras(float camX, float camY, float camZ, float fx, float fy, float fz, Color background)
        {
            float d = Main.depth;

            _cam3D.transform.position = U.V3(camX, camY, camZ);
            _cam3D.transform.rotation = U.LookRotation(fx, fy, fz, 0f, 0f, -1f);
            _cam3D.fieldOfView = M.Clamp(ModConfig.FieldOfView.Value, 30f, 120f);
            _cam3D.backgroundColor = background;
            _cam3D.depth = d + 0.1f;   // juste après la caméra du jeu, avant toute autre caméra d'écran
            _cam3D.cullingMask = 1 << Layer3D;

            // Among Us dessine déjà son interface avec sa propre caméra, après les nôtres : la redessiner
            // doublerait tous les éléments semi-transparents. Notre caméra d'interface ne sert que si le jeu n'en a pas.
            if (Time.unscaledTime >= _nextUiCheck)
            {
                _nextUiCheck = Time.unscaledTime + 1f;
                _ownUi = !Game.HasUiCameraAbove(Main);
            }
            if (_uiCam.enabled != _ownUi) _uiCam.enabled = _ownUi;
            if (!_ownUi) return;

            int ui = UiMask();
            SwapShadowQuad(ui);

            CopyProjection(_uiCam);
            _uiCam.cullingMask = ui;
            _uiCam.depth = d + 0.3f;
        }

        private bool _ownUi = true;
        private float _nextUiCheck;

        /// <summary>Vrai si le mod dessine lui-même l'interface (le jeu n'a pas de caméra d'interface séparée).</summary>
        public bool OwnUiCamera => _ownUi;

        public void UpdateMinimap(bool show, float playerX, float playerY, float yaw, float sizeFraction, ScreenCorner corner, float topReserved)
        {
            _miniCam.enabled = show;
            _arrowGo.SetActive(show);
            if (!show) return;

            CopyProjection(_miniCam);
            int ui = UiMask();
            _miniCam.cullingMask = (Main.cullingMask & ~ui & ~(1 << Layer3D)) | (1 << LayerMini);
            _miniCam.depth = Main.depth + 0.2f;
            _miniCam.backgroundColor = Main.backgroundColor;

            float h = M.Clamp(sizeFraction, 0.1f, 0.6f);
            float w = h; // même rapport largeur/hauteur que l'écran => vue 2D identique, en petit
            float mx = 0.012f, my = 0.02f;
            if (corner == ScreenCorner.Auto) corner = Platform.IsMobile ? ScreenCorner.TopCenter : ScreenCorner.BottomLeft;
            float x, y;
            switch (corner)
            {
                case ScreenCorner.BottomRight: x = 1f - w - mx; y = my; break;
                case ScreenCorner.TopLeft: x = mx; y = 1f - h - my; break;
                case ScreenCorner.TopRight: x = 1f - w - mx; y = 1f - h - my; break;
                case ScreenCorner.TopCenter: x = 0.5f - w * 0.5f; y = 1f - h - my - topReserved; break;
                default: x = mx; y = my; break;
            }
            _miniCam.rect = new Rect(x, y, w, h);

            // Flèche : position du joueur 2D, pointe dans la direction regardée.
            float size = Main.orthographicSize * 0.12f;
            Vector3 camPos = Main.transform.position;
            _arrowGo.transform.position = U.V3(playerX, playerY, camPos.z + Math.Max(0.5f, Main.nearClipPlane + 0.5f));
            _arrowGo.transform.rotation = U.RotationZ(-yaw);
            _arrowGo.transform.localScale = U.V3(size, size, 1f);
        }

        private void CopyProjection(Camera c)
        {
            c.orthographic = Main.orthographic;
            c.orthographicSize = Main.orthographicSize;
            c.fieldOfView = Main.fieldOfView;
            c.nearClipPlane = Main.nearClipPlane;
            c.farClipPlane = Main.farClipPlane;
            c.transparencySortMode = Main.transparencySortMode;
            c.transparencySortAxis = Main.transparencySortAxis;
            if (c == _uiCam) c.rect = Main.rect;
        }

        /// <summary>
        /// Place la caméra du sol et le sol 3D. Ils avancent par pas d'un nombre entier de texels : pas de scintillement, et les
        /// textures ne sont à refaire en entier qu'à chaque pas.
        /// </summary>
        public void UpdateFloor(float px, float py, in VisionParams v, int floorMask, Terrain ground)
        {
            FitFloor();
            float half = _floorHalf, texel = 2f * half / _rtSize, step = MathF.Max(1f, MathF.Round(FloorStep / texel)) * texel;
            float cx = MathF.Round(px / step) * step, cy = MathF.Round(py / step) * step;
            if (cx != FloorCenterX || cy != FloorCenterY) _floorStale = true;

            Vector3 mainPos = Main.transform.position;
            _floorCam.transform.position = U.V3(cx, cy, mainPos.z);
            _floorCam.transform.rotation = U.Quat(0f, 0f, 0f, 1f);
            _floorCam.orthographicSize = half;
            _floorCam.nearClipPlane = Main.nearClipPlane;
            _floorCam.farClipPlane = Main.farClipPlane;
            _floorCam.transparencySortMode = Main.transparencySortMode;
            _floorCam.transparencySortAxis = Main.transparencySortAxis;
            Color bg = Main.backgroundColor;
            bg.a = 1f;
            _floorCam.backgroundColor = bg;
            int mask = floorMask & ~(1 << Layer3D) & ~(1 << LayerMini) & (_autoFloor ? ~EntityLayersMask() : -1);
            if (mask != _floorMask) { _floorMask = mask; _floorStale = true; }
            _floorCam.cullingMask = mask;
            if (_autoFloor) _floorCam.depth = Main.depth - 1f;

            _floorGo.transform.position = U.V3(cx, cy, 0f);
            FloorCenterX = cx;
            FloorCenterY = cy;

            // Relief : chaque sommet du sol monte à la hauteur du terrain ("haut" = -Z).
            bool raised = ground != null && ground.Active;
            if ((raised || _floorRaised) && (cx != _floorZx || cy != _floorZy || raised != _floorRaised))
            {
                _floorZx = cx; _floorZy = cy; _floorRaised = raised;
                for (int k = 0; k < _floorVerts.Length; k++)
                {
                    Vector3 p = _floorVerts[k];
                    p.z = raised ? -ground.Height(cx + p.x, cy + p.y) : 0f;
                    _floorVerts[k] = p;
                }
                _floorMesh.vertices = _floorVerts;
                _floorMesh.RecalculateBounds();
            }

            // Couleurs du sol : la vision du joueur, qui se déplace dessus.
            float ox = px - cx, oy = py - cy;
            if (float.IsNaN(_floorPx) || MathF.Abs(ox - _floorPx) > 0.005f || MathF.Abs(oy - _floorPy) > 0.005f ||
                MathF.Abs(v.Radius - _lastRadius) > 0.005f || v.Full != _lastFull || MathF.Abs(v.Ambient - _lastAmbient) > 0.001f)
            {
                _floorPx = ox; _floorPy = oy; _lastRadius = v.Radius; _lastFull = v.Full; _lastAmbient = v.Ambient;
                for (int k = 0; k < _floorX.Length; k++)
                {
                    float dx = _floorX[k] - ox, dy = _floorY[k] - oy;
                    byte c = U.ToByte(M.VisionBrightness(MathF.Sqrt(dx * dx + dy * dy), v.Radius, v.Full, v.Ambient, v.FadeStart, v.FadeEnd));
                    _floorColors.Data[k] = ColorBuffer.Pack(c, c, c, 255);
                }
                _floorMesh.colors32 = _floorColors.Flush();
            }
        }

        // ------------------------------------------------------------------ flèches du conduit

        /// <summary>Flèche blanche bordée de noir, pointe vers +Y, posée à plat (le bord est juste en dessous).</summary>
        private static Mesh BuildFloorArrowMesh()
        {
            var m = new Mesh { name = "AU3D_VentArrow" };
            const float o = 1.32f; // bord noir : la même flèche, plus grande
            m.vertices = new[]
            {
                U.V3(0f, 0.56f * o, 0f), U.V3(-0.36f * o, -0.36f * o, 0f), U.V3(0f, -0.10f * o - 0.04f, 0f), U.V3(0.36f * o, -0.36f * o, 0f),
                U.V3(0f, 0.56f, -0.004f), U.V3(-0.36f, -0.36f, -0.004f), U.V3(0f, -0.10f, -0.004f), U.V3(0.36f, -0.36f, -0.004f),
            };
            Color32 dark = U.C32(20, 22, 28), white = U.C32(255, 255, 255), grey = U.C32(205, 214, 224);
            m.colors32 = new[] { dark, dark, dark, dark, white, grey, white, grey };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 6, 5, 4, 7, 6 };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// Dans un conduit : une flèche par conduit voisin, posée sur le sol à l'endroit de la flèche du jeu,
        /// pointée du conduit vers l'extérieur. Liste vide ou null = aucune flèche.
        /// </summary>
        public void UpdateVentArrows(System.Collections.Generic.List<Vector2> at, float cx, float cy, float pulse, float groundHeight = 0f)
        {
            int n = at != null ? at.Count : 0;
            if (n > 0 && _ventArrowMesh == null) _ventArrowMesh = BuildFloorArrowMesh();
            while (_ventArrows.Count < n)
            {
                var go = new GameObject("AU3D_VentArrow");
                go.layer = Layer3D;
                go.transform.SetParent(Root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = _ventArrowMesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _arrowMat;
                r.sortingOrder = -29400; // sur le sol, sous les personnages
                _ventArrows.Add(go);
            }
            for (int i = 0; i < _ventArrows.Count; i++)
            {
                GameObject go = _ventArrows[i];
                if (!U.Alive(go)) continue;
                bool on = i < n;
                if (go.activeSelf != on) go.SetActive(on);
                if (!on) continue;
                Vector2 p = at[i];
                float dx = p.x - cx, dy = p.y - cy;
                float size = 0.42f * (1f + 0.08f * pulse);
                go.transform.position = U.V3(p.x, p.y, -0.02f - groundHeight);
                go.transform.rotation = U.RotationZ(-MathF.Atan2(dx, dy) / M.Deg2Rad);
                go.transform.localScale = U.V3(size, size, 1f);
            }
        }

        // ------------------------------------------------------------------ plafond

        /// <summary>Motif du plafond : 2 x 2 dalles métalliques à joints sombres, dont une porte un luminaire.</summary>
        private static Texture2D BuildCeilingTexture()
        {
            const int n = 128, t = 64;
            var px = new Il2CppStructArray<Color32>(n * n);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int lx = x % t, ly = y % t, tile = x / t + 2 * (y / t);
                int edge = Math.Min(Math.Min(lx, ly), Math.Min(t - 1 - lx, t - 1 - ly));
                float k = edge < 1 ? 0.42f : (edge < 3 ? 1.14f : 1f);                 // joint sombre, biseau clair
                k *= tile == 0 ? 1f : (tile == 1 ? 0.93f : (tile == 2 ? 0.97f : 1.04f)); // dalles légèrement différentes
                float r = 0.30f * k, g = 0.33f * k, b = 0.39f * k;
                if (tile == 0)
                {
                    float dx = MathF.Abs(lx - 31.5f), dy = MathF.Abs(ly - 31.5f);
                    if (dx < 19f && dy < 6f) { r = 1f; g = 0.97f; b = 0.88f; }           // luminaire
                    else if (dx < 22f && dy < 9f) { r = 0.16f; g = 0.18f; b = 0.21f; }   // son cadre
                    else
                    {
                        // halo autour du luminaire
                        float ex = MathF.Max(0f, dx - 22f), ey = MathF.Max(0f, dy - 9f);
                        float glow = MathF.Max(0f, 1f - MathF.Sqrt(ex * ex + ey * ey) / 12f) * 0.28f;
                        r += glow; g += glow * 0.97f; b += glow * 0.85f;
                    }
                }
                px[y * n + x] = U.C32(U.ToByte(r), U.ToByte(g), U.ToByte(b));
            }
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "AU3D_Plafond" };
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            U.Aniso(tex, 8);
            tex.SetPixels32(px);
            tex.Apply(true, false);
            return tex;
        }

        private void BuildCeiling(float half)
        {
            _ceilHalf = half;
            _ceilCx = float.NaN;
            if (_ceilTex == null)
            {
                // avec la lumière des salles, les lampes sont de vrais objets : dalles sans lampe dessinée
                if (_ceilPlates)
                    try { _ceilTex = Skins.Load(Skins.Decor, "plafond.jpg", true); }
                    catch (Exception e) { Safe.Report("Image du plafond", e); _ceilPlates = false; }
                if (_ceilTex == null) _ceilTex = BuildCeilingTexture();
                _ceilTile = _ceilPlates ? 1.25f : CeilTile;
            }
            if (_ceilMat == null) _ceilMat = new Material(SpriteShader) { name = "AU3D_CeilingMat", mainTexture = _ceilTex };
            if (_ceilGo == null)
            {
                _ceilGo = new GameObject("AU3D_Ceiling");
                _ceilGo.layer = Layer3D;
                _ceilGo.transform.SetParent(Root.transform, false);
                _ceilMesh = new Mesh { name = "AU3D_CeilingMesh" };
                _ceilGo.AddComponent<MeshFilter>().sharedMesh = _ceilMesh;
                var r = _ceilGo.AddComponent<MeshRenderer>();
                r.sharedMaterial = _ceilMat;
                r.sortingOrder = -29500; // après le sol, avant le dessin des murs et les personnages
            }
            // Le maillage se cale sur le motif (toutes les _ceilTile) : il déborde donc d'une période autour de la zone du sol.
            float cell = _ceilPlates ? 0.5f * _ceilTile : 1f;
            int grid = 2 * (int)MathF.Ceiling((half + _ceilTile) / cell);
            float size = grid * cell * 0.5f;
            int n = (grid + 1) * (grid + 1);
            var verts = new Vector3[n];
            var uvs = new Vector2[n];
            _ceilX = new float[n];
            _ceilY = new float[n];
            for (int j = 0; j <= grid; j++)
            for (int i = 0; i <= grid; i++)
            {
                int k = j * (grid + 1) + i;
                float x = -size + i * cell, y = -size + j * cell;
                verts[k] = U.V3(x, y, 0f);
                uvs[k] = U.V2(x / _ceilTile, y / _ceilTile);
                _ceilX[k] = x; _ceilY[k] = y;
            }
            var tris = new int[grid * grid * 6];
            int t = 0;
            for (int j = 0; j < grid; j++)
            for (int i = 0; i < grid; i++)
            {
                int a = j * (grid + 1) + i, b = a + 1, c = a + grid + 1, d = c + 1;
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }
            _ceilColors = new ColorBuffer(n);
            _ceilMesh.Clear();
            _ceilMesh.vertices = verts;
            _ceilMesh.uv = uvs;
            _ceilMesh.colors32 = _ceilColors.Flush();
            _ceilMesh.triangles = tris;
            _ceilMesh.RecalculateBounds();
            _ceilMesh.MarkDynamic();
        }

        /// <summary>Plafond au-dessus des murs, éclairé comme le sol (sombre hors du rayon de vision).</summary>
        /// <param name="light">lumière des salles (réglage LumiereDesSalles) ; null : plafond simple, ses lampes sont dessinées dessus</param>
        public void UpdateCeiling(bool show, float px, float py, float height, in VisionParams v, RoomLight light = null)
        {
            if (!show)
            {
                if (_ceilGo != null && _ceilGo.activeSelf) _ceilGo.SetActive(false);
                return;
            }
            if (_ceilGo == null || MathF.Abs(_ceilHalf - ViewHalf) > 0.01f || _ceilPlates != (light != null))
            {
                if (_ceilPlates != (light != null)) // autre genre de plafond : son image change
                {
                    U.SafeDestroy(_ceilMat);
                    U.SafeDestroy(_ceilTex);
                    _ceilMat = null; _ceilTex = null;
                    _ceilPlates = light != null;
                }
                BuildCeiling(ViewHalf);
                _ceilGo.GetComponent<MeshRenderer>().sharedMaterial = _ceilMat;
            }
            if (!_ceilGo.activeSelf) _ceilGo.SetActive(true);
            float cx = MathF.Round(px / _ceilTile) * _ceilTile, cy = MathF.Round(py / _ceilTile) * _ceilTile;
            _ceilGo.transform.position = U.V3(cx, cy, -height);
            float radius = v.Full ? -1f : v.Radius;
            if (MathF.Abs(px - _ceilCx) < 0.01f && MathF.Abs(py - _ceilCy) < 0.01f && MathF.Abs(radius - _ceilRadius) < 0.005f &&
                MathF.Abs(v.Ambient - _ceilAmbient) < 0.001f && light == _ceilLight) return;
            _ceilCx = px; _ceilCy = py; _ceilRadius = radius; _ceilAmbient = v.Ambient; _ceilLight = light;
            for (int k = 0; k < _ceilX.Length; k++)
            {
                float x = _ceilX[k] + cx, y = _ceilY[k] + cy, dx = x - px, dy = y - py;
                float b = M.VisionBrightness(MathF.Sqrt(dx * dx + dy * dy), v.Radius, v.Full, v.Ambient, v.FadeStart, v.FadeEnd);
                if (light == null) b *= 0.94f;
                else b *= 0.30f + 0.62f * light.InRoom(x, y); // éclairé par ce que le sol lui renvoie
                _ceilColors.Data[k] = light == null ? ColorBuffer.Pack(U.ToByte(b), U.ToByte(b), U.ToByte(b), 255)
                                                    : ColorBuffer.Pack(U.ToByte(0.50f * b), U.ToByte(0.54f * b), U.ToByte(0.62f * b), 255);
            }
            _ceilMesh.colors32 = _ceilColors.Flush();
        }

        /// <summary>Point du monde 3D vu par la caméra 3D : coordonnées écran (0..1), vrai s'il est devant la caméra.</summary>
        public bool Project(float x, float y, float z, out float vx, out float vy)
        {
            Vector3 v = _cam3D.WorldToViewportPoint(U.V3(x, y, z));
            vx = v.x;
            vy = v.y;
            return v.z > 0.3f;
        }

        /// <summary>Point du sol (z = 0) visé à l'écran (pixels) dans la vue 3D. Faux si le rayon ne touche pas le sol.</summary>
        public bool ScreenToFloor(float sx, float sy, float groundHeight, out float x, out float y)
        {
            x = y = 0f;
            Ray r = _cam3D.ScreenPointToRay(U.V3(sx, sy, 0f));
            Vector3 o = r.origin, d = r.direction;
            if (MathF.Abs(d.z) < 1e-5f) return false;
            float t = (-groundHeight - o.z) / d.z;
            if (t <= 0f) return false;
            x = o.x + d.x * t;
            y = o.y + d.y * t;
            return true;
        }

        /// <summary>Cadre de l'interface (caméra 2D du jeu) : centre et demi-dimensions, en unités du monde.</summary>
        public void UiFrame(out float cx, out float cy, out float halfW, out float halfH)
        {
            Vector3 c = Main.transform.position;
            cx = c.x;
            cy = c.y;
            halfH = Main.orthographicSize;
            halfW = halfH * Main.aspect;
        }

        /// <summary>Outil de test : enregistre la carte entière et le sol seul (PNG), tels que rendus à cette image.</summary>
        public void DumpFloorTextures(string dir, string name = null)
        {
            try
            {
                System.IO.Directory.CreateDirectory(dir);
                string suffix = string.IsNullOrEmpty(name) ? "" : "-" + name;
                Save(_floorRT, System.IO.Path.Combine(dir, "sol-carte-entiere" + suffix + ".png"));
                Save(_groundRT, System.IO.Path.Combine(dir, "sol-seul" + suffix + ".png"));
                AmongUs3DPlugin.Logger.LogInfo(FormattableString.Invariant(
                    $"Outil de test : textures du sol enregistrées dans {dir} (centre {FloorCenterX:0.00}, {FloorCenterY:0.00}, demi-côté {_floorHalf:0.00})"));
            }
            catch (Exception e) { AmongUs3DPlugin.Logger.LogWarning("Outil de test : textures du sol non enregistrées : " + e.Message); }

            static void Save(RenderTexture rt, string path)
            {
                SaveTexture(rt, path, false);
            }
        }

        /// <summary>
        /// Outil de mise au point (pilote des essais) : photo de la vue 3D, rendue directement dans une image w x h et
        /// écrite d'un coup en JPG : sans l'interface du jeu, prête dès le retour (le fichier n'est jamais à moitié écrit),
        /// même quand la fenêtre du jeu est derrière les autres.
        /// </summary>
        public bool SaveViewPhoto(string path, int w, int h)
        {
            if (!U.Alive(_cam3D)) return false;
            RenderTexture rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            RenderTexture target = _cam3D.targetTexture;
            Rect rect = _cam3D.rect;
            try
            {
                _cam3D.targetTexture = rt;
                _cam3D.rect = new Rect(0f, 0f, 1f, 1f);
                _cam3D.aspect = (float)w / h;
                _cam3D.Render();
                SaveTexture(rt, path, true);
                return true;
            }
            finally
            {
                _cam3D.targetTexture = target;
                _cam3D.rect = rect;
                _cam3D.ResetAspect();
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        /// <summary>Image d'une texture de rendu, écrite d'un coup en PNG (ou en JPG).</summary>
        private static void SaveTexture(RenderTexture rt, string path, bool jpg)
        {
            if (!U.Alive(rt)) return;
            RenderTexture prev = RenderTexture.active;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            try
            {
                RenderTexture.active = rt;
                tex.ReadPixels(new Rect(0f, 0f, rt.width, rt.height), 0, 0);
                tex.Apply(false);
                var data = jpg ? ImageConversion.EncodeToJPG(tex, 92) : ImageConversion.EncodeToPNG(tex);
                var bytes = new byte[data.Length];
                for (int i = 0; i < bytes.Length; i++) bytes[i] = data[i];
                System.IO.File.WriteAllBytes(path, bytes);
            }
            finally
            {
                RenderTexture.active = prev;
                UnityEngine.Object.Destroy(tex);
            }
        }

        /// <summary>
        /// Outil de modélisation : la carte entière vue de dessus (dessin complet, ou sol seul sans les meubles 3D),
        /// à ppu pixels par unité, enregistrée en PNG. Sert de référence locale dans Blender (jamais publiée).
        /// </summary>
        public void SaveMapImage(float minX, float minY, float maxX, float maxY, int ppu, ProxySystem proxies, WallSystem walls,
                                 bool groundOnly, string path)
        {
            int w = Math.Max(16, Math.Min(8192, (int)MathF.Ceiling((maxX - minX) * ppu)));
            int h = Math.Max(16, Math.Min(8192, (int)MathF.Ceiling((maxY - minY) * ppu)));
            var rt = new RenderTexture(w, h, 16) { name = "AU3D_CarteEntiere" };
            Transform t = _floorCam.transform;
            Vector3 oldPos = t.position;
            float oldSize = _floorCam.orthographicSize;
            RenderTexture oldTarget = _floorCam.targetTexture;
            MeshRenderer shadow = Game.ShadowQuad;
            bool shadowWasOn = false;
            proxies?.HideSourcesForFloor();
            try
            {
                try { shadowWasOn = shadow != null && shadow.enabled; if (shadowWasOn) shadow.enabled = false; } catch { shadowWasOn = false; }
                if (groundOnly) walls?.HideArtForGround();
                _floorCam.targetTexture = rt;
                _floorCam.aspect = (float)w / h;
                _floorCam.orthographicSize = (maxY - minY) * 0.5f;
                t.position = U.V3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, oldPos.z);
                _floorCam.Render();

                RenderTexture prev = RenderTexture.active;
                var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                try
                {
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                    tex.Apply(false);
                    var png = ImageConversion.EncodeToPNG(tex);
                    var bytes = new byte[png.Length];
                    for (int i = 0; i < bytes.Length; i++) bytes[i] = png[i];
                    System.IO.File.WriteAllBytes(path, bytes);
                }
                finally
                {
                    RenderTexture.active = prev;
                    UnityEngine.Object.Destroy(tex);
                }
            }
            finally
            {
                if (groundOnly) walls?.RestoreArtAfterGround();
                _floorCam.targetTexture = oldTarget;
                _floorCam.ResetAspect();
                _floorCam.orthographicSize = oldSize;
                t.position = oldPos;
                proxies?.RestoreHidden();
                if (shadowWasOn) { try { shadow.enabled = true; } catch { /* ignoré */ } }
                rt.Release();
                UnityEngine.Object.Destroy(rt);
            }
        }

        /// <summary>Montre ou cache le sol peint avec les dessins du jeu (la carte modélisée a le sien).</summary>
        public void ShowFloor(bool on)
        {
            if (_floorGo != null && _floorGo.activeSelf != on) _floorGo.SetActive(on);
        }

        /// <summary>Jusqu'où l'on voit autour du joueur ; le sol se fond dans le noir juste avant.</summary>
        public float ViewHalf { get; private set; }
        /// <summary>Demi-côté des textures du sol, et leur centre dans le monde.</summary>
        public float FloorHalf => _floorHalf;
        public int FloorPixels => _rtSize;
        public float FloorCenterX { get; private set; } = float.NaN;
        public float FloorCenterY { get; private set; }
        /// <summary>Matériau du sol (texture de la carte vue de dessus), réutilisé par les faces de murs redressées.</summary>
        public Material FloorMaterial => _floorMat;
        /// <summary>Matériau du sol seul (sans les dessins des meubles et des portes 3D), réutilisé par les faces de murs.</summary>
        public Material GroundMaterial => _groundMat;

        /// <summary>
        /// Rend la carte vue de dessus en masquant un instant les personnages d'origine : d'abord en entier (texture
        /// des murs et des meubles 3D), puis, pour le sol, sans les dessins déjà dressés en 3D (on verrait sinon la table
        /// dessinée à plat sous la table 3D). Quand le sol n'a pas bougé, une seule des deux par image : de quoi suivre ce qui
        /// s'anime sur la carte, pour deux fois moins de travail.
        /// </summary>
        public void RenderFloor(ProxySystem proxies, WallSystem walls)
        {
            bool twoPass = !_autoFloor && ModConfig.GroundWithoutProps.Value && walls != null && walls.GroundHideCount > 0;
            Texture wanted = twoPass ? _groundRT : _floorRT;
            if (_groundMat.mainTexture != wanted) _groundMat.mainTexture = wanted;
            if (_autoFloor) return; // mode de secours : la caméra du sol se rend toute seule
            bool all = _floorStale || twoPass != _twoPass;
            _floorStale = false;
            _twoPass = twoPass;
            _floorTurn = !_floorTurn;
            if (!all && !twoPass && !_floorTurn) return;
            bool whole = all || _floorTurn, ground = twoPass && (all || !_floorTurn);
            proxies.HideSourcesForFloor();
            // L'obscurité 2D du jeu ne doit pas être "peinte" sur le sol (la 3D a sa propre vision).
            MeshRenderer shadow = Game.ShadowQuad;
            bool shadowWasOn = false;
            try { shadowWasOn = shadow != null && shadow.enabled; if (shadowWasOn) shadow.enabled = false; }
            catch { shadowWasOn = false; }
            try
            {
                if (whole)
                {
                    _floorCam.targetTexture = _floorRT;
                    _floorCam.Render();
                }
                if (ground)
                {
                    walls.HideArtForGround();
                    try
                    {
                        _floorCam.targetTexture = _groundRT;
                        _floorCam.Render();
                    }
                    finally
                    {
                        walls.RestoreArtAfterGround();
                        _floorCam.targetTexture = _floorRT;
                    }
                }
            }
            catch (Exception e)
            {
                // Rendu manuel impossible : rendu automatique, personnages exclus par calque (sol et murs : même texture).
                Safe.Report("Camera.Render", e);
                _autoFloor = true;
                _floorCam.targetTexture = _floorRT;
                _groundMat.mainTexture = _floorRT;
                _floorCam.enabled = true;
            }
            finally
            {
                proxies.RestoreHidden();
                if (shadowWasOn)
                {
                    try { shadow.enabled = true; } catch { /* ignoré */ }
                }
            }
        }

        private bool _autoFloor;
        private int _entityLayersMask = -1;

        private int EntityLayersMask()
        {
            if (_entityLayersMask < 0) _entityLayersMask = U.MaskFromNames("Players,Ghost");
            return _entityLayersMask;
        }
    }
}
