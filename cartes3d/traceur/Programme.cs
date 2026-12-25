using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;

static class Programme
{
    static int Main(string[] a)
    {
        var sw = Stopwatch.StartNew(); Scene s = Scene.Read(a[1]); Console.WriteLine($"scène : {s.N} triangles, {s.Lights.Length} lampes, {sw.ElapsedMilliseconds} ms");
        if (a[0] == "rendu") return Rendu(s, a);
        if (a[0] == "cuire") return Cuire(s, a);
        return 1;
    }
    static float F(string x) => float.Parse(x, CultureInfo.InvariantCulture);

    // rendu scene.bin sortie.ppm L H rayons rebonds expo ex ey ez cx cy cz fov
    static int Rendu(Scene s, string[] a)
    {
        int W = int.Parse(a[3]), H = int.Parse(a[4]), spp = int.Parse(a[5]), bounces = int.Parse(a[6]); float ex = F(a[7]);
        Vector3 eye = new Vector3(F(a[8]), F(a[9]), F(a[10])), at = new Vector3(F(a[11]), F(a[12]), F(a[13])); float fov = F(a[14]);
        Vector3 f = Vector3.Normalize(at - eye), rgt = Vector3.Normalize(Vector3.Cross(f, new Vector3(0, 0, 1))), up = Vector3.Cross(rgt, f); float k = MathF.Tan(fov * MathF.PI / 360f);
        var sw = Stopwatch.StartNew(); var px = new byte[3 * W * H];
        Parallel.For(0, H, y =>
        {
            for (int x = 0; x < W; x++)
            {
                var r = new Rng((ulong)(y * W + x) + 77); Vector3 c = Vector3.Zero;
                for (int i = 0; i < spp; i++)
                {
                    float sx = (2f * (x + r.F()) / W - 1f) * k * W / H, sy = (1f - 2f * (y + r.F()) / H) * k; Vector3 d = Vector3.Normalize(f + rgt * sx + up * sy), L = Vector3.Zero, th = Vector3.One, o = eye;
                    for (int b = 0; b < 3; b++)
                    {
                        if (!s.Trace(o, d, 1e3f, out Scene.Hit h, ref r)) { L += th * s.Sky; break; }
                        L += th * h.Emit; float fr = h.Gloss <= 0f ? 0f : h.Gloss + (1f - h.Gloss) * MathF.Pow(1f - MathF.Abs(Vector3.Dot(h.N, d)), 5f) * 0.6f;
                        if (r.F() < fr) { o = h.P + h.Ng * 1e-3f; d = Vector3.Reflect(d, h.N); continue; }
                        L += th * h.Albedo * s.Irradiance(h.P + h.Ng * 1e-3f, h.N, bounces, ref r); break;
                    }
                    c += Vector3.Min(L, new Vector3(6f));
                }
                c *= ex / spp; int o3 = 3 * (y * W + x); px[o3] = T(c.X); px[o3 + 1] = T(c.Y); px[o3 + 2] = T(c.Z);
            }
        });
        using (var w = new FileStream(a[2], FileMode.Create)) { var hd = System.Text.Encoding.ASCII.GetBytes($"P6\n{W} {H}\n255\n"); w.Write(hd); w.Write(px); }
        Console.WriteLine($"rendu {sw.ElapsedMilliseconds} ms"); return 0;
    }
    static byte T(float v) { v = MathF.Max(0f, v); v = v < 0.7f ? v : 0.7f + 0.3f * (1f - MathF.Exp(-(v - 0.7f) / 0.3f)); return (byte)MathF.Min(255f, 255f * v + 0.5f); }

    // cuire scene.bin points.bin sortie.bin rayons rebonds : pour chaque point (position, normale), l'éclairement reçu (3 nombres),
    // puis la distance libre moyenne devant lui (1 nombre, au plus 1) : presque nulle si le point est enfoui dans un autre objet
    static int Cuire(Scene s, string[] a)
    {
        byte[] raw = File.ReadAllBytes(a[2]); int n = raw.Length / 24; var pts = new float[6 * n]; Buffer.BlockCopy(raw, 0, pts, 0, raw.Length);
        int spp = int.Parse(a[4]), bounces = int.Parse(a[5]); var o = new float[4 * n]; var sw = Stopwatch.StartNew();
        Parallel.For(0, (n + 255) / 256, blk =>
        {
            for (int i = blk * 256; i < Math.Min(n, blk * 256 + 256); i++)
            {
                Vector3 p = Bvh.V(pts, 6 * i), nn = Bvh.V(pts, 6 * i + 3), c = Vector3.Zero; var r = new Rng((ulong)i + 991); float libre = 0f;
                for (int k = 0; k < 10; k++) libre += s.Trace(p, Scene.Cos(nn, ref r), 1f, out Scene.Hit h, ref r) ? h.T : 1f;
                libre /= 10f; o[4 * i + 3] = libre; if (libre < 0.004f) continue;
                for (int k = 0; k < spp; k++) c += Vector3.Min(s.Irradiance(p, nn, bounces, ref r), new Vector3(5f));
                c /= spp; o[4 * i] = c.X; o[4 * i + 1] = c.Y; o[4 * i + 2] = c.Z;
            }
        });
        var res = new byte[16 * n]; Buffer.BlockCopy(o, 0, res, 0, res.Length); File.WriteAllBytes(a[3], res); Console.WriteLine($"{n} points cuits en {sw.ElapsedMilliseconds} ms"); return 0;
    }
}
