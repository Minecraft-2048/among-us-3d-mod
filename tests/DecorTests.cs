using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AmongUs3D;

/// <summary>Tests du décor : lecture des dessins, volumes peints, plan des salles, sol propre, lumière, carte modélisée.</summary>
internal static class DecorTests
{
    private const uint Floor = 0x9AA0A6, Joint = 0x6B7076, Black = 0x0C0D10, Front = 0xB5793C, Side = 0x8A5A2A, Top = 0xE0B070;
    private static Action<bool, string> _check;

    public static void Run(Action<bool, string> check)
    {
        _check = check;
        Reader();
        Masks();
        Prisms();
        Grid();
        Rooms();
        Clean();
        Light();
        Modeled();
        Lintels();
        Schedule();
        BlankPhotos();
    }

    // ------------------------------------------------------------------ moment où le décor se construit

    /// <summary>Rejoue une partie image par image et note, dans l'ordre, ce qui est construit et ce qui est affiché.</summary>
    private sealed class Replay
    {
        public const int Lobby = 1, Ship = 2;
        public readonly List<string> Log = new List<string>();
        public bool Blank;       // la photo prise maintenant ne verrait rien
        public int Built;
        private readonly MapSchedule _s = new MapSchedule();
        private bool _model, _blankPhoto;

        public string Frames(int n, int map, bool covered = false, bool wanted = true)
        {
            Log.Clear();
            for (int i = 0; i < n; i++)
            {
                MapSchedule.Step step = _s.Next((IntPtr)map, (IntPtr)Built, wanted, covered, map != Lobby && !_model, _blankPhoto, out bool show);
                string did = show ? "3D" : "2D";
                if (step == MapSchedule.Step.Walls) { Built = map; _model = false; _blankPhoto = Blank; did = "murs"; }
                else if (step == MapSchedule.Step.Model) { _model = true; did = "carte+" + did; }
                if (Log.Count == 0 || Log[Log.Count - 1] != did) Log.Add(did);
            }
            return string.Join(" ", Log);
        }
    }

    private static void Schedule()
    {
        void Is(string got, string want, string what) => _check(got == want, $"{what} (« {got} » au lieu de « {want} »)");

        var g = new Replay();
        Is(g.Frames(20, Replay.Lobby), "2D murs 3D", "salon : construit, puis affiché");
        Is(g.Frames(3, 0), "2D", "plus de carte : rien");
        Is(g.Frames(MapSchedule.SettleFrames, Replay.Ship), "2D", "la carte finit de s'installer");
        Is(g.Frames(20, Replay.Ship), "murs carte+3D 3D", "chargement : murs, puis carte modélisée à l'image suivante");
        Is(g.Frames(200, Replay.Ship, covered: true), "2D", "intro : rien à préparer");
        Is(g.Frames(50, Replay.Ship), "3D", "la partie commence sans attente");
        Is(g.Frames(50, Replay.Ship, covered: true), "2D", "réunion : rien n'est refait");
        Is(g.Frames(50, Replay.Ship), "3D", "après la réunion : 3D tout de suite");

        g = new Replay();
        Is(g.Frames(200, Replay.Ship, covered: true), "2D murs carte+2D 2D", "intro déjà affichée : tout se prépare derrière elle");
        Is(g.Frames(5, Replay.Ship), "3D", "et la partie commence sans attente");

        g = new Replay();
        Is(g.Frames(50, Replay.Ship, wanted: false), "2D", "3D éteinte : rien n'est construit");
        Is(g.Frames(5, Replay.Ship), "murs carte+3D 3D", "3D allumée en pleine partie");
        g.Built = 0;
        Is(g.Frames(5, Replay.Ship), "murs carte+3D 3D", "caméra du jeu remplacée : tout est refait");

        g = new Replay { Blank = true };
        Is(g.Frames(20, Replay.Ship), "2D murs carte+3D 3D", "photo vide pendant le chargement : formes par défaut");
        g.Frames(100, Replay.Ship, covered: true);
        g.Blank = false;
        Is(g.Frames(20, Replay.Ship), "murs carte+3D 3D", "photo refaite une fois l'intro finie");
        g.Frames(20, Replay.Ship, covered: true);
        Is(g.Frames(20, Replay.Ship), "3D", "puis plus jamais");

        g = new Replay { Blank = true };
        g.Frames(20, Replay.Ship);
        g.Frames(20, Replay.Ship, covered: true);
        g.Frames(20, Replay.Ship);
        g.Frames(20, Replay.Ship, covered: true);
        Is(g.Frames(20, Replay.Ship), "3D", "photo toujours vide : un seul nouvel essai");
    }

    private static void BlankPhotos()
    {
        _check(Paint(0f, 0f, 8f, 40f, (x, y) => 0x000000).Blank, "photo noire : vide");
        _check(Paint(0f, 0f, 8f, 40f, (x, y) => ((int)(x * 40f) + (int)(y * 40f)) % 2 == 0 ? 0x101214u : 0x121416u).Blank, "photo presque unie : vide");
        _check(!Paint(0f, 0f, 8f, 40f, (x, y) => x > 3f && x < 5f && y > 3f && y < 4f ? Floor : 0x000000u).Blank, "petite salle au milieu du vide : pas vide");
        _check(!Paint(0f, 0f, 8f, 40f, (x, y) => x % 1f < 0.08f || y % 1f < 0.08f ? Joint : Floor).Blank, "sol carrelé : pas vide");
    }

    // ------------------------------------------------------------------ dessus des portes (vue de derrière)

    private static void Lintels()
    {
        // porte de (0,0) à (2,0), ouverte jusqu'à 1,3, dessus épais de 0,3 ; le personnage est au nord, la caméra derrière lui au sud
        float T(float ax, float ay, float bx, float by, float zb) => M.EnterLintel(ax, ay, 0.55f, bx, by, zb, 0f, 0f, 2f, 0f, 0.15f, 1.3f);
        _check(T(1f, 1f, 1f, -1f, 1.2f) == 1f, "porte : la caméra passe dessous");
        float t = T(1f, 1f, 1f, -1f, 2.05f); // à la porte (t = 0,5) elle serait déjà à la hauteur 1,3
        _check(MathF.Abs(t - 0.5f) < 1e-3f, "porte : trop haute, la caméra s'arrête sous le dessus de la porte");
        t = T(1f, 1f, 1f, -1f, 4f);
        _check(MathF.Abs(t - 0.425f) < 1e-3f, "porte : encore plus haute, elle s'arrête devant");
        t = T(1f, 1f, 1f, 0.1f, 2.05f);
        _check(t < 1f && 1f - 0.9f * t >= 0.149f, "porte : la caméra ne finit pas dans l'épaisseur du dessus");
        _check(T(3f, 1f, 3f, -1f, 2.05f) == 1f, "porte : à côté, rien ne l'arrête");
        _check(T(0f, 1f, 2f, 1f, 2.05f) == 1f, "porte : en longeant le mur, rien ne l'arrête");
        t = T(0.2f, 0.1f, 1.8f, 0.1f, 2.05f);
        _check(MathF.Abs(t - 0.5f) < 1e-3f, "porte : trajet dans l'épaisseur, arrêté à la bonne hauteur");
        _check(M.EnterLintel(1f, 1f, 0.55f, 1f, -1f, 2f, 1f, 1f, 1f, 1f, 0.15f, 1.3f) == 1f, "porte de largeur nulle ignorée");

        ModelMap map = Load();
        ModelMap.Passage p = map.Passages[0];
        float mx = 0.5f * (p.X0 + p.X1), my = 0.5f * (p.Y0 + p.Y1), dx = p.X1 - p.X0, dy = p.Y1 - p.Y0, l = MathF.Sqrt(dx * dx + dy * dy), nx = -dy / l, ny = dx / l;
        _check(map.UnderDoors(mx + nx, my + ny, 0.55f, mx - nx, my - ny, 1f, 0.13f) == 1f, "carte modélisée : la caméra passe sous la porte");
        t = map.UnderDoors(mx + nx, my + ny, 0.55f, mx - nx, my - ny, 2.4f, 0.13f);
        _check(t < 0.5f && t > 0.3f, "carte modélisée : trop haute, elle reste devant la porte");
        ModelMap.Room r = map.Rooms[p.A];
        t = map.UnderCeilings(mx - 1e-3f * nx, my - 1e-3f * ny, 0.55f, mx - 1e-3f * nx, my - 1e-3f * ny, r.Height + 1f, 0.13f);
        _check(t < 1f && 0.55f + (r.Height + 0.45f) * t < MathF.Max(r.Height, map.Rooms[p.B].Height) - 0.12f, "carte modélisée : la caméra reste sous le plafond");
    }

    // ------------------------------------------------------------------ petites images

    /// <summary>Image de la carte où chaque pixel est donné par une fonction de sa position.</summary>
    private static MapPhoto Paint(float x0, float y0, float side, float ppu, Func<float, float, uint> color)
    {
        int n = (int)(side * ppu);
        var rgb = new byte[3 * n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            uint c = color(x0 + (i + 0.5f) / ppu, y0 + (j + 0.5f) / ppu);
            int k = 3 * (j * n + i);
            rgb[k] = (byte)(c >> 16); rgb[k + 1] = (byte)(c >> 8); rgb[k + 2] = (byte)c;
        }
        return new MapPhoto(x0, y0, ppu, n, n, rgb);
    }

    private static uint Tiles(float x, float y)
    {
        float u = x - MathF.Floor(x), v = y - MathF.Floor(y);
        return u < 0.06f || v < 0.06f ? Joint : ((int)MathF.Floor(x) + (int)MathF.Floor(y)) % 2 == 0 ? Floor : 0xA4AAB0u;
    }

    private static bool In(float x, float y, float x0, float y0, float x1, float y1) => x >= x0 && x < x1 && y >= y0 && y < y1;

    /// <summary>Caisse droite : emprise (x0, y0)-(x1, y1), haute de h, dessinée à la façon du jeu (face avant, puis dessus).</summary>
    private static uint Box(float x, float y, float x0, float y0, float x1, float y1, float h, uint under)
    {
        const float line = 0.03f;
        if (!In(x, y, x0, y0, x1, y1 + h)) return under;
        if (!In(x, y, x0 + line, y0 + line, x1 - line, y1 + h - line) || MathF.Abs(y - y0 - h) < 0.5f * line) return Black;
        return y < y0 + h ? Front : Top;
    }

    private static (List<float> X, List<float> Y) Rect(float x0, float y0, float x1, float y1) =>
        (new List<float> { x0, x1, x1, x0 }, new List<float> { y0, y0, y1, y1 });

    // ------------------------------------------------------------------ lecture des dessins

    private static void Reader()
    {
        MapPhoto without = Paint(-1f, -1f, 3f, 60f, Tiles), with = Paint(-1f, -1f, 3f, 60f, (x, y) => Box(x, y, 0f, 0f, 1f, 0.5f, 0.7f, Tiles(x, y)));
        (List<float> xs, List<float> ys) = Rect(0f, 0f, 1f, 0.5f);
        ArtFit f = ArtReader.Fit(with, without, xs, ys, true);
        _check(f.Ok && f.Line && Near(f.L, 0f) && Near(f.R, 1f) && Near(f.B, 0f) && Near(f.T, 1.2f), "dessin : bords d'un meuble retrouvés");
        _check(Near(f.H, 0.7f), "dessin : hauteur lue sur le trait entre la face avant et le dessus");
        _check(!ArtReader.Fit(without, without, xs, ys, true).Ok, "dessin : rien à mesurer là où rien n'est dessiné");

        uint dark = 0x6C7074; // le sol, assombri de 30 %
        _check(!ArtReader.Covered(dark, Floor) && ArtReader.Covered(Front, Floor) && ArtReader.Covered(Black, Floor), "dessin : une ombre au sol n'est pas le meuble");

        List<ColorBand> bands = ArtReader.Bands(with, 0.2f, 0.8f, 0.05f, 1.15f);
        _check(bands.Count >= 2 && bands[0].A == 0f && bands[bands.Count - 1].B == 1f && MapPhoto.Distance(bands[0].Rgb, Front) < 12
               && MapPhoto.Distance(bands[bands.Count - 1].Rgb, Top) < 12, "dessin : bandes de couleur, de bas en haut");
        bool joined = true;
        for (int i = 1; i < bands.Count; i++) joined &= bands[i].A == bands[i - 1].B;
        _check(joined, "dessin : les bandes se touchent");
        _check(MapPhoto.Distance(ArtReader.Dominant(with, 0.1f, 0.05f, 0.9f, 0.65f, without), Front) < 8, "dessin : couleur dominante de la face avant");

        // un meuble peint dans l'image même de la pièce : retrouvé par ses traits
        ArtFit painted = ArtReader.FitPainted(with, xs, ys, 0.9f);
        _check(painted.Ok && Near(painted.H, 0.7f, 0.06f), "dessin : hauteur d'un meuble peint dans l'image de la pièce");
        _check(!ArtReader.FitPainted(without, xs, ys, 0.9f).Ok, "dessin : pas de meuble inventé sur un sol nu");
    }

    private static bool Near(float a, float b, float eps = 0.04f) => MathF.Abs(a - b) <= eps;

    private static void Masks()
    {
        // la moitié droite de la caisse a la couleur du sol : entourée par son trait, elle en fait quand même partie
        MapPhoto without = Paint(-1f, -1f, 3f, 60f, (_, _) => Floor);
        MapPhoto with = Paint(-1f, -1f, 3f, 60f, (x, y) =>
        {
            uint c = Box(x, y, 0f, 0f, 1f, 0.5f, 0.7f, Floor);
            return c != Black && x > 0.5f ? Floor : c;
        });
        var mask = new ArtMask(with, without);
        _check(mask.At(0.25f, 0.3f) && mask.At(0.75f, 0.3f) && !mask.At(-0.3f, 0.3f) && !mask.At(0.5f, 1.4f) && !mask.At(50f, 0f), "masque : le dessin et rien que le dessin");
        _check(mask.Share(0f, 0f, 1f, 0f, 0f, 0.7f, 1f, 0.7f) > 0.95f && mask.Share(-1f, 0f, 0f, 0f, -1f, 0.7f, 0f, 0.7f) < 0.1f, "masque : part d'une face vraiment dessinée");
        _check(ArtReader.Bands(with, -0.6f, -0.2f, 0f, 0.7f, shown: mask).Count == 0, "masque : aucune couleur prise sur le sol");
    }

    // ------------------------------------------------------------------ volumes peints

    private static PaintSpec Crate(SideStyle sides, float turn, float h)
    {
        var s = new PaintSpec { Sides = sides, Body = Front, Lid = Top };
        float c = MathF.Cos(turn), n = MathF.Sin(turn);
        foreach ((float u, float v) in new[] { (-0.6f, -0.45f), (0.6f, -0.45f), (0.6f, 0.45f), (-0.6f, 0.45f) })
        {
            float x = u * c - v * n, y = u * n + v * c;
            s.Add(x, y, h, x, y, x, y + h);
        }
        return s;
    }

    /// <summary>Points du dessin utilisés par les faces tournées vers (nx, ny).</summary>
    private static List<(float X, float Y)> ArtOf(ShapeMesh skin, float nx, float ny)
    {
        var list = new List<(float, float)>();
        for (int i = 0; i < skin.VertexCount; i++)
            if (skin.Nz[i] < 0.5f && skin.Nx[i] * nx + skin.Ny[i] * ny > 0.9f) list.Add((skin.ArtX[i], skin.ArtY[i]));
        return list;
    }

    private static void Prisms()
    {
        foreach (SideStyle style in new[] { SideStyle.Bands, SideStyle.Wrap, SideStyle.Project })
        {
            ShapeMesh solid = new ShapeMesh(), skin = new ShapeMesh(), ink = new ShapeMesh();
            bool ok = PaintedPrism.Build(Crate(style, 0f, 0.6f), solid, skin, ink);
            _check(ok && MathTests.ValidMesh(solid) && MathTests.ValidMesh(skin) && MathTests.ValidMesh(ink), $"volume peint ({style}) : maillages valides");
            _check(MathTests.FacesOutward(solid) && MathTests.FacesOutward(skin), $"volume peint ({style}) : faces vers l'extérieur");
            _check(skin.ArtX.Count == skin.VertexCount && skin.ArtY.Count == skin.VertexCount, $"volume peint ({style}) : chaque point a sa place dans le dessin");
            float top = 0f;
            for (int i = 0; i < solid.VertexCount; i++) top = MathF.Max(top, solid.Z[i]);
            _check(MathF.Abs(top - 0.6f) < 1e-4f, $"volume peint ({style}) : hauteur respectée");
        }

        // caisse droite : la face avant montre le bas du dessin, le côté est son miroir (jamais le sol)
        ShapeMesh s0 = new ShapeMesh(), k0 = new ShapeMesh();
        PaintedPrism.Build(Crate(SideStyle.Wrap, 0f, 0.6f), s0, k0, null);
        List<(float X, float Y)> front = ArtOf(k0, 0f, -1f), east = ArtOf(k0, 1f, 0f);
        _check(front.Count > 0 && front.All(p => p.X > -0.6f && p.X < 0.6f && p.Y > -0.45f && p.Y < 0.15f), "volume peint : la face avant montre sa face dessinée");
        _check(east.Count > 0 && east.All(p => p.X > -0.6f && p.X < 0.6f && p.Y > -0.45f && p.Y < 0.15f), "volume peint : les côtés reprennent la face avant");

        // caisse de biais dont le dessin oublie le flanc sud-ouest : ce flanc reprend la face avant, pas le sol
        const float turn = 28f * MathF.PI / 180f;
        PaintSpec spec = Crate(SideStyle.Wrap, turn, 0.6f);
        float wx = -MathF.Cos(turn), wy = -MathF.Sin(turn);
        bool Lit(float x, float y, int i, int j)
        {
            float t = (x - spec.X[i]) / (spec.X[j] - spec.X[i]), low = spec.Y[i] + (spec.Y[j] - spec.Y[i]) * t;
            return t >= 0f && t <= 1f && y >= low && y <= low + 0.6f;
        }
        bool TopAt(float x, float y)
        {
            float u = x * MathF.Cos(turn) + (y - 0.6f) * MathF.Sin(turn), v = -x * MathF.Sin(turn) + (y - 0.6f) * MathF.Cos(turn);
            return MathF.Abs(u) < 0.6f && MathF.Abs(v) < 0.45f;
        }
        MapPhoto without = Paint(-2f, -2f, 4f, 60f, (_, _) => Floor);
        MapPhoto with = Paint(-2f, -2f, 4f, 60f, (x, y) => TopAt(x, y) ? Top : Lit(x, y, 0, 1) ? Front : Floor);
        var mask = new ArtMask(with, without);
        ShapeMesh s1 = new ShapeMesh(), k1 = new ShapeMesh(), s2 = new ShapeMesh(), k2 = new ShapeMesh();
        PaintedPrism.Build(Crate(SideStyle.Wrap, turn, 0.6f), s1, k1, null);
        spec.Shown = mask;
        PaintedPrism.Build(spec, s2, k2, null);
        int floorBefore = ArtOf(k1, wx, wy).Count(p => with.At(p.X, p.Y) == Floor), floorAfter = ArtOf(k2, wx, wy).Count(p => with.At(p.X, p.Y) == Floor);
        _check(floorBefore > 0 && floorAfter == 0 && ArtOf(k2, wx, wy).Count > 0, "volume peint : une face absente du dessin ne montre pas le sol");
    }

    // ------------------------------------------------------------------ plan

    private static void Wall(List<WallSeg> segs, params float[] p)
    {
        for (int i = 0; i + 3 < p.Length; i += 2) segs.Add(new WallSeg { ax = p[i], ay = p[i + 1], bx = p[i + 2], by = p[i + 3] });
    }

    /// <summary>Deux pièces de 8 x 8 reliées par un couloir de 6 x 1,6.</summary>
    private static List<WallSeg> TwoRooms()
    {
        var segs = new List<WallSeg>();
        Wall(segs, 8f, 3.2f, 8f, 0f, 0f, 0f, 0f, 8f, 8f, 8f, 8f, 4.8f, 14f, 4.8f, 14f, 8f, 22f, 8f, 22f, 0f, 14f, 0f, 14f, 3.2f, 8f, 3.2f);
        return segs;
    }

    private static void Grid()
    {
        WalkGrid g = WalkGrid.Build(TwoRooms(), 0.1f, 2f);
        _check(g.IsOpen(4f, 4f) && g.IsOpen(18f, 4f) && g.IsOpen(11f, 4f), "plan : on marche dans les salles et le couloir");
        _check(!g.IsOpen(11f, 1f) && !g.IsOpen(-0.15f, 4f) && !g.IsOpen(500f, 0f) && g.HeightAt(11f, 1f) == 2f, "plan : pas dans les murs ni dehors");
        _check(MathF.Abs(g.ToWall(4f, 4f) - 4f) < 0.15f && MathF.Abs(g.ToWall(11f, 4f) - 0.8f) < 0.15f, "plan : distance au mur");

        (List<float> xs, List<float> ys) = Rect(3f, 3f, 5f, 5f);
        g.AddObstacle(xs, ys, 0.8f);
        _check(g.InRoom(4f, 4f) && g.HeightAt(4f, 4f) == 0.8f && g.ToObstacle(2.5f, 4f) < 0.6f && g.ToWall(2.5f, 4f) > 2.3f, "plan : un meuble n'est pas un mur");
        _check(!g.Clear(1f, 4f, 0.4f, 7f, 4f, 0.4f) && g.Clear(1f, 4f, 1.2f, 7f, 4f, 1.2f) && !g.Clear(4f, 1f, 1.9f, 11f, 1f, 1.9f),
               "plan : un meuble arrête un rayon bas, un mur arrête tout");

        // niche derrière une barrière basse : visible de la salle, donc pas un mur
        var physical = new List<WallSeg>();
        Wall(physical, 0f, 0f, 6f, 0f, 6f, 4f, 0f, 4f, 0f, 0f);
        var tall = new List<WallSeg>();
        Wall(tall, 0f, 0f, 6f, 0f, 6f, 4f, 4f, 4f, 4f, 5f, 2f, 5f, 2f, 4f, 0f, 4f, 0f, 0f);
        Wall(physical, 20f, 20f, 21f, 20f, 21f, 21f, 20f, 21f, 20f, 20f); // un autre endroit, pour que la niche soit dans le plan
        WalkGrid niche = WalkGrid.Build(physical, 0.1f, 2f);
        _check(niche.HeightAt(3f, 4.5f) == 2f, "plan : une niche où l'on ne marche pas est d'abord un mur");
        niche.FillPockets(tall, 2.5f, 0.25f);
        _check(niche.HeightAt(3f, 4.5f) == 0.25f && niche.HeightAt(1f, 4.5f) == 2f && !niche.IsOpen(3f, 4.5f), "plan : la niche s'ouvre, pas ce qui est derrière le mur");
    }

    private static void Rooms()
    {
        List<WallSeg> walls = TwoRooms();
        WalkGrid g = WalkGrid.Build(walls, 0.1f, 2f);
        int[] room = g.Rooms(2.4f, walls, out int count);
        int At(float x, float y) => room[g.Row(y) * g.W + g.Col(x)];
        _check(count == 3 && At(4f, 4f) >= 0 && At(18f, 4f) >= 0 && At(11f, 4f) >= 0, "salles : deux pièces et un couloir");
        _check(At(4f, 4f) != At(18f, 4f) && At(4f, 4f) != At(11f, 4f) && At(18f, 4f) != At(11f, 4f), "salles : chacune la sienne");
        _check(At(0.3f, 0.3f) == At(4f, 4f) && At(21.7f, 7.7f) == At(18f, 4f) && At(11f, 1f) == -1, "salles : une pièce va jusque dans ses coins, un mur n'est à personne");

        // une porte coupe une grande pièce en deux
        var door = new List<WallSeg>();
        Wall(door, 0f, 0f, 12f, 0f, 12f, 6f, 0f, 6f, 0f, 0f);
        WalkGrid one = WalkGrid.Build(door, 0.1f, 2f);
        one.Rooms(2.4f, door, out int whole);
        Wall(door, 6f, 0f, 6f, 6f);
        one.Rooms(2.4f, door, out int halves);
        _check(whole == 1 && halves == 2, "salles : une porte fermée sépare deux salles");
    }

    // ------------------------------------------------------------------ sol propre

    private static void Clean()
    {
        var segs = new List<WallSeg>();
        Wall(segs, 0f, 0f, 14f, 0f, 14f, 10f, 0f, 10f, 0f, 0f);
        WalkGrid g = WalkGrid.Build(segs, 0.1f, 2f);
        (List<float> xs, List<float> ys) = Rect(5.3f, 4.2f, 6.9f, 5.1f);
        g.AddObstacle(xs, ys, 0.6f);
        const float h = 0.6f;
        // une caisse dessinée dans le sol, avec une plante qui dépasse au-dessus
        bool Leaf(float x, float y) => (x - 6.1f) * (x - 6.1f) + (y - 6f) * (y - 6f) < 0.35f * 0.35f && y > 5.65f;
        MapPhoto map = Paint(-1f, -1f, 16f, 40f, (x, y) => Leaf(x, y) ? 0x3E8A4Cu : Box(x, y, 5.3f, 4.2f, 6.9f, 5.1f, h, Tiles(x, y)));
        bool Drawn(float x, float y) => CleanFloor.Swept(xs, ys, h, 0.07f, x, y);
        _check(Drawn(6f, 4.3f) && Drawn(6f, 5.6f) && !Drawn(6f, 5.9f) && !Drawn(5f, 4.5f), "sol propre : le dessin d'un objet monte de sa hauteur vers le nord");

        var finder = new CleanFloor(map, g, Drawn);
        CleanFloor.Patch p = finder.Find(5.3f, 4.2f, 6.9f, 5.1f + h, Drawn, 7f);
        _check(p != null && p.Cost < 12f, "sol propre : motif du carrelage retrouvé");
        if (p != null)
        {
            // chaque case recopiée doit montrer le carrelage exact de cet endroit
            int cells = 0, wrong = 0, holes = 0;
            for (int k = 0; k < p.Core.Length; k++)
            {
                float x = p.X0 + (k % p.W + 0.5f) * CleanFloor.Cell, y = p.Y0 + (k / p.W + 0.5f) * CleanFloor.Cell;
                if (p.Core[k] && float.IsNaN(p.Dx[k])) holes++;
                if (float.IsNaN(p.Dx[k])) continue;
                cells++;
                if (MapPhoto.Distance(map.At(x + p.Dx[k], y + p.Dy[k]), Tiles(x, y)) > 40) wrong++;
            }
            _check(holes == 0 && cells > 100 && wrong < 0.03f * cells, $"sol propre : le carrelage se raccorde ({wrong} cases fausses sur {cells}, {holes} trous)");
            bool leaf = false;
            for (int k = 0; k < p.Core.Length; k++)
                leaf |= p.Core[k] && Leaf(p.X0 + (k % p.W + 0.5f) * CleanFloor.Cell, p.Y0 + (k / p.W + 0.5f) * CleanFloor.Cell);
            _check(leaf, "sol propre : ce qui dépasse de la zone est effacé aussi");

            CleanFloor.Shape cut = finder.CutOut(p, Drawn, 5.0f, 5.7f);
            _check(cut != null && cut.Tris.Count >= 3 && cut.Tris.Count % 3 == 0 && cut.Tris.All(t => t >= 0 && t < cut.X.Count), "découpe : la plante qui dépasse est trouvée");
            if (cut != null)
            {
                float area = 0f;
                for (int t = 0; t < cut.Tris.Count; t += 3)
                {
                    int a = cut.Tris[t], b = cut.Tris[t + 1], c = cut.Tris[t + 2];
                    area += 0.5f * MathF.Abs((cut.X[b] - cut.X[a]) * (cut.Y[c] - cut.Y[a]) - (cut.Y[b] - cut.Y[a]) * (cut.X[c] - cut.X[a]));
                }
                float seen = 0f; // surface réelle du dessin hors de la zone de la caisse
                for (float y = 5.6f; y < 6.5f; y += 0.01f)
                for (float x = 5.5f; x < 6.7f; x += 0.01f)
                    if (Leaf(x, y) && !Drawn(x, y)) seen += 1e-4f;
                _check(MathF.Abs(area - seen) < 0.12f * seen, $"découpe : même surface que le dessin ({area:0.000} pour {seen:0.000})");
                _check(cut.X.Min() > 5.7f && cut.X.Max() < 6.5f && cut.Y.Max() < 6.4f, "découpe : rien d'autre que la plante");
            }
        }

        // sans plante, rien à dresser ; sur un sol sans motif, rien à recopier
        MapPhoto plain = Paint(-1f, -1f, 16f, 40f, (x, y) => Box(x, y, 5.3f, 4.2f, 6.9f, 5.1f, h, Tiles(x, y)));
        var bare = new CleanFloor(plain, g, Drawn);
        CleanFloor.Patch q = bare.Find(5.3f, 4.2f, 6.9f, 5.1f + h, Drawn, 7f);
        _check(q != null && bare.CutOut(q, Drawn, 5.0f, 5.7f) == null, "découpe : rien quand rien ne dépasse");
        var random = new Random(3);
        var noise = new uint[64 * 64];
        for (int k = 0; k < noise.Length; k++) noise[k] = (uint)random.Next(0x1000000);
        MapPhoto chaos = Paint(-1f, -1f, 16f, 40f, (x, y) => noise[((int)((y + 1f) * 3.7f) % 64) * 64 + (int)((x + 1f) * 3.7f) % 64]);
        _check(new CleanFloor(chaos, g, Drawn).Find(5.3f, 4.2f, 6.9f, 5.1f + h, Drawn, 7f) == null, "sol propre : un sol sans motif est laissé tel quel");
    }

    // ------------------------------------------------------------------ lumière

    private static void Light()
    {
        WalkGrid g = WalkGrid.Build(TwoRooms(), 0.1f, 2f);
        (List<float> xs, List<float> ys) = Rect(2.6f, 1f, 5.2f, 2.2f);
        g.AddObstacle(xs, ys, 0.7f);
        var light = new RoomLight(g, 1.95f, true);
        _check(light.Lamps.Count >= 6 && light.Lamps.Count <= 16, $"lumière : nombre de lampes raisonnable ({light.Lamps.Count})");
        _check(light.Lamps.All(l => g.InRoom(l.X, l.Y) && g.ToWall(l.X, l.Y) > 0.25f), "lumière : aucune lampe dans un mur");
        _check(light.Lamps.Any(l => l.X < 8f) && light.Lamps.Any(l => l.X > 14f) && light.Lamps.Any(l => l.X > 8f && l.X < 14f), "lumière : chaque salle et le couloir sont éclairés");
        CeilingLamp lamp = light.Lamps[0];
        _check(light.InRoom(lamp.X, lamp.Y) > light.InRoom(0.2f, 0.2f) + 0.1f && light.InRoom(0.2f, 0.2f) > 0.35f, "lumière : plus claire sous une lampe que dans un coin");

        light.BakeFloor(6f);
        float At(float x, float y) => light.Floor[(int)((y - light.Y0) * light.FloorPpu) * light.FloorW + (int)((x - light.X0) * light.FloorPpu)] / 255f;
        _check(light.Floor.Length == light.FloorW * light.FloorH && At(3.9f, 1.6f) < 0.4f && At(4f, 5.5f) > 0.55f, "lumière : le sol est sombre sous un meuble, clair au milieu");
        _check(At(3.9f, 2.35f) < At(3.9f, 3.4f), "lumière : ombre au pied du meuble");

        var outside = new RoomLight(g, 1.95f, false);
        outside.BakeFloor(6f);
        _check(outside.Lamps.Count == 0 && outside.InRoom(4f, 4f) == 1f, "lumière : en plein air, ni lampe ni coin sombre");
    }

    // ------------------------------------------------------------------ carte modélisée

    private static ModelMap Load()
    {
        using Stream s = typeof(DecorTests).Assembly.GetManifestResourceStream("skeld.au3c");
        return ModelMap.Read(s);
    }

    private static void Modeled()
    {
        ModelMap map = Load();
        _check(map.Credit.Contains("Pablopcb") && map.Credit.Contains("CC-BY-4.0") && map.Credit.Contains("sketchfab.com"), "carte 3D : auteur et licence cités dans le fichier");
        _check(map.Rooms.Length >= 14 && map.Chunks.Length > 100 && map.Chunks.Sum(c => c.Tris.Length / 3) > 200000, "carte 3D : toutes les salles, tous les détails");
        bool finite = true, valid = true;
        foreach (ModelMap.Chunk c in map.Chunks)
        {
            foreach (int t in c.Tris) valid &= t >= 0 && t < c.X.Length;
            for (int i = 0; i < c.X.Length; i++) finite &= float.IsFinite(c.X[i] + c.Y[i] + c.Z[i] + c.U[i] + c.V[i]) && c.Z[i] < 4f;
        }
        _check(valid && finite, "carte 3D : maillages valides");
        int cafeteria = map.RoomAt(-1f, 1f);
        _check(cafeteria >= 0 && map.RoomAt(-1f, 1.5f) == cafeteria && map.RoomAt(200f, 0f) == -1 && map.CeilingAt(-1f, 1f, 0f) > 1.5f, "carte 3D : la salle d'un point et son plafond");

        // la carte du jeu se reconnaît à ses bouches d'aération, dans un sens ou dans l'autre
        var vents = new List<(float X, float Y)>();
        for (int i = 0; i < map.VentX.Length; i++) vents.Add((map.VentX[i], map.VentY[i]));
        _check(map.Match(vents) == 1 && map.Match(vents.Select(v => (-v.X, v.Y)).ToList()) == -1, "carte 3D : reconnue à l'endroit et à l'envers");
        _check(map.Match(vents.Select(v => (v.X + 9f, v.Y * 0.4f - 7f)).ToList()) == 0 && map.Match(new List<(float, float)>()) == 0, "carte 3D : refusée sur une autre carte");

        // murs du jeu exactement à leur place, puis un peu décalés
        List<WallSeg> Walls(ModelMap m, float shift)
        {
            var list = new List<WallSeg>();
            foreach (ModelMap.Room r in m.Rooms)
                for (int k = 0; k < r.X.Length; k++)
                    if (r.Wall[k])
                    {
                        int j = (k + 1) % r.X.Length;
                        list.Add(new WallSeg { ax = r.X[k] + shift, ay = r.Y[k], bx = r.X[j] + shift, by = r.Y[j] });
                    }
            return list;
        }
        ModelMap.FitReport exact = map.Fit(Walls(map, 0f), out _, out _), moved = map.Fit(Walls(map, 0.12f), out float[][] nx, out float[][] ny);
        _check(exact.Share > 0.95f && exact.Mean < 0.02f, $"carte 3D : murs retrouvés ({exact.Found}/{exact.Walls}, écart {exact.Mean:0.000})");
        _check(moved.Share > 0.8f && moved.Mean > 0.02f && moved.Mean < 0.2f, "carte 3D : murs décalés retrouvés aussi");
        float before = map.Rooms[cafeteria].MinX;
        map.Warp(nx, ny);
        map.Rooms[cafeteria].Bounds();
        _check(MathF.Abs(map.Rooms[cafeteria].MinX - before - 0.12f) < 0.06f, "carte 3D : la salle suit les murs du jeu");

        ModelMap a = Load(), b = Load();
        b.Mirror();
        _check(b.Mirrored && b.RoomAt(1f, 1f) == cafeteria && MathF.Abs(b.Rooms[cafeteria].MaxX + a.Rooms[cafeteria].MinX) < 1e-3f, "carte 3D : retournée gauche-droite");
        a.LightAt(-1f, 1f, out float r0, out float g0, out float b0);
        b.LightAt(1f, 1f, out float r1, out float g1, out float b1);
        _check(MathF.Abs(r0 - r1) + MathF.Abs(g0 - g1) + MathF.Abs(b0 - b1) < 1e-4f && r0 > 0.2f, "carte 3D : la lumière est retournée avec elle");
        b.Mirror();
        bool same = !b.Mirrored;
        for (int i = 0; i < a.Chunks.Length; i++) same &= a.Chunks[i].X.AsSpan().SequenceEqual(b.Chunks[i].X) && a.Chunks[i].Tris.AsSpan().SequenceEqual(b.Chunks[i].Tris);
        _check(same, "carte 3D : retournée deux fois, elle redevient la même");
        try
        {
            ModelMap.Read(new MemoryStream(new byte[] { 1, 2, 3 }));
            _check(false, "carte 3D : un fichier abîmé est refusé");
        }
        catch (InvalidDataException) { _check(true, "carte 3D : un fichier abîmé est refusé"); }
    }
}
