using System;
using System.Collections.Generic;
using UnityEngine;

namespace AmongUs3D
{
    /// <summary>
    /// Pilote des essais (réglage OutilsDeTest seulement) : le mod lit BepInEx/AmongUs3D-commandes.txt (effacé une fois lu)
    /// et exécute ses lignes une à une, sans souris ni clavier. L'essai tourne ainsi dans sa fenêtre, derrière les autres,
    /// pendant que le joueur se sert du PC. Chaque commande est notée « PILOTE|commande|résultat » dans le journal.
    /// Commandes : muet ; entrainement &lt;carte&gt; (depuis le menu principal : skeld, mira, polus, airship, fungle) ;
    /// attendre_carte ; attendre &lt;secondes&gt; ; vue &lt;x&gt; &lt;y&gt; &lt;lacet&gt; &lt;tangage&gt; [1p|3p] [zoom] ;
    /// photo &lt;nom&gt; ; fin ; quitter ; et celles du fichier AmongUs3D-test.txt (tp, salles, dessins, maillages, sol png...).
    /// </summary>
    internal sealed partial class View3D
    {
        private readonly Queue<string> _pilot = new Queue<string>();
        private float _pilotLookAt, _pilotNextAt, _pilotDeadline;
        private string _pilotWait; // commande qui attend : « entrainement » (menu prêt) ou « attendre_carte »
        private int _pilotMap = -1;

        private static readonly string[] PilotMaps = { "skeld", "mira", "polus", "dleks", "airship", "fungle" };

        private void PilotTick()
        {
            float now = Time.unscaledTime;
            if (now >= _pilotLookAt)
            {
                _pilotLookAt = now + 0.3f;
                ReadPilotFile();
            }
            if (now < _pilotNextAt) return;
            if (_pilotWait != null)
            {
                if (PilotWaitDone())
                {
                    PilotNote(_pilotWait, "ok");
                    _pilotWait = null;
                }
                else if (now > _pilotDeadline)
                {
                    PilotNote(_pilotWait, "temps dépassé");
                    _pilotWait = null;
                }
                else
                {
                    _pilotNextAt = now + 0.5f;
                    return;
                }
            }
            if (_pilot.Count == 0) return;
            string line = _pilot.Dequeue();
            try { RunPilotLine(line, now); }
            catch (Exception e) { PilotNote(line, "erreur : " + e.Message); }
        }

        private void ReadPilotFile()
        {
            string file = System.IO.Path.Combine(BepInEx.Paths.BepInExRootPath, "AmongUs3D-commandes.txt");
            if (!System.IO.File.Exists(file)) return;
            string[] lines;
            try
            {
                lines = System.IO.File.ReadAllLines(file);
                System.IO.File.Delete(file);
            }
            catch { return; } // fichier en cours d'écriture : relu au tour suivant
            int n = 0;
            foreach (string l in lines)
            {
                string t = l.Trim();
                if (t.Length == 0 || t.StartsWith("#", StringComparison.Ordinal)) continue;
                _pilot.Enqueue(t);
                n++;
            }
            Application.runInBackground = true; // l'essai continue quand la fenêtre n'est pas au premier plan
            PilotNote("fichier", n + " commandes");
        }

        private void RunPilotLine(string line, float now)
        {
            string[] w = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            const System.Globalization.NumberStyles F = System.Globalization.NumberStyles.Float;
            switch (w[0])
            {
                case "muet":
                    AudioListener.volume = 0f;
                    PilotNote(line, "ok");
                    return;
                case "attendre":
                    _pilotNextAt = now + (w.Length > 1 && float.TryParse(w[1], F, inv, out float s) ? M.Clamp(s, 0f, 120f) : 1f);
                    return;
                case "entrainement":
                    _pilotMap = w.Length > 1 ? Array.IndexOf(PilotMaps, w[1].ToLowerInvariant()) : -1;
                    if (_pilotMap < 0) { PilotNote(line, "carte inconnue"); return; }
                    _pilotWait = "entrainement";
                    _pilotDeadline = now + 120f;
                    return;
                case "attendre_carte":
                    _pilotWait = "attendre_carte";
                    _pilotDeadline = now + 120f;
                    return;
                case "vue":
                {
                    if (w.Length < 5 || !float.TryParse(w[1], F, inv, out float x) || !float.TryParse(w[2], F, inv, out float y)
                        || !float.TryParse(w[3], F, inv, out float yaw) || !float.TryParse(w[4], F, inv, out float pitch))
                    {
                        PilotNote(line, "mal écrite");
                        return;
                    }
                    if (!Game.TeleportInFreeplay(x, y)) { PilotNote(line, "refusé hors de l'Entraînement"); return; }
                    _third = w.Length > 5 && w[5] == "3p";
                    if (_third && w.Length > 6 && float.TryParse(w[6], F, inv, out float z)) _zoom = M.Clamp(z, ZoomMin, ZoomMax);
                    _controls.Yaw = yaw;
                    _controls.Pitch = pitch;
                    PilotNote(line, "ok");
                    return;
                }
                case "photo":
                {
                    // vue 3D rendue directement dans une image 1600 x 900 et écrite d'un coup (sans l'interface du jeu)
                    string dir = CaptureFolder();
                    System.IO.Directory.CreateDirectory(dir);
                    string name = w.Length > 1 ? string.Concat(w[1].Split(System.IO.Path.GetInvalidFileNameChars())) : "photo";
                    string file = System.IO.Path.Combine(dir, name + ".jpg");
                    if (System.IO.File.Exists(file)) System.IO.File.Delete(file);
                    if (_active && _rig != null && _rig.SaveViewPhoto(file, 1600, 900)) PilotNote(line, "ok " + file);
                    else PilotNote(line, "refusé : vue 3D inactive");
                    return;
                }
                case "fin":
                    PilotNote(line, "ok");
                    return;
                case "quitter":
                    PilotNote(line, "ok");
                    Application.Quit();
                    return;
                default:
                    RunTestLine(line);
                    PilotNote(line, "fait");
                    return;
            }
        }

        private bool PilotWaitDone()
        {
            switch (_pilotWait)
            {
                case "entrainement":
                    // Depuis le menu principal, comme le bouton du jeu (une fois les menus chargés).
                    return Game.StartFreeplay(_pilotMap);
                case "attendre_carte":
                    return _active && _mapPtr != IntPtr.Zero && Game.InFreeplay;
                default:
                    return true;
            }
        }

        private static void PilotNote(string command, string result) =>
            AmongUs3DPlugin.Logger.LogInfo("PILOTE|" + command + "|" + result);
    }
}
