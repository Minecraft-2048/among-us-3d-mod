using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Meubles peints avec leur dessin (voir <see cref="PaintedPrism"/>) et traits noirs (voir <see cref="InkPen"/>).</summary>
    internal sealed partial class WallSystem
    {
        private Material _inkMaterial;
        private bool _inkBroken;

        /// <summary>
        /// Matériau des traits noirs : opaque, faces arrière cachées (les coques retournées ne montrent que leur intérieur).
        /// null si le shader ne sait pas cacher une face : une coque recouvrirait alors tout l'objet.
        /// </summary>
        private Material InkMaterial()
        {
            if (_inkMaterial != null) return _inkMaterial;
            if (_inkBroken || !ModConfig.BlackOutlines.Value) return null;
            try
            {
                Material m = CreateMaterial();
                if (m.HasProperty("_Cull") && m.HasProperty("_ZWrite"))
                {
                    m.name = "AU3D_Encre";
                    m.SetFloat("_Cull", 2f); // Back
                    return _inkMaterial = m;
                }
                U.SafeDestroy(m);
            }
            catch (Exception e) { Safe.Report("Contours noirs", e); }
            _inkBroken = true;
            return null;
        }

        /// <summary>Maillage de traits noirs : jamais recalculé (le noir reste noir sous n'importe quelle lumière).</summary>
        private WallMesh CommitInk(ShapeMesh ink, Collider2D col, int layer, string name)
        {
            Material mat = InkMaterial();
            if (mat == null || ink == null || ink.VertexCount == 0 || ink.Tris.Count == 0) return null;
            _b.Clear();
            for (int i = 0; i < ink.VertexCount; i++) _b.Vertex(ink.X[i], ink.Y[i], -ink.Z[i], 1f, ink.X[i], ink.Y[i]);
            // « haut » = -Z dans le monde : le miroir inverse le sens des triangles, on le rétablit
            for (int t = 0; t + 2 < ink.Tris.Count; t += 3) { _b.Tris.Add(ink.Tris[t]); _b.Tris.Add(ink.Tris[t + 2]); _b.Tris.Add(ink.Tris[t + 1]); }
            WallMesh wm = Commit(_b, col, U.Col(0f, 0f, 0f), layer, false, name, false);
            if (wm == null) return null;
            wm.Static = true;
            Array.Fill(wm.Colors.Data, ColorBuffer.Pack(0, 0, 0, 255));
            wm.Mesh.colors32 = wm.Colors.Flush();
            wm.Go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return wm;
        }

        /// <summary>
        /// Volume d'un meuble peint avec son dessin : machine, caisse, fût, console, forme quelconque. Renvoie faux pour les
        /// meubles modelés autrement (tables, chaises, lits, bouton) ou dont le dessin est inconnu.
        /// </summary>
        /// <param name="fit">ce que montre le dessin : mesuré, ou supposé quand il n'a pas pu l'être</param>
        private bool PaintProp(PropKind kind, in Footprint f, List<float> xs, List<float> ys, in PropHints h, PropMeasure pm, ArtFit fit,
                               ShapeMesh solid, ShapeMesh skin, ShapeMesh ink, out float top)
        {
            top = 0f;
            if (kind != PropKind.Cabinet && kind != PropKind.Crate && kind != PropKind.Drum && kind != PropKind.Generic && kind != PropKind.Console) return false;
            bool round = kind == PropKind.Drum || (f.IsRound && kind == PropKind.Generic);
            var px = new List<float>();
            var py = new List<float>();
            bool measured = pm != null && fit.Ok;
            if (kind == PropKind.Drum || (round && f.HalfWid > 0.9f * f.HalfLen))
            {
                // Rond en vrai, même si le dessin l'aplatit ; de la largeur de son dessin quand on la connaît.
                float r = MathF.Max(f.HalfLen, f.HalfWid) * 0.97f, cx = f.Cx;
                if (measured && pm.Own)
                {
                    r = M.Clamp((fit.R - fit.L) * 0.5f, 0.85f * r, r + 0.15f);
                    cx = M.Clamp((fit.R + fit.L) * 0.5f, f.Cx - 0.12f, f.Cx + 0.12f);
                }
                int N = r > 0.5f ? 36 : 24;
                for (int i = 0; i < N; i++)
                {
                    float a = 2f * MathF.PI * (i + 0.5f) / N;
                    px.Add(cx + r * MathF.Cos(a)); py.Add(f.Cy + r * MathF.Sin(a));
                }
            }
            else if (kind != PropKind.Generic && f.Fill > 0.85f)
            {
                for (int i = 0; i < 4; i++)
                {
                    float u = i == 0 || i == 3 ? -f.HalfLen : f.HalfLen, v = i < 2 ? -f.HalfWid : f.HalfWid;
                    px.Add(f.Cx + u * f.Ux - v * f.Uy); py.Add(f.Cy + u * f.Uy + v * f.Ux);
                }
                if (measured && pm.Own && (MathF.Abs(f.Ux) > 0.995f || MathF.Abs(f.Uy) > 0.995f))
                {
                    // meuble droit : élargi (ou resserré) à la largeur de son dessin, sans dépasser où l'on marche
                    ArtReader.Bounds(px, py, out float x0, out _, out float x1, out _);
                    float w = x1 - x0, l = M.Clamp(fit.L, x0 - 0.14f, x0 + 0.2f * w), r = M.Clamp(fit.R, x1 - 0.2f * w, x1 + 0.14f);
                    for (int i = 0; i < 4; i++) px[i] = l + (px[i] - x0) * (r - l) / w;
                }
            }
            else { px.AddRange(xs); py.AddRange(ys); }

            float height = fit.H;
            if (!measured && kind == PropKind.Cabinet) height = h.ArtHeight >= 0.3f ? h.ArtHeight : 1.25f;
            else if (!measured && kind == PropKind.Console) height = MathF.Max(height, 0.4f);
            height = M.Clamp(height, 0.1f, MathF.Max(0.3f, M.Clamp(ModConfig.WallHeight.Value, 0.3f, 10f) - 0.1f));
            // Console adossée au mur du fond : dessus incliné vers le joueur, comme un vrai pupitre (on voit ses écrans).
            float depth = 0f;
            for (int i = 0; i < py.Count; i++) depth = MathF.Max(depth, py[i] - f.Cy);
            float rise = kind == PropKind.Console && h.WallY > 0.7f && height < 0.75f ? M.Clamp(0.7f * depth, 0.05f, 0.22f) : 0f;

            PaintSpec s = PaintSpec.FromFit(px, py, fit, 0f, height, rise);
            s.Sides = kind == PropKind.Crate ? SideStyle.Wrap : round ? SideStyle.Project : SideStyle.Bands;
            s.Body = pm != null && pm.Front != 0 ? pm.Front : h.BaseColor;
            s.Lid = pm != null && pm.Top != 0 ? pm.Top : s.Body;
            if (pm != null) { s.Left = pm.Left; s.Right = pm.Right; s.Shown = pm.Shown; }
            s.Ink = M.Clamp(0.05f * MathF.Min(2f * f.HalfWid, height), 0.012f, InkPen.Width);
            if (!PaintedPrism.Build(s, solid, skin, ink)) return false;
            top = height;
            return true;
        }
    }
}
