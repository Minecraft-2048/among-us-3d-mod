// Moteur de rendu logiciel du banc d'essai : reproduit les deux seuls shaders dont le mod se sert dans le jeu
// (Hidden/Internal-Colored et Sprites/Default), l'ordre de dessin de Unity, les mipmaps et le filtrage anisotrope.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using UnityEngine;

namespace Banc
{
    /// <summary>Image RVBA 8 bits, première ligne en bas (comme les textures de Unity).</summary>
    public sealed class Image
    {
        public readonly int W, H;
        public readonly Color32[] Px;
        public Image(int w, int h, Color32[] px) { W = w; H = h; Px = px; }

        /// <summary>Ajoute les réductions successives (moyenne de 2 x 2, pondérée par l'opacité).</summary>
        public static void Chain(List<Image> levels)
        {
            Image s = levels[levels.Count - 1];
            while (s.W > 1 || s.H > 1)
            {
                int w = Math.Max(1, s.W / 2), h = Math.Max(1, s.H / 2);
                var d = new Image(w, h, new Color32[w * h]);
                Image src = s;
                Parallel.For(0, h, y =>
                {
                    int y0 = Math.Min(2 * y, src.H - 1), y1 = Math.Min(2 * y + 1, src.H - 1);
                    for (int x = 0; x < w; x++)
                    {
                        int x0 = Math.Min(2 * x, src.W - 1), x1 = Math.Min(2 * x + 1, src.W - 1);
                        Color32 a = src.Px[y0 * src.W + x0], b = src.Px[y0 * src.W + x1], c = src.Px[y1 * src.W + x0], e = src.Px[y1 * src.W + x1];
                        d.Px[y * w + x] = new Color32
                        {
                            r = (byte)((a.r + b.r + c.r + e.r + 2) >> 2), g = (byte)((a.g + b.g + c.g + e.g + 2) >> 2),
                            b = (byte)((a.b + b.b + c.b + e.b + 2) >> 2), a = (byte)((a.a + b.a + c.a + e.a + 2) >> 2),
                        };
                    }
                });
                levels.Add(d);
                s = d;
            }
        }
    }

    public static class Png
    {
        private static readonly uint[] Table = BuildTable();

        private static uint[] BuildTable()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        public static byte[] Write(Image im)
        {
            var raw = new byte[im.H * (1 + 3 * im.W)];
            for (int y = 0, o = 0; y < im.H; y++)
            {
                raw[o++] = 0;
                int row = (im.H - 1 - y) * im.W;
                for (int x = 0; x < im.W; x++) { Color32 c = im.Px[row + x]; raw[o++] = c.r; raw[o++] = c.g; raw[o++] = c.b; }
            }
            var z = new MemoryStream();
            using (var d = new ZLibStream(z, CompressionLevel.Fastest, true)) d.Write(raw, 0, raw.Length);
            var ms = new MemoryStream();
            ms.Write(new byte[] { 0x89, (byte)'P', (byte)'N', (byte)'G', 13, 10, 26, 10 });
            var head = new byte[13];
            Be(head, 0, (uint)im.W); Be(head, 4, (uint)im.H); head[8] = 8; head[9] = 2;
            Chunk(ms, "IHDR", head);
            Chunk(ms, "IDAT", z.ToArray());
            Chunk(ms, "IEND", Array.Empty<byte>());
            return ms.ToArray();
        }

        private static void Be(byte[] b, int o, uint v) { b[o] = (byte)(v >> 24); b[o + 1] = (byte)(v >> 16); b[o + 2] = (byte)(v >> 8); b[o + 3] = (byte)v; }

        private static void Chunk(Stream s, string type, byte[] data)
        {
            var b = new byte[data.Length + 12];
            Be(b, 0, (uint)data.Length);
            for (int i = 0; i < 4; i++) b[4 + i] = (byte)type[i];
            Array.Copy(data, 0, b, 8, data.Length);
            uint c = 0xFFFFFFFFu;
            for (int i = 4; i < 8 + data.Length; i++) c = Table[(c ^ b[i]) & 0xFF] ^ (c >> 8);
            Be(b, 8 + data.Length, c ^ 0xFFFFFFFFu);
            s.Write(b, 0, b.Length);
        }

        /// <summary>PNG 8 bits RVB ou RVBA, non entrelacé (les textures du mod).</summary>
        public static Image Read(byte[] f)
        {
            int w = 0, h = 0, ch = 4;
            var idat = new MemoryStream();
            for (int p = 8; p + 8 <= f.Length;)
            {
                int len = (f[p] << 24) | (f[p + 1] << 16) | (f[p + 2] << 8) | f[p + 3];
                string type = System.Text.Encoding.ASCII.GetString(f, p + 4, 4);
                if (type == "IHDR")
                {
                    w = (f[p + 8] << 24) | (f[p + 9] << 16) | (f[p + 10] << 8) | f[p + 11];
                    h = (f[p + 12] << 24) | (f[p + 13] << 16) | (f[p + 14] << 8) | f[p + 15];
                    if (f[p + 16] != 8 || (f[p + 17] != 2 && f[p + 17] != 6) || f[p + 20] != 0) throw new InvalidDataException("PNG non géré");
                    ch = f[p + 17] == 2 ? 3 : 4;
                }
                else if (type == "IDAT") idat.Write(f, p + 8, len);
                p += 12 + len;
            }
            idat.Position = 0;
            var raw = new MemoryStream();
            using (var z = new ZLibStream(idat, CompressionMode.Decompress)) z.CopyTo(raw);
            byte[] r = raw.ToArray();
            int stride = w * ch;
            var px = new Color32[w * h];
            var prev = new byte[stride];
            var cur = new byte[stride];
            for (int y = 0; y < h; y++)
            {
                int o = y * (stride + 1), filter = r[o++];
                for (int i = 0; i < stride; i++)
                {
                    int a = i >= ch ? cur[i - ch] : 0, b = prev[i], c = i >= ch ? prev[i - ch] : 0, v = r[o + i];
                    if (filter == 1) v += a;
                    else if (filter == 2) v += b;
                    else if (filter == 3) v += (a + b) >> 1;
                    else if (filter == 4)
                    {
                        int q = a + b - c, da = Math.Abs(q - a), db = Math.Abs(q - b), dc = Math.Abs(q - c);
                        v += da <= db && da <= dc ? a : db <= dc ? b : c;
                    }
                    cur[i] = (byte)v;
                }
                for (int x = 0; x < w; x++)
                    px[(h - 1 - y) * w + x] = new Color32 { r = cur[x * ch], g = cur[x * ch + 1], b = cur[x * ch + 2], a = ch == 4 ? cur[x * ch + 3] : (byte)255 };
                (prev, cur) = (cur, prev);
            }
            return new Image(w, h, px);
        }
    }

    /// <summary>Images JPEG (textures de la carte modélisée) : converties une fois en PNG par Python (Pillow), puis gardées.</summary>
    internal static class Jpg
    {
        public static byte[] ToPng(byte[] data)
        {
            if (data.Length < 3 || data[0] != 0xFF || data[1] != 0xD8) return data;
            string dir = Path.Combine(Path.GetTempPath(), "au3d-banc-jpg"), key = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data), 0, 12);
            string png = Path.Combine(dir, key + ".png");
            if (!File.Exists(png))
            {
                Directory.CreateDirectory(dir);
                // deux essais peuvent tourner en même temps : chacun écrit son fichier, puis le met en place d'un coup
                string moi = key + "-" + Environment.ProcessId, jpg = Path.Combine(dir, moi + ".jpg"), neuf = Path.Combine(dir, moi + ".png");
                File.WriteAllBytes(jpg, data);
                var p = System.Diagnostics.Process.Start("python3", new[] { "-I", "-c", "import sys; from PIL import Image; Image.open(sys.argv[1]).convert('RGBA').save(sys.argv[2], compress_level=1)", jpg, neuf });
                p.WaitForExit();
                if (p.ExitCode != 0) throw new InvalidOperationException("conversion JPEG impossible (Python et Pillow sont nécessaires)");
                File.Move(neuf, png, true);
                File.Delete(jpg);
            }
            return File.ReadAllBytes(png);
        }
    }

    public static class Rendu
    {
        /// <summary>Échantillons par côté de pixel (2 = comme l'anticrénelage x4 du mod).</summary>
        public static int Smooth = 2;

        // ------------------------------------------------------------------ carte vue de dessus

        /// <summary>Caméra orthographique : les dessins 2D de la carte (SpriteRenderer), du plus loin au plus près.</summary>
        public static void Sprites(Camera cam)
        {
            Image rt = cam.targetTexture.Levels[0];
            int w = rt.W, h = rt.H;
            Vector3 p = cam.transform.position;
            float hh = cam.orthographicSize, hw = hh * cam.aspect, sx = 2f * hw / w, sy = 2f * hh / h, x0 = p.x - hw, y0 = p.y - hh;
            var list = new List<SpriteRenderer>();
            foreach (GameObject go in GameObject.All)
            {
                if ((cam.cullingMask & (1 << go.layer)) == 0) continue;
                SpriteRenderer s = go.GetComponent<SpriteRenderer>();
                if (s != null && s.enabled && s.sprite != null && go.activeInHierarchy) list.Add(s);
            }
            var order = new Dictionary<SpriteRenderer, int>();
            for (int i = 0; i < list.Count; i++) order[list[i]] = i;
            list.Sort((a, b) =>
            {
                int c = a.sortingOrder.CompareTo(b.sortingOrder);
                if (c == 0) c = b.transform.position.z.CompareTo(a.transform.position.z);
                return c != 0 ? c : order[a].CompareTo(order[b]);
            });
            Color bg = cam.backgroundColor;
            var clear = new Color32 { r = B(bg.r), g = B(bg.g), b = B(bg.b), a = 255 };
            Parallel.For(0, h, y =>
            {
                for (int x = 0; x < w; x++) rt.Px[y * w + x] = clear;
                float wy = y0 + (y + 0.5f) * sy;
                foreach (SpriteRenderer s in list)
                {
                    Bounds b = s.bounds;
                    if (wy < b.min.y || wy > b.max.y) continue;
                    int ix0 = Math.Max(0, (int)((b.min.x - x0) / sx) - 1), ix1 = Math.Min(w - 1, (int)((b.max.x - x0) / sx) + 1);
                    Matrix4x4 m = s.transform.localToWorldMatrix;
                    float det = m.m00 * m.m11 - m.m01 * m.m10, k = s.sprite.pixelsPerUnit;
                    Texture2D tex = s.sprite.texture;
                    float scale = MathF.Sqrt(MathF.Abs(sx * sy / det)) * k, lod = MathF.Max(0f, MathF.Log2(scale));
                    for (int x = ix0; x <= ix1; x++)
                    {
                        float dx = x0 + (x + 0.5f) * sx - m.m03, dy = wy - m.m13;
                        float u = ((m.m11 * dx - m.m01 * dy) / det * k + s.sprite.pivot.x) / tex.width;
                        float v = ((-m.m10 * dx + m.m00 * dy) / det * k + s.sprite.pivot.y) / tex.height;
                        if (u < 0f || v < 0f || u > 1f || v > 1f) continue;
                        Tri(tex, u, v, lod, out float r, out float g, out float bl, out float a);
                        a *= s.color.a;
                        ref Color32 d = ref rt.Px[y * w + x];
                        d.r = B(r * s.color.r * a + d.r / 255f * (1f - a));
                        d.g = B(g * s.color.g * a + d.g / 255f * (1f - a));
                        d.b = B(bl * s.color.b * a + d.b / 255f * (1f - a));
                    }
                }
            });
        }

        private static byte B(float v) => v <= 0f ? (byte)0 : v >= 1f ? (byte)255 : (byte)(v * 255f + 0.5f);

        // ------------------------------------------------------------------ textures

        private static void Bil(Image im, bool repeat, float u, float v, ref float r, ref float g, ref float b, ref float a, float k)
        {
            float fx = u * im.W - 0.5f, fy = v * im.H - 0.5f;
            int x = (int)MathF.Floor(fx), y = (int)MathF.Floor(fy);
            float tx = fx - x, ty = fy - y;
            int x0, x1, y0, y1;
            if (repeat)
            {
                x0 = ((x % im.W) + im.W) % im.W; x1 = (x0 + 1) % im.W;
                y0 = ((y % im.H) + im.H) % im.H; y1 = (y0 + 1) % im.H;
            }
            else
            {
                x0 = Math.Clamp(x, 0, im.W - 1); x1 = Math.Clamp(x + 1, 0, im.W - 1);
                y0 = Math.Clamp(y, 0, im.H - 1); y1 = Math.Clamp(y + 1, 0, im.H - 1);
            }
            Color32 c00 = im.Px[y0 * im.W + x0], c10 = im.Px[y0 * im.W + x1], c01 = im.Px[y1 * im.W + x0], c11 = im.Px[y1 * im.W + x1];
            float w00 = (1 - tx) * (1 - ty) * k, w10 = tx * (1 - ty) * k, w01 = (1 - tx) * ty * k, w11 = tx * ty * k;
            r += c00.r * w00 + c10.r * w10 + c01.r * w01 + c11.r * w11;
            g += c00.g * w00 + c10.g * w10 + c01.g * w01 + c11.g * w11;
            b += c00.b * w00 + c10.b * w10 + c01.b * w01 + c11.b * w11;
            a += c00.a * w00 + c10.a * w10 + c01.a * w01 + c11.a * w11;
        }

        /// <summary>Filtrage trilinéaire (entre deux réductions).</summary>
        private static void Tri(Texture t, float u, float v, float lod, out float r, out float g, out float b, out float a)
        {
            r = g = b = a = 0f;
            List<Image> l = t.Levels;
            bool rep = t.wrapMode == TextureWrapMode.Repeat;
            lod = Math.Clamp(lod, 0f, l.Count - 1);
            int i = (int)lod;
            float f = lod - i;
            const float n = 1f / 255f;
            Bil(l[i], rep, u, v, ref r, ref g, ref b, ref a, (1f - f) * n);
            if (f > 0.001f) Bil(l[i + 1], rep, u, v, ref r, ref g, ref b, ref a, f * n);
        }

        // ------------------------------------------------------------------ vue 3D

        private struct P { public float X, Y, W, R, G, B, A, U, V; } // écran, 1/z, couleur et texture

        private sealed class Draw
        {
            public Material Mat;
            public bool Textured, ZWrite;
            public int Cull, Src, Dst;
            public float Bias;
            public bool Always;
            public string Name;
            public List<P> Pts = new List<P>();
        }

        /// <summary>Caméra en perspective : les maillages 3D, opaques puis transparents, triés comme le fait Unity.</summary>
        public static void Scene(Camera cam)
        {
            Image rt = cam.targetTexture.Levels[0];
            int S = Smooth, w = rt.W * S, h = rt.H * S;
            Vector3 eye = cam.transform.position;
            Quaternion q = cam.transform.rotation;
            Vector3 ex = q.Rotate(new Vector3(1, 0, 0)), ey = q.Rotate(new Vector3(0, 1, 0)), ez = q.Rotate(new Vector3(0, 0, 1));
            float f = h * 0.5f / MathF.Tan(cam.fieldOfView * MathF.PI / 360f), near = cam.nearClipPlane;

            var items = new List<(Renderer R, Mesh M, Material Mat, float Dist, int Id)>();
            foreach (GameObject go in GameObject.All)
            {
                if ((cam.cullingMask & (1 << go.layer)) == 0) continue;
                SpriteRenderer sr = go.GetComponent<SpriteRenderer>();
                if (sr != null && sr.enabled && sr.sprite != null && go.activeInHierarchy)
                {
                    // dessin : un simple rectangle autour de son point d'attache
                    Texture2D t = sr.sprite.texture;
                    float k = 1f / sr.sprite.pixelsPerUnit, sx = sr.flipX ? -k : k, sy = sr.flipY ? -k : k, px = sr.sprite.pivot.x, py = sr.sprite.pivot.y;
                    var quad = new Mesh
                    {
                        vertices = new[] { new Vector3(-px * sx, -py * sy, 0f), new Vector3((t.width - px) * sx, -py * sy, 0f), new Vector3((t.width - px) * sx, (t.height - py) * sy, 0f), new Vector3(-px * sx, (t.height - py) * sy, 0f) },
                        uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) },
                        triangles = new[] { 0, 2, 1, 0, 3, 2 },
                    };
                    var paint = new Material(Shader.Find("Sprites/Default")) { mainTexture = t };
                    paint.SetColor("_Color", sr.color);
                    Vector3 d = go.transform.position - eye;
                    items.Add((sr, quad, paint, d.x * ez.x + d.y * ez.y + d.z * ez.z, items.Count));
                    continue;
                }
                MeshRenderer r = go.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || r.sharedMaterial == null || !go.activeInHierarchy) continue;
                Mesh m = go.GetComponent<MeshFilter>()?.sharedMesh;
                if (m == null || m.T.Length == 0) continue;
                Bounds b = m.bounds;
                Vector3 c = go.transform.localToWorldMatrix.Point(b.center.x, b.center.y, b.center.z) - eye;
                // plusieurs matériaux : le maillage entier est redessiné avec chacun, chacun dans sa file
                foreach (Material mat in r.Mats) items.Add((r, m, mat, c.x * ez.x + c.y * ez.y + c.z * ez.z, items.Count));
            }
            items.Sort((a, b) =>
            {
                int qa = a.Mat.renderQueue, qb = b.Mat.renderQueue;
                bool ta = qa > 2500, tb = qb > 2500;
                if (ta != tb) return ta ? 1 : -1;
                int c = a.R.sortingOrder.CompareTo(b.R.sortingOrder);
                if (c == 0) c = qa.CompareTo(qb);
                if (c == 0) c = ta ? b.Dist.CompareTo(a.Dist) : a.Dist.CompareTo(b.Dist);
                return c != 0 ? c : a.Id.CompareTo(b.Id);
            });

            var draws = new List<Draw>();
            foreach ((Renderer r, Mesh m, Material mat, _, _) in items)
            {
                bool tex = mat.shader.name == "Sprites/Default";
                var d = new Draw
                {
                    Mat = mat, Textured = tex, ZWrite = !tex && mat.F("_ZWrite", 0f) > 0.5f, Cull = tex ? 0 : (int)mat.F("_Cull", 0f),
                    Src = tex ? 1 : (int)mat.F("_SrcBlend", 5f), Dst = tex ? 10 : (int)mat.F("_DstBlend", 10f), Bias = tex ? 0f : mat.F("_ZBias", 0f),
                    Always = !tex && mat.F("_ZTest", 4f) > 7.5f,
                };
                Matrix4x4 l2w = r.transform.localToWorldMatrix;
                Vector3 scale = r.transform.lossyScale;
                if (scale.x * scale.y * scale.z < 0f && d.Cull != 0) d.Cull = 3 - d.Cull; // objet en miroir : Unity garde ses faces avant
                int n = m.V.Length;
                var cs = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = l2w.Point(m.V[i].x, m.V[i].y, m.V[i].z) - eye;
                    cs[i] = new Vector3(p.x * ex.x + p.y * ex.y + p.z * ex.z, p.x * ey.x + p.y * ey.y + p.z * ey.z, p.x * ez.x + p.y * ez.y + p.z * ez.z);
                }
                var poly = new List<(Vector3 C, float R, float G, float B, float A, float U, float V)>(4);
                var clip = new List<(Vector3 C, float R, float G, float B, float A, float U, float V)>(4);
                Color tint = mat.Tint;
                for (int t = 0; t + 2 < m.T.Length; t += 3)
                {
                    poly.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        int i = m.T[t + k];
                        Color32 c = m.C != null && m.C.Length == n ? m.C[i] : new Color32 { r = 255, g = 255, b = 255, a = 255 };
                        Vector2 uv = m.Uv != null && m.Uv.Length == n ? m.Uv[i] : default;
                        poly.Add((cs[i], c.r / 255f * tint.r, c.g / 255f * tint.g, c.b / 255f * tint.b, c.a / 255f * tint.a, uv.x, uv.y));
                    }
                    if (poly[0].C.z < near && poly[1].C.z < near && poly[2].C.z < near) continue;
                    clip.Clear();
                    for (int k = 0; k < 3; k++)
                    {
                        var a = poly[k];
                        var b = poly[(k + 1) % 3];
                        if (a.C.z >= near) clip.Add(a);
                        if (a.C.z >= near != b.C.z >= near)
                        {
                            float s = (near - a.C.z) / (b.C.z - a.C.z);
                            clip.Add((a.C + (b.C - a.C) * s, a.R + (b.R - a.R) * s, a.G + (b.G - a.G) * s, a.B + (b.B - a.B) * s,
                                      a.A + (b.A - a.A) * s, a.U + (b.U - a.U) * s, a.V + (b.V - a.V) * s));
                        }
                    }
                    for (int k = 1; k + 1 < clip.Count; k++) { Add(clip[0]); Add(clip[k]); Add(clip[k + 1]); }
                }
                d.Name = r.gameObject.name + " / " + mat.name + " ordre " + r.sortingOrder;
                if (d.Pts.Count > 0) draws.Add(d);

                void Add((Vector3 C, float R, float G, float B, float A, float U, float V) v)
                {
                    float iz = 1f / v.C.z;
                    d.Pts.Add(new P { X = w * 0.5f + v.C.x * f * iz, Y = h * 0.5f + v.C.y * f * iz, W = iz, R = v.R * iz, G = v.G * iz, B = v.B * iz, A = v.A * iz, U = v.U * iz, V = v.V * iz });
                }
            }

            if (Probe != null && rt.W > 100) Spy(draws, Probe[0] * S, h - Probe[1] * S);

            var col = new float[w * h * 3];
            var dep = new float[w * h];
            const int bands = 24;
            Color bg = cam.backgroundColor;
            Parallel.For(0, bands, band =>
            {
                int y0 = h * band / bands, y1 = h * (band + 1) / bands;
                for (int i = y0 * w; i < y1 * w; i++) { col[3 * i] = bg.r; col[3 * i + 1] = bg.g; col[3 * i + 2] = bg.b; }
                foreach (Draw d in draws)
                    for (int t = 0; t < d.Pts.Count; t += 3) Triangle(d, d.Pts[t], d.Pts[t + 1], d.Pts[t + 2], col, dep, w, y0, y1, S);
            });

            Parallel.For(0, rt.H, y =>
            {
                for (int x = 0; x < rt.W; x++)
                {
                    float r = 0f, g = 0f, b = 0f;
                    for (int j = 0; j < S; j++)
                    for (int i = 0; i < S; i++)
                    {
                        int k = 3 * ((y * S + j) * w + x * S + i);
                        r += col[k]; g += col[k + 1]; b += col[k + 2];
                    }
                    float n = 1f / (S * S);
                    rt.Px[y * rt.W + x] = new Color32 { r = B(r * n), g = B(g * n), b = B(b * n), a = 255 };
                }
            });
        }

        private static float Factor(int mode, float s, float d, float sa)
        {
            switch (mode)
            {
                case 0: return 0f;
                case 1: return 1f;
                case 2: return d;
                case 3: return s;
                case 4: return 1f - d;
                case 5: return sa;
                case 6: return 1f - s;
                case 10: return 1f - sa;
                default: throw new NotSupportedException("mélange " + mode);
            }
        }

/// <summary>Point de la photo (x, y depuis le haut) dont on veut connaître tout ce qui s'y dessine.</summary>
        public static float[] Probe;

        private static void Spy(List<Draw> draws, float x, float y)
        {
            foreach (Draw d in draws)
                for (int t = 0; t < d.Pts.Count; t += 3)
                {
                    P a = d.Pts[t], b = d.Pts[t + 1], c = d.Pts[t + 2];
                    float area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
                    if (MathF.Abs(area) < 1e-6f) continue;
                    float u = ((b.X - x) * (c.Y - y) - (b.Y - y) * (c.X - x)) / area, v = ((c.X - x) * (a.Y - y) - (c.Y - y) * (a.X - x)) / area, w = 1f - u - v;
                    if (u < 0f || v < 0f || w < 0f) continue;
                    float iz = u * a.W + v * b.W + w * c.W;
                    System.Console.WriteLine($"  sonde : {d.Name} | distance {1f / iz:0.00} aire {area:0} rvba {(u * a.R + v * b.R + w * c.R) / iz:0.00} {(u * a.G + v * b.G + w * c.G) / iz:0.00} {(u * a.B + v * b.B + w * c.B) / iz:0.00} {(u * a.A + v * b.A + w * c.A) / iz:0.00}");
                }
        }

                private static void Triangle(Draw d, in P a, in P b, in P c, float[] col, float[] dep, int w, int y0, int y1, int S)
        {
            float area = (b.X - a.X) * (c.Y - a.Y) - (c.X - a.X) * (b.Y - a.Y);
            if (MathF.Abs(area) < 1e-7f) return;
            // Unity : une face avant tourne dans le sens des aiguilles d'une montre à l'écran (aire négative, y vers le haut).
            bool front = area < 0f;
            if ((d.Cull == 1 && front) || (d.Cull == 2 && !front)) return;
            float minY = MathF.Min(a.Y, MathF.Min(b.Y, c.Y)), maxY = MathF.Max(a.Y, MathF.Max(b.Y, c.Y));
            int ya = Math.Max(y0, (int)MathF.Ceiling(MathF.Max(minY, -1e6f) - 0.5f)), yb = Math.Min(y1 - 1, (int)MathF.Floor(MathF.Min(maxY, 1e6f) - 0.5f));
            if (ya > yb) return;
            float inv = 1f / area;
            // coordonnées barycentriques : lb = (x - a.X)*lbx + (y - a.Y)*lby, etc.
            float lbx = (c.Y - a.Y) * inv, lby = -(c.X - a.X) * inv, lcx = -(b.Y - a.Y) * inv, lcy = (b.X - a.X) * inv;
            float wdx = (b.W - a.W) * lbx + (c.W - a.W) * lcx, wdy = (b.W - a.W) * lby + (c.W - a.W) * lcy;
            float udx = 0f, udy = 0f, vdx = 0f, vdy = 0f;
            Texture tex = null;
            int tw = 0, th = 0;
            float maxAniso = 1f;
            if (d.Textured && d.Mat.mainTexture != null && d.Mat.mainTexture.Levels.Count > 0)
            {
                tex = d.Mat.mainTexture;
                tw = tex.width; th = tex.height; maxAniso = tex.anisoLevel;
                udx = (b.U - a.U) * lbx + (c.U - a.U) * lcx; udy = (b.U - a.U) * lby + (c.U - a.U) * lcy;
                vdx = (b.V - a.V) * lbx + (c.V - a.V) * lcx; vdy = (b.V - a.V) * lby + (c.V - a.V) * lcy;
            }
            float bias = 1f - 2e-5f * d.Bias;
            for (int y = ya; y <= yb; y++)
            {
                // étendue du triangle sur cette ligne
                float py = y + 0.5f, x0 = float.MaxValue, x1 = float.MinValue;
                Edge(a, b, py, ref x0, ref x1); Edge(b, c, py, ref x0, ref x1); Edge(c, a, py, ref x0, ref x1);
                if (x0 > x1) continue;
                int xa = Math.Max(0, (int)MathF.Ceiling(MathF.Max(x0, -1e6f) - 0.5f)), xb = Math.Min(w - 1, (int)MathF.Ceiling(MathF.Min(x1, 1e6f) - 0.5f) - 1);
                for (int x = xa; x <= xb; x++)
                {
                    float dx = x + 0.5f - a.X, dy = py - a.Y;
                    float lb = dx * lbx + dy * lby, lc = dx * lcx + dy * lcy;
                    float iw = a.W + (b.W - a.W) * lb + (c.W - a.W) * lc, iz = iw * bias;
                    int i = y * w + x;
                    if (!d.Always && iz < dep[i] * (1f - 1e-7f)) continue;
                    float z = 1f / iw;
                    float r = (a.R + (b.R - a.R) * lb + (c.R - a.R) * lc) * z, g = (a.G + (b.G - a.G) * lb + (c.G - a.G) * lc) * z,
                          bl = (a.B + (b.B - a.B) * lb + (c.B - a.B) * lc) * z, al = (a.A + (b.A - a.A) * lb + (c.A - a.A) * lc) * z;
                    if (tex != null)
                    {
                        float u = (a.U + (b.U - a.U) * lb + (c.U - a.U) * lc) * z, v = (a.V + (b.V - a.V) * lb + (c.V - a.V) * lc) * z;
                        float ux = (udx - u * wdx) * z * S, uy = (udy - u * wdy) * z * S, vx = (vdx - v * wdx) * z * S, vy = (vdy - v * wdy) * z * S;
                        float lx = MathF.Sqrt(ux * ux * tw * tw + vx * vx * th * th), ly = MathF.Sqrt(uy * uy * tw * tw + vy * vy * th * th);
                        float pmax = MathF.Max(MathF.Max(lx, ly), 1e-6f), pmin = MathF.Max(MathF.Min(lx, ly), 1e-6f);
                        int taps = (int)MathF.Min(MathF.Ceiling(MathF.Min(pmax, 64f) / MathF.Max(pmin, 1f)), maxAniso);
                        if (taps < 1) taps = 1;
                        float lod = MathF.Log2(pmax / taps) + tex.mipMapBias;
                        float au = lx > ly ? ux : uy, av = lx > ly ? vx : vy, tr = 0f, tg = 0f, tb = 0f, ta = 0f;
                        for (int k = 0; k < taps; k++)
                        {
                            float o = (k + 0.5f) / taps - 0.5f;
                            Tri(tex, u + au * o, v + av * o, lod, out float r1, out float g1, out float b1, out float a1);
                            tr += r1; tg += g1; tb += b1; ta += a1;
                        }
                        float n = 1f / taps;
                        r *= tr * n; g *= tg * n; bl *= tb * n; al *= ta * n;
                    }
                    if (d.Textured) { r *= al; g *= al; bl *= al; }
                    int o3 = 3 * i;
                    float dr = col[o3], dg = col[o3 + 1], db = col[o3 + 2];
                    col[o3] = Math.Clamp(r * Factor(d.Src, r, dr, al) + dr * Factor(d.Dst, r, dr, al), 0f, 1f);
                    col[o3 + 1] = Math.Clamp(g * Factor(d.Src, g, dg, al) + dg * Factor(d.Dst, g, dg, al), 0f, 1f);
                    col[o3 + 2] = Math.Clamp(bl * Factor(d.Src, bl, db, al) + db * Factor(d.Dst, bl, db, al), 0f, 1f);
                    if (d.ZWrite) dep[i] = iz;
                }
            }
        }

        private static void Edge(in P a, in P b, float y, ref float x0, ref float x1)
        {
            if (a.Y <= y == b.Y <= y) return;
            float x = a.X + (y - a.Y) / (b.Y - a.Y) * (b.X - a.X);
            if (x < x0) x0 = x;
            if (x > x1) x1 = x;
        }
    }
}
