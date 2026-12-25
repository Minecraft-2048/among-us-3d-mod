using System;
using System.IO;
using System.Numerics;

struct Rng { ulong _s; public Rng(ulong s) { _s = s * 0x9E3779B97F4A7C15UL + 0x1234567; Next(); Next(); } uint Next() { _s = _s * 6364136223846793005UL + 1442695040888963407UL; uint x = (uint)(((_s >> 18) ^ _s) >> 27); int r = (int)(_s >> 59); return (x >> r) | (x << (-r & 31)); } public float F() => (Next() >> 8) * (1f / 16777216f); }

sealed class Tex { public int W, H; public byte[] Px; 
    public Vector4 At(float u, float v) { u -= MathF.Floor(u); v -= MathF.Floor(v); float x = u * W - 0.5f, y = v * H - 0.5f; int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y); float fx = x - x0, fy = y - y0; return Vector4.Lerp(Vector4.Lerp(P(x0, y0), P(x0 + 1, y0), fx), Vector4.Lerp(P(x0, y0 + 1), P(x0 + 1, y0 + 1), fx), fy); }
    Vector4 P(int x, int y) { x = ((x % W) + W) % W; y = ((y % H) + H) % H; int i = 4 * (y * W + x); return new Vector4(Px[i], Px[i + 1], Px[i + 2], Px[i + 3]) * (1f / 255f); } }

struct Mat { public Vector4 Base; public int Tex; public Vector3 Emit; public float Gloss; public int Flags; }
struct Light { public Vector3 C, U, V, E, N; public float Area; } // rectangle : centre, demi-axes, émission

sealed class Scene
{
    public Tex[] Texs; public Mat[] Mats; public int N; public float[] P, Nrm, Uv; public int[] MatOf; public Light[] Lights; public Vector3 Sky; public Bvh Bvh;
    public static Scene Read(string path)
    {
        using var r = new BinaryReader(new BufferedStream(File.OpenRead(path), 1 << 20));
        var s = new Scene(); s.Texs = new Tex[r.ReadInt32()];
        for (int i = 0; i < s.Texs.Length; i++) { int w = r.ReadInt32(), h = r.ReadInt32(); s.Texs[i] = new Tex { W = w, H = h, Px = r.ReadBytes(4 * w * h) }; }
        s.Mats = new Mat[r.ReadInt32()];
        for (int i = 0; i < s.Mats.Length; i++) s.Mats[i] = new Mat { Base = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), Tex = r.ReadInt32(), Emit = V3(r), Gloss = r.ReadSingle(), Flags = r.ReadInt32() };
        s.N = r.ReadInt32(); s.P = F(r, 9 * s.N); s.Nrm = F(r, 9 * s.N); s.Uv = F(r, 6 * s.N); s.MatOf = new int[s.N]; Buffer.BlockCopy(r.ReadBytes(4 * s.N), 0, s.MatOf, 0, 4 * s.N);
        s.Lights = new Light[r.ReadInt32()];
        for (int i = 0; i < s.Lights.Length; i++) { var l = new Light { C = V3(r), U = V3(r), V = V3(r), E = V3(r) }; Vector3 c = Vector3.Cross(l.U, l.V); l.Area = 4f * c.Length(); l.N = Vector3.Normalize(c); s.Lights[i] = l; }
        s.Sky = V3(r); s.Bvh = new Bvh(s.P, s.N); s.Cells(); return s;
    }
    static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
    static float[] F(BinaryReader r, int n) { var f = new float[n]; Buffer.BlockCopy(r.ReadBytes(4 * n), 0, f, 0, 4 * n); return f; }

    public struct Hit { public float T; public Vector3 P, N, Ng; public Vector3 Albedo; public float Alpha; public Vector3 Emit; public float Gloss; public int Mat, Tri; }
    public bool Trace(Vector3 o, Vector3 d, float tMax, out Hit h, ref Rng rng)
    {
        h = default; float t0 = 0f;
        for (int pass = 0; pass < 12; pass++)
        {
            float t = tMax - t0; int k = Bvh.Hit(o, d, ref t, out float u, out float v); if (k < 0) return false;
            int i = Bvh.Tri[k]; float w = 1f - u - v; h.Tri = i; h.Mat = MatOf[i]; ref Mat m = ref Mats[h.Mat]; h.P = o + d * t; h.T = t0 + t;
            Vector4 c = m.Base; if (m.Tex >= 0) { float uu = Uv[6 * i] * w + Uv[6 * i + 2] * u + Uv[6 * i + 4] * v, vv = Uv[6 * i + 1] * w + Uv[6 * i + 3] * u + Uv[6 * i + 5] * v; c *= Texs[m.Tex].At(uu, vv); }
            h.Alpha = c.W;
            if (c.W < 0.999f && ((m.Flags & 2) != 0 || rng.F() > c.W)) { if ((m.Flags & 2) != 0 && c.W >= 0.5f) { } else { o = h.P + d * 2e-4f; t0 = h.T; continue; } }
            h.Albedo = new Vector3(c.X, c.Y, c.Z); h.Emit = m.Emit * ((m.Flags & 4) != 0 ? h.Albedo : Vector3.One); h.Gloss = m.Gloss;
            Vector3 A = Bvh.V(P, 9 * i), B = Bvh.V(P, 9 * i + 3), C = Bvh.V(P, 9 * i + 6); h.Ng = Vector3.Normalize(Vector3.Cross(B - A, C - A));
            Vector3 n = Bvh.V(Nrm, 9 * i) * w + Bvh.V(Nrm, 9 * i + 3) * u + Bvh.V(Nrm, 9 * i + 6) * v; h.N = n.LengthSquared() > 1e-8f ? Vector3.Normalize(n) : h.Ng;
            if (Vector3.Dot(h.Ng, d) > 0f) h.Ng = -h.Ng; if (Vector3.Dot(h.N, h.Ng) < 0f) h.N = -h.N;
            return true;
        }
        return false;
    }
    public bool Visible(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; float len = d.Length(); if (len < 1e-5f) return true; d /= len; float t = len - 2e-3f; if (t <= 0f) return true;
        // les surfaces transparentes laissent passer
        Vector3 o = a; for (int pass = 0; pass < 8; pass++) { float tt = t; int k = Bvh.Hit(o, d, ref tt, out float u, out float v); if (k < 0) return true; int i = Bvh.Tri[k]; ref Mat m = ref Mats[MatOf[i]]; if ((m.Flags & 1) == 0) return false; float al = m.Base.W; if (m.Tex >= 0) { float w = 1f - u - v; al *= Texs[m.Tex].At(Uv[6 * i] * w + Uv[6 * i + 2] * u + Uv[6 * i + 4] * v, Uv[6 * i + 1] * w + Uv[6 * i + 3] * u + Uv[6 * i + 5] * v).W; } if (al > 0.6f) return false; o += d * (tt + 1e-3f); t -= tt + 1e-3f; if (t <= 0f) return true; } return false;
    }
    public static Vector3 Cos(Vector3 n, ref Rng r)
    {
        float a = 2f * MathF.PI * r.F(), z = 1f - 2f * r.F(), q = MathF.Sqrt(MathF.Max(0f, 1f - z * z)); Vector3 d = n + new Vector3(q * MathF.Cos(a), q * MathF.Sin(a), z); float l = d.LengthSquared(); return l < 1e-6f ? n : d / MathF.Sqrt(l);
    }
    /// <summary>Éclairement reçu (cd = 1 : multiplié par l'albédo, donne la couleur) au point p de normale n.</summary>
    public Vector3 Irradiance(Vector3 p, Vector3 n, int bounces, ref Rng r, float emitScale = 1f)
    {
        Vector3 e = Direct(p, n, ref r); if (bounces <= 0) return e;
        Vector3 d = Cos(n, ref r);
        if (!Trace(p + n * 1e-3f, d, 1e3f, out Hit h, ref r)) return e + Sky;
        if (h.Emit != Vector3.Zero && (Mats[h.Mat].Flags & 8) == 0) e += h.Emit * emitScale;
        Vector3 q = h.P + h.Ng * 1e-3f;
        return e + Vector3.Min(h.Albedo, new Vector3(0.9f)) * Irradiance(q, h.N, bounces - 1, ref r, emitScale);
    }
    // lampes utiles par case de 1 unité (au sol) : celles à moins de 8 unités
    int[][] _near; int _gx, _gy, _gw, _gh;
    void Cells()
    {
        float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f; for (int i = 0; i < P.Length; i += 3) { x0 = MathF.Min(x0, P[i]); x1 = MathF.Max(x1, P[i]); y0 = MathF.Min(y0, P[i + 1]); y1 = MathF.Max(y1, P[i + 1]); }
        _gx = (int)MathF.Floor(x0); _gy = (int)MathF.Floor(y0); _gw = (int)MathF.Ceiling(x1) - _gx + 1; _gh = (int)MathF.Ceiling(y1) - _gy + 1; _near = new int[_gw * _gh][];
        for (int j = 0; j < _gh; j++) for (int i = 0; i < _gw; i++) { var l = new System.Collections.Generic.List<int>(); for (int k = 0; k < Lights.Length; k++) { float dx = Lights[k].C.X - (_gx + i + 0.5f), dy = Lights[k].C.Y - (_gy + j + 0.5f); if (dx * dx + dy * dy < 64f) l.Add(k); } _near[j * _gw + i] = l.ToArray(); }
    }
    public Vector3 Direct(Vector3 p, Vector3 n, ref Rng r)
    {
        if (Lights.Length == 0) return Vector3.Zero;
        int cx = Math.Clamp((int)MathF.Floor(p.X) - _gx, 0, _gw - 1), cy = Math.Clamp((int)MathF.Floor(p.Y) - _gy, 0, _gh - 1); int[] near = _near[cy * _gw + cx]; if (near.Length == 0) return Vector3.Zero;
        // tirage selon l'éclairement non masqué
        Span<float> w = stackalloc float[near.Length]; float sum = 0f;
        for (int i = 0; i < near.Length; i++) { ref Light l = ref Lights[near[i]]; Vector3 d = l.C - p; float d2 = d.LengthSquared(); float c = Vector3.Dot(n, d) + 0.5f; float ct = -Vector3.Dot(l.N, d) + 0.3f; if (c <= 0f || ct <= 0f) { w[i] = 0f; continue; } w[i] = l.Area * (l.E.X + l.E.Y + l.E.Z) * c * ct / ((d2 + 0.05f) * (d2 + 0.05f)); sum += w[i]; }
        if (sum <= 0f) return Vector3.Zero;
        float x = r.F() * sum; int k = 0; while (k < near.Length - 1 && x >= w[k]) { x -= w[k]; k++; } if (w[k] <= 0f) return Vector3.Zero;
        ref Light li = ref Lights[near[k]]; Vector3 q = li.C + li.U * (2f * r.F() - 1f) + li.V * (2f * r.F() - 1f), dd = q - p; float dist2 = dd.LengthSquared(), dist = MathF.Sqrt(dist2); dd /= dist;
        float cs = Vector3.Dot(n, dd), cl = -Vector3.Dot(li.N, dd); if (cs <= 0f || cl <= 0f) return Vector3.Zero;
        if (!Visible(p + n * 1e-3f, q)) return Vector3.Zero;
        return li.E * (cs * cl * li.Area / (MathF.PI * MathF.Max(dist2, 0.01f))) * (sum / w[k]);
    }
}
