// Imitation minimale de Unity, BepInEx et des classes du jeu dont le décor 3D du mod a besoin.
// Elle ne sert qu'au banc d'essai (tests/banc) : les vrais fichiers de src/ sont compilés avec elle et tournent hors du jeu.
using System;
using System.Collections;
using System.Collections.Generic;

namespace Il2CppInterop.Runtime.InteropTypes.Arrays
{
    public sealed class Il2CppStructArray<T> : IEnumerable<T> where T : unmanaged
    {
        public readonly T[] A;
        public IntPtr Pointer => IntPtr.Zero; // pas de mémoire du jeu ici : le mod écrit case par case
        public Il2CppStructArray(long n) { A = new T[n]; }
        public Il2CppStructArray(T[] a) { A = a; }
        public int Length => A.Length;
        public T this[int i] { get => A[i]; set => A[i] = value; }
        public static implicit operator Il2CppStructArray<T>(T[] a) => a == null ? null : new Il2CppStructArray<T>(a);
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)A).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => A.GetEnumerator();
    }
}

namespace BepInEx.Configuration
{
    public sealed class ConfigEntry<T> { public T Value { get; set; } }

    public sealed class ConfigFile
    {
        public ConfigEntry<T> Bind<T>(string section, string key, T value, string description) => new ConfigEntry<T> { Value = value };
    }
}

namespace BepInEx
{
    public static class Paths { public static string BepInExRootPath = System.IO.Path.GetTempPath(); }
}

namespace UnityEngine.Rendering { public enum IndexFormat { UInt16, UInt32 } }

namespace UnityEngine
{
    using Il2CppInterop.Runtime.InteropTypes.Arrays;

    // ------------------------------------------------------------------ structures

    public struct Vector2
    {
        public float x, y;
        public Vector2(float x, float y) { this.x = x; this.y = y; }
    }

    public struct Vector3
    {
        public float x, y, z;
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator *(Vector3 a, float k) => new Vector3(a.x * k, a.y * k, a.z * k);
    }

    public struct Color
    {
        public float r, g, b, a;
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
    }

    public struct Color32 { public byte r, g, b, a; }

    public struct Rect
    {
        public float x, y, width, height;
        public Rect(float x, float y, float w, float h) { this.x = x; this.y = y; width = w; height = h; }
    }

    public struct Bounds
    {
        public Vector3 min, max;
        public Vector3 size => max - min;
        public Vector3 center => (min + max) * 0.5f;
    }

    public struct Ray { public Vector3 origin, direction; }

    public struct Quaternion
    {
        public float x, y, z, w;
        public static Quaternion operator *(Quaternion a, Quaternion b) => new Quaternion
        {
            x = a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
            y = a.w * b.y + a.y * b.w + a.z * b.x - a.x * b.z,
            z = a.w * b.z + a.z * b.w + a.x * b.y - a.y * b.x,
            w = a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z,
        };

        public Vector3 Rotate(Vector3 v)
        {
            AmongUs3D.M.Rotate(x, y, z, w, v.x, v.y, v.z, out float ox, out float oy, out float oz);
            return new Vector3(ox, oy, oz);
        }
    }

    public struct Matrix4x4
    {
        public float m00, m01, m02, m03, m10, m11, m12, m13, m20, m21, m22, m23;

        public Vector3 Point(float x, float y, float z) => new Vector3(
            m00 * x + m01 * y + m02 * z + m03, m10 * x + m11 * y + m12 * z + m13, m20 * x + m21 * y + m22 * z + m23);

        public static Matrix4x4 Mul(in Matrix4x4 a, in Matrix4x4 b) => new Matrix4x4
        {
            m00 = a.m00 * b.m00 + a.m01 * b.m10 + a.m02 * b.m20, m01 = a.m00 * b.m01 + a.m01 * b.m11 + a.m02 * b.m21,
            m02 = a.m00 * b.m02 + a.m01 * b.m12 + a.m02 * b.m22, m03 = a.m00 * b.m03 + a.m01 * b.m13 + a.m02 * b.m23 + a.m03,
            m10 = a.m10 * b.m00 + a.m11 * b.m10 + a.m12 * b.m20, m11 = a.m10 * b.m01 + a.m11 * b.m11 + a.m12 * b.m21,
            m12 = a.m10 * b.m02 + a.m11 * b.m12 + a.m12 * b.m22, m13 = a.m10 * b.m03 + a.m11 * b.m13 + a.m12 * b.m23 + a.m13,
            m20 = a.m20 * b.m00 + a.m21 * b.m10 + a.m22 * b.m20, m21 = a.m20 * b.m01 + a.m21 * b.m11 + a.m22 * b.m21,
            m22 = a.m20 * b.m02 + a.m21 * b.m12 + a.m22 * b.m22, m23 = a.m20 * b.m03 + a.m21 * b.m13 + a.m22 * b.m23 + a.m23,
        };
    }

    // ------------------------------------------------------------------ énumérations

    public enum TextureFormat { RGBA32 }
    public enum FilterMode { Point, Bilinear, Trilinear }
    public enum TextureWrapMode { Repeat, Clamp }
    public enum CameraClearFlags { SolidColor, Depth }
    public enum ColorSpace { Gamma, Linear }
    public enum TransparencySortMode { Default }
    public enum RenderTextureFormat { ARGB32 }
    public enum RenderTextureReadWrite { Default }
    public enum SpriteMaskInteraction { None }
    public enum RuntimePlatform { WindowsPlayer }
    public enum KeyCode
    { F4 = 285,
        None, F5, F6, F7, F8, F9, F10, F11, F12, LeftAlt, LeftControl, T, Escape,
    }

    // ------------------------------------------------------------------ objets

    public class Il2CppTypeName { public string Name; }

    public class Object
    {
        private static long _next = 1;
        private readonly long _id = _next++;
        internal bool Dead;
        public virtual string name { get; set; } = "";
        public bool WasCollected => false;
        public IntPtr Pointer => new IntPtr(_id);
        public T TryCast<T>() where T : class => this as T;
        public Il2CppTypeName GetIl2CppType() => new Il2CppTypeName { Name = GetType().Name };

        public static void Destroy(Object o)
        {
            if (ReferenceEquals(o, null) || o.Dead) return;
            o.Dead = true;
            if (o is GameObject go) go.Kill();
        }

        public static T[] FindObjectsOfType<T>(bool inactive) where T : class
        {
            var list = new List<T>();
            foreach (GameObject go in GameObject.All)
                foreach (Component c in go.Parts)
                    if (c is T t) list.Add(t);
            return list.ToArray();
        }

        public static bool operator ==(Object a, Object b)
        {
            bool na = ReferenceEquals(a, null) || a.Dead, nb = ReferenceEquals(b, null) || b.Dead;
            return na || nb ? na && nb : ReferenceEquals(a, b);
        }

        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => ReferenceEquals(this, o);
        public override int GetHashCode() => _id.GetHashCode();
    }

    public sealed class GameObject : Object
    {
        public static readonly List<GameObject> All = new List<GameObject>();
        internal readonly List<Component> Parts = new List<Component>();
        public Transform transform { get; }
        public int layer;
        public bool activeSelf { get; private set; } = true;

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform();
            transform.gameObject = this;
            Parts.Add(transform);
            All.Add(this);
        }

        public bool activeInHierarchy
        {
            get
            {
                for (Transform t = transform; t != null; t = t.parent)
                    if (!t.gameObject.activeSelf) return false;
                return true;
            }
        }

        public void SetActive(bool on) => activeSelf = on;

        public T AddComponent<T>() where T : Component, new()
        {
            var c = new T { gameObject = this };
            Parts.Add(c);
            return c;
        }

        public T GetComponent<T>() where T : class
        {
            foreach (Component c in Parts) if (c is T t) return t;
            return null;
        }

        internal void Kill()
        {
            Dead = true;
            All.Remove(this);
            foreach (Component c in Parts) c.Dead = true;
            transform.parent?.Children.Remove(transform);
            foreach (Transform t in transform.Children.ToArray()) Destroy(t.gameObject);
        }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;
        public override string name { get => gameObject != null ? gameObject.name : ""; set { if (gameObject != null) gameObject.name = value; } }
        public T GetComponent<T>() where T : class => gameObject.GetComponent<T>();

        public T GetComponentInParent<T>() where T : class
        {
            for (Transform t = transform; t != null; t = t.parent)
            {
                T c = t.gameObject.GetComponent<T>();
                if (c != null) return c;
            }
            return null;
        }

        public T[] GetComponentsInChildren<T>(bool inactive) where T : class
        {
            var list = new List<T>();
            Walk(transform);
            return list.ToArray();

            void Walk(Transform t)
            {
                if (!inactive && !t.gameObject.activeInHierarchy) return;
                foreach (Component c in t.gameObject.Parts) if (c is T x) list.Add(x);
                foreach (Transform k in t.Children) Walk(k);
            }
        }
    }

    public sealed class Transform : Component
    {
        internal readonly List<Transform> Children = new List<Transform>();
        public Transform parent { get; private set; }
        public Vector3 localPosition, localScale = new Vector3(1f, 1f, 1f);
        public Quaternion localRotation = new Quaternion { w = 1f };

        public void SetParent(Transform p, bool worldPositionStays)
        {
            parent?.Children.Remove(this);
            parent = p;
            p?.Children.Add(this);
        }

        public Matrix4x4 localToWorldMatrix
        {
            get
            {
                Quaternion q = localRotation;
                Vector3 s = localScale, p = localPosition;
                float xx = q.x * q.x, yy = q.y * q.y, zz = q.z * q.z, xy = q.x * q.y, xz = q.x * q.z, yz = q.y * q.z,
                      wx = q.w * q.x, wy = q.w * q.y, wz = q.w * q.z;
                var m = new Matrix4x4
                {
                    m00 = (1 - 2 * (yy + zz)) * s.x, m01 = 2 * (xy - wz) * s.y, m02 = 2 * (xz + wy) * s.z, m03 = p.x,
                    m10 = 2 * (xy + wz) * s.x, m11 = (1 - 2 * (xx + zz)) * s.y, m12 = 2 * (yz - wx) * s.z, m13 = p.y,
                    m20 = 2 * (xz - wy) * s.x, m21 = 2 * (yz + wx) * s.y, m22 = (1 - 2 * (xx + yy)) * s.z, m23 = p.z,
                };
                return parent != null ? Matrix4x4.Mul(parent.localToWorldMatrix, m) : m;
            }
        }

        // Le banc ne pose jamais un objet déplacé, tourné ou agrandi sous un parent qui l'est aussi : simple addition.
        public Vector3 position
        {
            get { Matrix4x4 m = localToWorldMatrix; return new Vector3(m.m03, m.m13, m.m23); }
            set => localPosition = parent != null ? value - parent.position : value;
        }

        public Quaternion rotation
        {
            get => parent != null ? parent.rotation * localRotation : localRotation;
            set => localRotation = value;
        }

        public Vector3 lossyScale
        {
            get
            {
                if (parent == null) return localScale;
                Vector3 s = parent.lossyScale;
                return new Vector3(s.x * localScale.x, s.y * localScale.y, s.z * localScale.z);
            }
        }

        public Vector3 eulerAngles
        {
            get { Quaternion q = rotation; return new Vector3(0f, 0f, 2f * MathF.Atan2(q.z, q.w) * 180f / MathF.PI); }
        }
    }

    public class Behaviour : Component { public bool enabled = true; }
    public class MonoBehaviour : Behaviour { }

    // ------------------------------------------------------------------ collisions

    public sealed class Rigidbody2D : Component { }

    public class Collider2D : Behaviour
    {
        public Vector2 offset;
        public bool isTrigger;
        public Rigidbody2D attachedRigidbody => null;
        public Bounds bounds => default;
    }

    public sealed class EdgeCollider2D : Collider2D { public Il2CppStructArray<Vector2> points; }

    public sealed class PolygonCollider2D : Collider2D
    {
        public readonly List<Vector2[]> Paths = new List<Vector2[]>();
        public int pathCount => Paths.Count;
        public Il2CppStructArray<Vector2> GetPath(int i) => Paths[i];
    }

    public sealed class BoxCollider2D : Collider2D { public Vector2 size; public float edgeRadius; }
    public sealed class CircleCollider2D : Collider2D { public float radius; }

    // ------------------------------------------------------------------ rendu

    public sealed class Shader : Object
    {
        private static readonly Dictionary<string, Shader> Known = new Dictionary<string, Shader>
        {
            ["Hidden/Internal-Colored"] = new Shader { name = "Hidden/Internal-Colored" },
            ["Sprites/Default"] = new Shader { name = "Sprites/Default" },
        };
        public static Shader Find(string n) => Known.TryGetValue(n, out Shader s) ? s : null;
    }

    public sealed class Material : Object
    {
        internal readonly Dictionary<string, float> Floats = new Dictionary<string, float>();
        internal Color Tint = new Color(1f, 1f, 1f);
        public Shader shader;
        public Texture mainTexture { get; set; }
        public int renderQueue = 3000;

        public Material(Shader s)
        {
            shader = s;
            if (s.name != "Hidden/Internal-Colored") return;
            Floats["_SrcBlend"] = 5f; Floats["_DstBlend"] = 10f; Floats["_ZWrite"] = 1f; Floats["_ZTest"] = 4f; Floats["_Cull"] = 0f; Floats["_ZBias"] = 0f;
        }

        public Material(Material m)
        {
            shader = m.shader; mainTexture = m.mainTexture; renderQueue = m.renderQueue; Tint = m.Tint;
            foreach (var kv in m.Floats) Floats[kv.Key] = kv.Value;
        }

        public bool HasProperty(string n) => n == "_Color" || Floats.ContainsKey(n);
        public void SetFloat(string n, float v) => Floats[n] = v;
        public float GetFloat(string n) => F(n, 0f);
        public void SetColor(string n, Color c) { if (n == "_Color") Tint = c; }
        internal float F(string n, float fallback) => Floats.TryGetValue(n, out float v) ? v : fallback;
    }

    public sealed class Mesh : Object
    {
        internal Vector3[] V = Array.Empty<Vector3>();
        internal Vector2[] Uv;
        internal Color32[] C;
        internal int[] T = Array.Empty<int>();
        public Rendering.IndexFormat indexFormat;
        public Bounds bounds { get; private set; }

        public Il2CppStructArray<Vector3> vertices { get => (Vector3[])V.Clone(); set => V = (Vector3[])value.A.Clone(); }
        public Il2CppStructArray<Vector2> uv { get => Uv; set => Uv = (Vector2[])value.A.Clone(); }
        public Il2CppStructArray<Color32> colors32 { get => C; set => C = (Color32[])value.A.Clone(); }
        public Il2CppStructArray<int> triangles { get => (int[])T.Clone(); set => T = (int[])value.A.Clone(); }
        public void MarkDynamic() { }
        public void Clear() { V = Array.Empty<Vector3>(); Uv = null; C = null; T = Array.Empty<int>(); }

        public void RecalculateBounds()
        {
            if (V.Length == 0) return;
            var b = new Bounds { min = V[0], max = V[0] };
            foreach (Vector3 p in V)
            {
                b.min = new Vector3(MathF.Min(b.min.x, p.x), MathF.Min(b.min.y, p.y), MathF.Min(b.min.z, p.z));
                b.max = new Vector3(MathF.Max(b.max.x, p.x), MathF.Max(b.max.y, p.y), MathF.Max(b.max.z, p.z));
            }
            bounds = b;
        }
    }

    public sealed class MeshFilter : Component { public Mesh sharedMesh; public Mesh mesh { get => sharedMesh; set => sharedMesh = value; } }

    public class Renderer : Component
    {
        public bool enabled = true;
        internal Material[] Mats = Array.Empty<Material>();
        public Material sharedMaterial { get => Mats.Length > 0 ? Mats[0] : null; set => Mats = value != null ? new[] { value } : Array.Empty<Material>(); }
        public Material[] sharedMaterials { get => Mats; set => Mats = (Material[])value.Clone(); }
        public int sortingOrder, sortingLayerID;
    }

    public sealed class MeshRenderer : Renderer { }

    public sealed class Sprite : Object
    {
        public Texture2D texture;
        public float pixelsPerUnit = 100f;
        public Vector2 pivot; // en pixels, depuis le coin bas gauche
    }

    public sealed class SpriteRenderer : Renderer
    {
        public Sprite sprite;
        public bool flipX, flipY;
        public Color color = new Color(1f, 1f, 1f);

        public Bounds bounds
        {
            get
            {
                if (sprite == null) return new Bounds { min = transform.position, max = transform.position };
                Matrix4x4 m = transform.localToWorldMatrix;
                float k = 1f / sprite.pixelsPerUnit, x0 = -sprite.pivot.x * k, y0 = -sprite.pivot.y * k,
                      x1 = x0 + sprite.texture.width * k, y1 = y0 + sprite.texture.height * k;
                var b = new Bounds { min = new Vector3(1e9f, 1e9f, 1e9f), max = new Vector3(-1e9f, -1e9f, -1e9f) };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = m.Point((i & 1) == 0 ? x0 : x1, (i & 2) == 0 ? y0 : y1, 0f);
                    b.min = new Vector3(MathF.Min(b.min.x, p.x), MathF.Min(b.min.y, p.y), MathF.Min(b.min.z, p.z));
                    b.max = new Vector3(MathF.Max(b.max.x, p.x), MathF.Max(b.max.y, p.y), MathF.Max(b.max.z, p.z));
                }
                return b;
            }
        }
    }

    public abstract class Texture : Object
    {
        public int width { get; protected set; }
        public int height { get; protected set; }
        public FilterMode filterMode = FilterMode.Bilinear;
        public TextureWrapMode wrapMode = TextureWrapMode.Repeat;
        public int anisoLevel = 1;
        public float mipMapBias;
        internal readonly List<Banc.Image> Levels = new List<Banc.Image>(); // niveau 0 = pleine taille, puis les réductions
    }

    public sealed class Texture2D : Texture
    {
        private readonly bool _mips;
        internal Color32[] Px;

        public Texture2D(int w, int h, TextureFormat f, bool mips)
        {
            width = w; height = h; _mips = mips;
            Px = new Color32[w * h];
        }

        public void SetPixels32(Il2CppStructArray<Color32> px) => Px = (Color32[])px.A.Clone();
        public Il2CppStructArray<Color32> GetPixels32() => (Color32[])Px.Clone();
        public void Apply(bool mips) => Apply(mips, false);

        public void Apply(bool mips, bool noLongerReadable)
        {
            Levels.Clear();
            Levels.Add(new Banc.Image(width, height, Px));
            if (_mips) Banc.Image.Chain(Levels);
        }

        public void ReadPixels(Rect r, int dx, int dy)
        {
            Banc.Image src = RenderTexture.active.Levels[0];
            for (int y = 0; y < (int)r.height; y++)
                Array.Copy(src.Px, ((int)r.y + y) * src.W + (int)r.x, Px, (dy + y) * width + dx, (int)r.width);
        }

        internal void Resize(int w, int h, Color32[] px) { width = w; height = h; Px = px; }
    }

    public sealed class RenderTexture : Texture
    {
        public static RenderTexture active;
        public bool useMipMap, autoGenerateMips;
        public RenderTexture(int w, int h, int depth) { width = w; height = h; Levels.Add(new Banc.Image(w, h, new Color32[w * h])); }
        public bool Create() => true;
        public void Release() { }
        public static RenderTexture GetTemporary(int w, int h, int d, RenderTextureFormat f, RenderTextureReadWrite rw, int aa) => new RenderTexture(w, h, d);
        public static void ReleaseTemporary(RenderTexture t) { }

        internal void Black()
        {
            Array.Clear(Levels[0].Px, 0, Levels[0].Px.Length);
            Fresh();
        }

        internal void Fresh()
        {
            Levels.RemoveRange(1, Levels.Count - 1);
            if (useMipMap && autoGenerateMips) Banc.Image.Chain(Levels);
        }
    }

    public static class ImageConversion
    {
        public static bool LoadImage(Texture2D t, byte[] png)
        {
            Banc.Image i = Banc.Png.Read(Banc.Jpg.ToPng(png));
            t.Resize(i.W, i.H, i.Px);
            t.Apply(true);
            return true;
        }

        public static byte[] EncodeToPNG(Texture2D t) => Banc.Png.Write(new Banc.Image(t.width, t.height, t.Px));
        public static byte[] EncodeToJPG(Texture2D t, int quality) => EncodeToPNG(t);
    }

    public sealed class Camera : Behaviour
    {
        public bool orthographic, useOcclusionCulling, allowHDR, allowMSAA;
        public float orthographicSize = 3f, fieldOfView = 60f, nearClipPlane = 0.3f, farClipPlane = 1000f, depth;
        public int cullingMask = -1;
        public CameraClearFlags clearFlags;
        public Color backgroundColor;
        public RenderTexture targetTexture;
        public Rect rect = new Rect(0f, 0f, 1f, 1f);
        public TransparencySortMode transparencySortMode;
        public Vector3 transparencySortAxis;
        private float _aspect = -1f;
        public float aspect
        {
            get => _aspect > 0f ? _aspect : targetTexture != null ? (float)targetTexture.width / targetTexture.height : 16f / 9f;
            set => _aspect = value;
        }
        public void ResetAspect() => _aspect = -1f;
        public static bool Muette; // essai : une caméra qui ne voit rien (photo noire)
        public void Render()
        {
            if (!gameObject.activeInHierarchy || Muette) { targetTexture.Black(); return; } // éteinte, elle ne photographie rien
            if (orthographic) Banc.Rendu.Sprites(this);
            else Banc.Rendu.Scene(this);
            targetTexture.Fresh();
        }
        public Vector3 WorldToViewportPoint(Vector3 p) => default;
        public Ray ScreenPointToRay(Vector3 p) => default;
    }

    public enum AnisotropicFiltering { Disable, Enable, ForceEnable }
    public static class QualitySettings { public static int antiAliasing; public static ColorSpace activeColorSpace; public static AnisotropicFiltering anisotropicFiltering; }
    public static class SystemInfo
    {
        public static int maxTextureSize = 16384, graphicsMemorySize = 8192, graphicsDeviceVendorID = 0x10DE;
        public static string graphicsDeviceName = "Banc";
    }
    public static class Time { public static float unscaledTime, time, deltaTime = 0.016f; }
    public static class Application { public static RuntimePlatform platform => RuntimePlatform.WindowsPlayer; }

    public static class LayerMask
    {
        public static readonly string[] Names = { "Default", "", "", "", "", "UI", "", "", "Players", "Ship", "Shadow", "Objects", "ShortObjects", "Ghost" };
        public static int NameToLayer(string n) => string.IsNullOrEmpty(n) ? -1 : Array.IndexOf(Names, n);
        public static string LayerToName(int i) => i < Names.Length ? Names[i] : "";
    }
}

// ------------------------------------------------------------------ classes du jeu (juste ce que le décor interroge)

public class Minigame : UnityEngine.MonoBehaviour { }
public sealed class EmergencyMinigame : Minigame { }
public sealed class SystemConsole : UnityEngine.MonoBehaviour { public Minigame MinigamePrefab; public UnityEngine.SpriteRenderer Image; public bool FreeplayOnly; }
public sealed class Console : UnityEngine.MonoBehaviour { public UnityEngine.SpriteRenderer Image; }
public sealed class Vent : UnityEngine.MonoBehaviour { public UnityEngine.SpriteRenderer myRend; }
public sealed class Ladder : UnityEngine.MonoBehaviour { public bool IsTop; public Ladder Destination; }
public sealed class ZiplineBehaviour : UnityEngine.MonoBehaviour
{
    public UnityEngine.Transform landingPositionTop, landingPositionBottom, handleTop, handleBottom;
}
public sealed class HudManager : UnityEngine.MonoBehaviour { }

public sealed class SomeKindaDoor : UnityEngine.MonoBehaviour
{
    public UnityEngine.Collider2D Box, ShadowBox;
}

namespace AmongUs3D
{
    using UnityEngine;

    internal enum MapKind { Skeld, Mira, Polus, Airship, Fungle, Lobby }

    internal static class Platform { public static bool IsMobile; }

    internal static class AmongUs3DPlugin
    {
        internal sealed class Log
        {
            public static bool Verbose;
            public void LogInfo(object o) { if (Verbose) System.Console.WriteLine("  " + o); }
            public void LogDebug(object o) { if (Verbose) System.Console.WriteLine("  (debug) " + o); }
            public void LogWarning(object o) => System.Console.WriteLine("  AVERTISSEMENT " + o);
            public void LogError(object o) => System.Console.WriteLine("  ERREUR " + o);
        }
        public static readonly Log Logger = new Log();
    }

    internal static class Game
    {
        public static MapKind Kind = MapKind.Skeld;
        public static HudManager Hud => null;
        public static MeshRenderer ShadowQuad => null;
        public static int ShadowMask => 1 << U.Layer("Shadow");
        public static int PhysicalMask => (1 << U.Layer("Ship")) | (1 << U.Layer("Objects")) | (1 << U.Layer("ShortObjects"));
        public static MapKind CurrentMapKind(MonoBehaviour root, bool lobby) => Kind;
        public static bool HasUiCameraAbove(Camera main) => true;
        public static bool IsDoor(Component c) => c.GetComponentInParent<SomeKindaDoor>() != null;

        public static Collider2D DoorCollider(Component door, out Collider2D shadow)
        {
            var d = (SomeKindaDoor)door;
            shadow = d.ShadowBox;
            return d.Box;
        }

        public static void CollectVents(MonoBehaviour root, System.Collections.Generic.List<VentInfo> into)
        {
            into.Clear();
            foreach (Vent v in root.GetComponentsInChildren<Vent>(true))
                into.Add(new VentInfo { X = v.transform.position.x, Y = v.transform.position.y, Image = v.myRend });
        }

        public static void CollectConsoles(MonoBehaviour root, System.Collections.Generic.List<(SpriteRenderer Image, bool Always)> into)
        {
            into.Clear();
            foreach (global::Console c in root.GetComponentsInChildren<global::Console>(true)) if (c.Image != null) into.Add((c.Image, false));
            foreach (SystemConsole c in root.GetComponentsInChildren<SystemConsole>(true)) if (c.Image != null) into.Add((c.Image, c.FreeplayOnly));
        }

        public static bool TryPlayerColors(int id, out Color32 main, out Color32 shadow, out Color32 visor)
        {
            main = id == 0 ? U.C32(214, 34, 40) : U.C32(240, 200, 40);
            shadow = id == 0 ? U.C32(122, 14, 56) : U.C32(190, 120, 20);
            visor = U.C32(150, 205, 220);
            return true;
        }
    }

    internal sealed class ProxySystem
    {
        public void HideSourcesForFloor() { }
        public void RestoreHidden() { }
    }
}
