using System;

namespace AmongUs3D
{
    /// <summary>
    /// Décide, image par image, quand le décor 3D se construit et quand il s'affiche. Une carte qui vient d'apparaître finit
    /// d'abord de s'installer (portes, dessins) ; son décor se construit ensuite aussitôt, même derrière l'écran de chargement ou
    /// l'intro, pour que la partie commence sans attente. Les murs et la carte modélisée se font sur deux images différentes :
    /// le jeu garde la main entre les deux. Aucun type Unity : testable hors du jeu.
    /// </summary>
    internal sealed class MapSchedule
    {
        public enum Step { None, Walls, Model }

        public const int SettleFrames = 5;
        private IntPtr _seen;
        private int _frames;
        private bool _covered, _retried;

        /// <param name="map">carte où se trouve le joueur (zéro : aucune)</param>
        /// <param name="built">carte dont le décor est construit</param>
        /// <param name="wanted">la vue 3D est demandée</param>
        /// <param name="covered">un écran plein du jeu (intro, réunion...) prend la place de la 3D</param>
        /// <param name="modelMissing">la carte modélisée est demandée et pas encore préparée</param>
        /// <param name="blankPhoto">la photo des dessins n'a rien vu : à refaire une fois, quand plus aucun écran n'est devant</param>
        /// <param name="show">la vue 3D peut s'afficher</param>
        /// <returns>ce qu'il faut préparer pendant cette image</returns>
        public Step Next(IntPtr map, IntPtr built, bool wanted, bool covered, bool modelMissing, bool blankPhoto, out bool show)
        {
            if (map != _seen) { _seen = map; _frames = 0; _covered = _retried = false; }
            else if (_frames < SettleFrames) _frames++;
            show = false;
            if (!wanted || map == IntPtr.Zero) return Step.None;
            if (map != built) return _frames < SettleFrames ? Step.None : Step.Walls;
            if (covered) _covered = true;
            else if (blankPhoto && _covered && !_retried)
            {
                _retried = true;
                return Step.Walls;
            }
            show = !covered;
            return modelMissing ? Step.Model : Step.None;
        }
    }
}
