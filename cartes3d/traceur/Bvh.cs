using System;
using System.Numerics;
using System.Threading.Tasks;

/// <summary>Hiérarchie de boîtes (SAH par tranches) sur des triangles, pour lancer des rayons.</summary>
sealed unsafe class Bvh
{
    public struct Node { public Vector3 Min; public int Left; public Vector3 Max; public int Count; }
    public Node[] Nodes; public int[] Index; int _n;
    readonly Vector3[] _a, _e1, _e2; // sommet, arêtes, dans l'ordre des feuilles
    public readonly int[] Tri;       // triangle d'origine
    const int Leaf = 4, Bins = 16;

    public Bvh(float[] p, int nTri)
    {
        var bmin = new Vector3[nTri]; var bmax = new Vector3[nTri]; var c = new Vector3[nTri];
        Index = new int[nTri];
        for (int i = 0; i < nTri; i++)
        {
            Vector3 A = V(p, 9 * i), B = V(p, 9 * i + 3), C = V(p, 9 * i + 6);
            bmin[i] = Vector3.Min(A, Vector3.Min(B, C)); bmax[i] = Vector3.Max(A, Vector3.Max(B, C)); c[i] = (bmin[i] + bmax[i]) * 0.5f; Index[i] = i;
        }
        Nodes = new Node[Math.Max(2, 2 * nTri)]; _n = 1;
        Build(0, 0, nTri, bmin, bmax, c);
        _a = new Vector3[nTri]; _e1 = new Vector3[nTri]; _e2 = new Vector3[nTri]; Tri = new int[nTri];
        for (int k = 0; k < nTri; k++)
        {
            int i = Index[k]; Tri[k] = i;
            Vector3 A = V(p, 9 * i); _a[k] = A; _e1[k] = V(p, 9 * i + 3) - A; _e2[k] = V(p, 9 * i + 6) - A;
        }
    }
    public static Vector3 V(float[] p, int i) => new Vector3(p[i], p[i + 1], p[i + 2]);
    static float Area(Vector3 a, Vector3 b) { Vector3 d = b - a; return d.X * d.Y + d.Y * d.Z + d.Z * d.X; }

    void Build(int node, int from, int count, Vector3[] bmin, Vector3[] bmax, Vector3[] c)
    {
        Vector3 mn = new Vector3(1e30f), mx = new Vector3(-1e30f), cmn = mn, cmx = mx;
        for (int k = from; k < from + count; k++) { int i = Index[k]; mn = Vector3.Min(mn, bmin[i]); mx = Vector3.Max(mx, bmax[i]); cmn = Vector3.Min(cmn, c[i]); cmx = Vector3.Max(cmx, c[i]); }
        Nodes[node].Min = mn; Nodes[node].Max = mx;
        if (count <= Leaf) { Nodes[node].Left = from; Nodes[node].Count = count; return; }
        float best = float.MaxValue; int bAxis = -1, bSplit = 0;
        var cnt = stackalloc int[Bins]; var bmn = stackalloc Vector3[Bins]; var bmx = stackalloc Vector3[Bins]; var right = stackalloc float[Bins];
        for (int ax = 0; ax < 3; ax++)
        {
            float lo = G(cmn, ax), hi = G(cmx, ax); if (hi - lo < 1e-7f) continue;
            float s = Bins / (hi - lo);
            for (int b = 0; b < Bins; b++) { cnt[b] = 0; bmn[b] = new Vector3(1e30f); bmx[b] = new Vector3(-1e30f); }
            for (int k = from; k < from + count; k++) { int i = Index[k]; int b = Math.Min(Bins - 1, (int)((G(c[i], ax) - lo) * s)); cnt[b]++; bmn[b] = Vector3.Min(bmn[b], bmin[i]); bmx[b] = Vector3.Max(bmx[b], bmax[i]); }
            Vector3 rm = new Vector3(1e30f), rM = new Vector3(-1e30f); int rc = 0;
            for (int b = Bins - 1; b > 0; b--) { rc += cnt[b]; rm = Vector3.Min(rm, bmn[b]); rM = Vector3.Max(rM, bmx[b]); right[b] = rc > 0 ? rc * Area(rm, rM) : 1e30f; if (rc == 0) right[b] = 1e30f; }
            Vector3 lm = new Vector3(1e30f), lM = new Vector3(-1e30f); int lc = 0;
            for (int b = 0; b < Bins - 1; b++) { lc += cnt[b]; lm = Vector3.Min(lm, bmn[b]); lM = Vector3.Max(lM, bmx[b]); if (lc == 0 || lc == count) continue; float cost = lc * Area(lm, lM) + right[b + 1]; if (cost < best) { best = cost; bAxis = ax; bSplit = b; } }
        }
        int mid;
        if (bAxis < 0) mid = from + count / 2;
        else
        {
            float lo = G(cmn, bAxis), s = Bins / (G(cmx, bAxis) - lo); mid = from; 
            for (int k = from; k < from + count; k++) { int i = Index[k]; if (Math.Min(Bins - 1, (int)((G(c[i], bAxis) - lo) * s)) <= bSplit) { Index[k] = Index[mid]; Index[mid++] = i; } }
            if (mid == from || mid == from + count) mid = from + count / 2;
        }
        int left = _n; _n += 2; Nodes[node].Left = left; Nodes[node].Count = 0;
        Build(left, from, mid - from, bmin, bmax, c); Build(left + 1, mid, from + count - mid, bmin, bmax, c);
    }
    static float G(Vector3 v, int a) => a == 0 ? v.X : a == 1 ? v.Y : v.Z;

    static float Box(in Node n, Vector3 o, Vector3 inv, float tMax)
    {
        Vector3 t0 = (n.Min - o) * inv, t1 = (n.Max - o) * inv;
        Vector3 a = Vector3.Min(t0, t1), b = Vector3.Max(t0, t1);
        float lo = MathF.Max(MathF.Max(a.X, a.Y), MathF.Max(a.Z, 0f)), hi = MathF.Min(MathF.Min(b.X, b.Y), MathF.Min(b.Z, tMax));
        return lo <= hi ? lo : float.MaxValue;
    }

    /// <summary>Triangle touché le plus proche (position dans l'ordre des feuilles), ou -1.</summary>
    public int Hit(Vector3 o, Vector3 d, ref float tMax, out float u, out float v, bool any = false)
    {
        u = v = 0f; int hit = -1;
        Vector3 inv = new Vector3(1f / d.X, 1f / d.Y, 1f / d.Z);
        int* st = stackalloc int[64]; int sp = 0, node = 0;
        fixed (Node* nodes = Nodes) fixed (Vector3* A = _a) fixed (Vector3* E1 = _e1) fixed (Vector3* E2 = _e2)
        {
            if (Box(nodes[0], o, inv, tMax) == float.MaxValue) return -1;
            while (true)
            {
                Node* n = nodes + node;
                if (n->Count > 0)
                {
                    for (int k = n->Left, e = k + n->Count; k < e; k++)
                    {
                        Vector3 e1 = E1[k], e2 = E2[k], p = Vector3.Cross(d, e2);
                        float det = Vector3.Dot(e1, p); if (det > -1e-12f && det < 1e-12f) continue;
                        float id = 1f / det; Vector3 s = o - A[k]; float uu = Vector3.Dot(s, p) * id; if (uu < 0f || uu > 1f) continue;
                        Vector3 q = Vector3.Cross(s, e1); float vv = Vector3.Dot(d, q) * id; if (vv < 0f || uu + vv > 1f) continue;
                        float t = Vector3.Dot(e2, q) * id; if (t <= 0f || t >= tMax) continue;
                        tMax = t; u = uu; v = vv; hit = k; if (any) return hit;
                    }
                    if (sp == 0) break; node = st[--sp]; continue;
                }
                int l = n->Left; float dl = Box(nodes[l], o, inv, tMax), dr = Box(nodes[l + 1], o, inv, tMax);
                if (dl == float.MaxValue && dr == float.MaxValue) { if (sp == 0) break; node = st[--sp]; continue; }
                if (dr == float.MaxValue) node = l;
                else if (dl == float.MaxValue) node = l + 1;
                else if (dl <= dr) { node = l; st[sp++] = l + 1; }
                else { node = l + 1; st[sp++] = l; }
            }
        }
        return hit;
    }
}
