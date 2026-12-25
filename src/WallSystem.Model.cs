using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>Ce que le décor habituel apprend à la carte modélisée : vraies collisions, portes ; et sa mise en veille.</summary>
    internal sealed partial class WallSystem
    {
        private bool _rendered = true;

        /// <summary>
        /// Montre ou cache le décor habituel (remplacé par la carte modélisée). Ses murs continuent d'arrêter la caméra et la vue.
        /// </summary>
        public void SetRendered(bool on)
        {
            if (on == _rendered) return;
            _rendered = on;
            _lightDirty = true;
            foreach (WallMesh m in _meshes)
            {
                try { m.Go.SetActive(on && m.Visible); } catch { /* objet détruit */ }
                if (on) m.UvFresh = false;
            }
            if (_lightGo != null) _lightGo.SetActive(on);
        }

        /// <summary>
        /// Collisions sur lesquelles le joueur bute vraiment (hors portes) : tous leurs bords, et la boîte des petits obstacles (meubles).
        /// </summary>
        public void PhysicalShapes(MonoBehaviour mapRoot, List<WallSeg> edges, List<ModelMap.Box> obstacles)
        {
            int visionMask = ResolveMask(ModConfig.WallLayers.Value, Game.ShadowMask, "Shadow");
            int mask = ResolveMask(ModConfig.ObstacleLayers.Value, Game.PhysicalMask, "Ship,ShortObjects") & ~visionMask;
            var colliders = new List<Collider2D>();
            foreach (Collider2D c in mapRoot.GetComponentsInChildren<Collider2D>(true))
                if (c != null && (mask & (1 << c.gameObject.layer)) != 0) colliders.Add(c);
            var polys = new List<Poly>();
            foreach (Collider2D c in colliders)
            {
                try
                {
                    if (c.isTrigger || !c.enabled || !c.gameObject.activeInHierarchy || Game.IsDoor(c)) continue;
                    polys.Clear();
                    Extract(c, polys);
                }
                catch (Exception e) { Safe.Report("Collision de la carte", e); continue; }
                foreach (Poly p in polys)
                {
                    int n = p.X.Length;
                    if (n < 2) continue;
                    bool loop = p.Closed || IsLoop(p);
                    for (int i = 0; i < (p.Closed ? n : n - 1); i++)
                        edges.Add(new WallSeg { ax = p.X[i], ay = p.Y[i], bx = p.X[(i + 1) % n], by = p.Y[(i + 1) % n] });
                    if (!loop) continue;
                    Bounds2(p, out float x0, out float y0, out float x1, out float y1);
                    if (MathF.Max(x1 - x0, y1 - y0) < 5f) obstacles.Add(new ModelMap.Box { X0 = x0, Y0 = y0, X1 = x1, Y1 = y1 });
                }
            }
        }

        /// <summary>Portes de la carte : leur collision et la ligne au sol qu'elles barrent.</summary>
        public void CollectDoors(MonoBehaviour mapRoot, List<DoorInfo> into)
        {
            var polys = new List<Poly>();
            SomeKindaDoor[] doors;
            try { doors = mapRoot.GetComponentsInChildren<SomeKindaDoor>(true); }
            catch (Exception e) { Safe.Report("Portes de la carte", e); return; }
            foreach (SomeKindaDoor door in doors)
            {
                if (door == null) continue;
                Collider2D box = Game.DoorCollider(door, out _);
                if (box == null) continue;
                polys.Clear();
                try { Extract(box, polys); } catch (Exception e) { Safe.Report("Collision d'une porte", e); continue; }
                if (polys.Count == 0) continue;
                Bounds2(polys[0], out float x0, out float y0, out float x1, out float y1);
                float cx = (x0 + x1) * 0.5f, cy = (y0 + y1) * 0.5f;
                if (x1 - x0 >= y1 - y0) into.Add(new DoorInfo { Col = box, X0 = x0, Y0 = cy, X1 = x1, Y1 = cy });
                else into.Add(new DoorInfo { Col = box, X0 = cx, Y0 = y0, X1 = cx, Y1 = y1 });
            }
        }
    }
}
