using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;

namespace PCTurbo
{
    class Malha
    {
        readonly MeshGeometry3D m = new MeshGeometry3D();
        public MeshGeometry3D Fim() { m.Freeze(); return m; }
        static Point3D P(double x, double y, double z) { return new Point3D(x, y, z); }

        public Malha Quad(Point3D a, Point3D b, Point3D c, Point3D d)
        {
            int i = m.Positions.Count;
            var n = Vector3D.CrossProduct(b - a, d - a); n.Normalize();
            foreach (var p in new[] { a, b, c, d }) { m.Positions.Add(p); m.Normals.Add(n); }
            m.TextureCoordinates.Add(new Point(0, 1)); m.TextureCoordinates.Add(new Point(1, 1)); m.TextureCoordinates.Add(new Point(1, 0)); m.TextureCoordinates.Add(new Point(0, 0));
            foreach (int k in new[] { 0, 1, 2, 0, 2, 3 }) m.TriangleIndices.Add(i + k);
            return this;
        }
        public Malha Caixa(double x0, double y0, double z0, double x1, double y1, double z1)
        {
            Quad(P(x0, y0, z1), P(x1, y0, z1), P(x1, y1, z1), P(x0, y1, z1));
            Quad(P(x1, y0, z0), P(x0, y0, z0), P(x0, y1, z0), P(x1, y1, z0));
            Quad(P(x1, y0, z1), P(x1, y0, z0), P(x1, y1, z0), P(x1, y1, z1));
            Quad(P(x0, y0, z0), P(x0, y0, z1), P(x0, y1, z1), P(x0, y1, z0));
            Quad(P(x0, y1, z1), P(x1, y1, z1), P(x1, y1, z0), P(x0, y1, z0));
            Quad(P(x0, y0, z0), P(x1, y0, z0), P(x1, y0, z1), P(x0, y0, z1));
            return this;
        }
        // Superfície dividida em muitos quadrados: a luz do WPF é por vértice, então isso faz os reflexos aparecerem.
        public Malha Plano(Point3D o, Vector3D u, Vector3D v, int nu, int nv)
        {
            int i = m.Positions.Count;
            var n = Vector3D.CrossProduct(u, v); n.Normalize();
            for (int b = 0; b <= nv; b++) for (int a = 0; a <= nu; a++)
                { m.Positions.Add(o + u * a / nu + v * b / nv); m.Normals.Add(n); m.TextureCoordinates.Add(new Point((double)a / nu, 1 - (double)b / nv)); }
            for (int b = 0; b < nv; b++) for (int a = 0; a < nu; a++)
                {
                    int p = i + b * (nu + 1) + a, q = p + nu + 1;
                    foreach (int k in new[] { p, p + 1, q + 1, p, q + 1, q }) m.TriangleIndices.Add(k);
                }
            return this;
        }
        // Cilindro no eixo Z.
        public Malha Cilindro(double cx, double cy, double z0, double z1, double r, int seg = 28)
        {
            for (int s = 0; s < seg; s++)
            {
                double a = 2 * Math.PI * s / seg, b = 2 * Math.PI * (s + 1) / seg;
                double xa = cx + r * Math.Cos(a), ya = cy + r * Math.Sin(a), xb = cx + r * Math.Cos(b), yb = cy + r * Math.Sin(b);
                Quad(P(xa, ya, z0), P(xb, yb, z0), P(xb, yb, z1), P(xa, ya, z1));
                int i = m.Positions.Count;
                foreach (var p in new[] { P(cx, cy, z1), P(xa, ya, z1), P(xb, yb, z1) }) { m.Positions.Add(p); m.Normals.Add(new Vector3D(0, 0, 1)); m.TextureCoordinates.Add(new Point(.5, .5)); }
                m.TriangleIndices.Add(i); m.TriangleIndices.Add(i + 1); m.TriangleIndices.Add(i + 2);
            }
            return this;
        }
        public Malha Tubo(IList<Point3D> ps, double r, int lados = 8)
        {
            int ini = m.Positions.Count;
            for (int i = 0; i < ps.Count; i++)
            {
                var t = ps[Math.Min(i + 1, ps.Count - 1)] - ps[Math.Max(i - 1, 0)]; t.Normalize();
                var u = Vector3D.CrossProduct(t, Math.Abs(t.Z) < .9 ? new Vector3D(0, 0, 1) : new Vector3D(0, 1, 0)); u.Normalize();
                var v = Vector3D.CrossProduct(t, u);
                for (int k = 0; k < lados; k++)
                {
                    double a = 2 * Math.PI * k / lados; var n = u * Math.Cos(a) + v * Math.Sin(a);
                    m.Positions.Add(ps[i] + n * r); m.Normals.Add(n); m.TextureCoordinates.Add(new Point(0, 0));
                }
            }
            for (int i = 0; i + 1 < ps.Count; i++) for (int k = 0; k < lados; k++)
                {
                    int a = ini + i * lados + k, b = ini + i * lados + (k + 1) % lados, c = a + lados, d = b + lados;
                    foreach (int q in new[] { a, b, d, a, d, c }) m.TriangleIndices.Add(q);
                }
            return this;
        }
        public Malha Anel(double cx, double cy, double z, double R, double r, int seg = 40)
        {
            var l = new List<Point3D>();
            for (int i = 0; i <= seg; i++) { double a = 2 * Math.PI * i / seg; l.Add(P(cx + R * Math.Cos(a), cy + R * Math.Sin(a), z)); }
            return Tubo(l, r, 6);
        }
        public static List<Point3D> Curva(params Point3D[] c)
        {
            var l = new List<Point3D>();
            for (int i = 0; i + 1 < c.Length; i++)
            {
                Point3D a = c[Math.Max(0, i - 1)], b = c[i], d = c[i + 1], e = c[Math.Min(c.Length - 1, i + 2)];
                for (int k = 0; k < 9; k++) { double t = k / 9.0; l.Add(P(Cr(a.X, b.X, d.X, e.X, t), Cr(a.Y, b.Y, d.Y, e.Y, t), Cr(a.Z, b.Z, d.Z, e.Z, t))); }
            }
            l.Add(c[c.Length - 1]);
            return l;
        }
        static double Cr(double a, double b, double c, double d, double t) { return .5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t); }
    }

    class Peca
    {
        public string Id, Nome, Valor;
        public Point3D Foco; public Vector3D Abrir;
        public readonly Model3DGroup Corpo = new Model3DGroup(), Brilho = new Model3DGroup();
        public readonly TranslateTransform3D Pos = new TranslateTransform3D();
    }

    // Unidade: 1 = 10 cm. O lado do vidro fica em +Z, a traseira em -X e a frente em +X.
    class Cena3D
    {
        const int Fases = 12;
        readonly Viewport3D vp;
        readonly Diagnostico d;
        readonly Perfil p;
        readonly Model3DGroup raiz = new Model3DGroup(), solidos = new Model3DGroup(), brilhos = new Model3DGroup(), vidro = new Model3DGroup();
        readonly PerspectiveCamera cam = new PerspectiveCamera { FieldOfView = 30, NearPlaneDistance = .5, FarPlaneDistance = 80 };
        readonly SolidColorBrush[] rgb = new SolidColorBrush[Fases];
        readonly GradientStop[] halo = new GradientStop[Fases], halo2 = new GradientStop[Fases];
        readonly RadialGradientBrush[] haloPincel = new RadialGradientBrush[Fases];
        readonly PointLight luzA = new PointLight(), luzB = new PointLight();
        readonly List<AxisAngleRotation3D> giros = new List<AxisAngleRotation3D>();
        readonly Dictionary<Model3D, Peca> donos = new Dictionary<Model3D, Peca>();
        public readonly List<Peca> Pecas = new List<Peca>();
        public string ModoLuz;
        public bool Aberto, Parado;
        double yaw = -24, pitch = 9, dist = 12.2, yawA = -24, pitchA = 9, distA = 15.5, abrir, angulo;
        Point3D alvo, alvoA;
        bool tocado;
        bool Aquario { get { return p["gab.tipo"] == "aquario"; } }
        Peca sel;
        double temp = 45;

        readonly Material mPreto, mCinza, mMetal, mPcb, mEscuro, mAba, mBranco, mGab, mGabClaro;

        public Cena3D(Viewport3D v, Diagnostico diag, Perfil perfil)
        {
            vp = v; d = diag; p = perfil; ModoLuz = p.Luz;
            for (int i = 0; i < Fases; i++)
            {
                rgb[i] = new SolidColorBrush(Colors.Cyan);
                halo[i] = new GradientStop(Colors.Cyan, 0); halo2[i] = new GradientStop(Colors.Black, .45);
                haloPincel[i] = new RadialGradientBrush { GradientStops = { halo[i], halo2[i], new GradientStop(Colors.Black, 1) } };
            }
            mPreto = Mat("#15181D", .35, 30); mCinza = Mat("#333A43", .4, 30); mMetal = Mat("#9AA4AF", .8, 60); mPcb = Mat("#12171C", .25, 20);
            mEscuro = Mat("#0B0D10", .15, 15); mAba = Mat("#59636E", .6, 40); mBranco = Mat("#D9DEE3", .4, 30);
            mGab = p.GabineteBranco ? Mat("#D3D8DD", .3, 25) : Mat("#1C2127", .4, 30);
            mGabClaro = p.GabineteBranco ? Mat("#B9C0C7", .25, 20) : Mat("#262C34", .3, 25);
            alvo = alvoA = new Point3D(0, 2.25, 0);

            vp.Children.Clear();
            vp.Camera = cam;
            raiz.Children.Add(new AmbientLight(Cor("#4A5058")));
            raiz.Children.Add(new DirectionalLight(Cor("#A9B4C0"), new Vector3D(.5, -.7, -1)));
            raiz.Children.Add(new DirectionalLight(Cor("#2B3742"), new Vector3D(-1, -.1, -.4)));
            foreach (var l in new[] { luzA, luzB }) { l.Range = 6; l.ConstantAttenuation = .5; l.LinearAttenuation = .25; l.QuadraticAttenuation = .25; raiz.Children.Add(l); }
            luzA.Position = new Point3D(1.2, 3.4, .5); luzB.Position = new Point3D(-.6, 1.7, .7);
            Chao();
            raiz.Children.Add(solidos);
            if (d.Notebook) MontarNotebook(); else MontarGabinete();
            // Transparências por último e de trás para frente, senão o WPF esconde o que está atrás delas.
            foreach (var q in Pecas.OrderBy(q => q.Foco.Z)) { q.Corpo.Transform = q.Pos; q.Brilho.Transform = q.Pos; solidos.Children.Add(q.Corpo); brilhos.Children.Add(q.Brilho); }
            raiz.Children.Add(brilhos); raiz.Children.Add(vidro);
            vp.Children.Add(new ModelVisual3D { Content = raiz });
            Atualizar(0, 0.001);
        }

        // ---------- materiais ----------
        static Color Cor(string h) { return (Color)ColorConverter.ConvertFromString(h); }
        static Material Mat(string cor, double brilho, double pot)
        {
            var g = new MaterialGroup(); byte b = (byte)(brilho * 120);
            g.Children.Add(new DiffuseMaterial(new SolidColorBrush(Cor(cor)))); g.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromRgb(b, b, b)), pot));
            g.Freeze(); return g;
        }
        Material Luz(int fase)
        {
            var g = new MaterialGroup(); g.Children.Add(new DiffuseMaterial(Brushes.Black)); g.Children.Add(new EmissiveMaterial(rgb[fase % Fases])); return g;
        }
        static Brush TextoPincel(string t, string cor, out double prop)
        {
            var f = new FormattedText(t, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal), 64, new SolidColorBrush(Cor(cor)));
            var v = new DrawingVisual(); using (var c = v.RenderOpen()) c.DrawText(f, new Point(2, 0));
            int w = (int)f.Width + 6, h = (int)f.Height + 2;
            var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze();
            prop = (double)w / h; var i = new ImageBrush(b); i.Freeze(); return i;
        }

        // ---------- montagem ----------
        Peca Nova(string id, string nome, string valor, Point3D foco, Vector3D abrir) { var q = new Peca { Id = id, Nome = nome, Valor = valor, Foco = foco, Abrir = abrir }; Pecas.Add(q); return q; }
        GeometryModel3D Por(Peca q, Malha m, Material mat, Model3DGroup em = null, bool dupla = false)
        {
            var g = new GeometryModel3D(m.Fim(), mat); if (dupla) g.BackMaterial = mat;
            (em ?? q.Corpo).Children.Add(g); if (q != null) donos[g] = q; return g;
        }
        void Halo(Model3DGroup em, double x, double y, double z, double r, int fase)
        {
            em.Children.Add(new GeometryModel3D(new Malha().Quad(new Point3D(x - r, y - r, z), new Point3D(x + r, y - r, z), new Point3D(x + r, y + r, z), new Point3D(x - r, y + r, z)).Fim(), new EmissiveMaterial(haloPincel[fase % Fases])));
        }
        void Texto(Peca q, string t, double x, double y, double z, double alt, double maxLarg, string cor = "#DDE6EE", bool girado = false)
        {
            if (string.IsNullOrEmpty(t)) return;
            double pr; var b = TextoPincel(t, cor, out pr);
            double w = Math.Min(alt * pr, maxLarg), h = w / pr;
            var m = girado
                ? new Malha().Quad(new Point3D(x + h, y, z), new Point3D(x + h, y + w, z), new Point3D(x, y + w, z), new Point3D(x, y, z))
                : new Malha().Quad(new Point3D(x, y, z), new Point3D(x + w, y, z), new Point3D(x + w, y + h, z), new Point3D(x, y + h, z));
            Por(q, m, new EmissiveMaterial(b), q.Brilho);
        }
        static Transform3D Girar(Vector3D eixo, double ang, double x, double y, double z)
        {
            var t = new Transform3DGroup(); t.Children.Add(new RotateTransform3D(new AxisAngleRotation3D(eixo, ang))); t.Children.Add(new TranslateTransform3D(x, y, z)); return t;
        }

        // Fan centrada na origem, soprando no eixo Z, com lado = tam.
        void Fan(Peca q, Transform3D onde, double tam, bool luz, int fase, bool moldura = true)
        {
            var g = new Model3DGroup { Transform = onde }; q.Corpo.Children.Add(g);
            var b = new Model3DGroup { Transform = onde }; q.Brilho.Children.Add(b);
            double h = tam / 2, e = .05, z = .12;
            if (moldura)
            {
                Por(q, new Malha().Caixa(-h, -h, -z, h, -h + e, z).Caixa(-h, h - e, -z, h, h, z).Caixa(-h, -h, -z, -h + e, h, z).Caixa(h - e, -h, -z, h, h, z), mPreto, g);
                double c = h * .72;
                foreach (int sx in new[] { -1, 1 }) foreach (int sy in new[] { -1, 1 })
                        Por(q, new Malha().Caixa(sx > 0 ? c : -h, sy > 0 ? c : -h, -z, sx > 0 ? h : -c, sy > 0 ? h : -c, z * .6), mPreto, g);
            }
            var pa = new Malha(); double ri = h * .28, ro = h * .86;
            for (int i = 0; i < 9; i++)
            {
                double a = 2 * Math.PI * i / 9; Point3D[] an = null;
                for (int k = 0; k <= 4; k++)
                {
                    double f = k / 4.0, r = ri + (ro - ri) * f, a0 = a + f * .38, a1 = a0 + .52;
                    var at = new[] { new Point3D(r * Math.Cos(a0), r * Math.Sin(a0), -.06), new Point3D(r * Math.Cos(a1), r * Math.Sin(a1), .06) };
                    if (an != null) pa.Quad(an[0], at[0], at[1], an[1]);
                    an = at;
                }
            }
            var gira = new AxisAngleRotation3D(new Vector3D(0, 0, 1), fase * 17); giros.Add(gira);
            var rot = new Model3DGroup { Transform = new RotateTransform3D(gira) }; g.Children.Add(rot);
            Por(q, pa, luz ? mAba : mCinza, rot, true);
            Por(q, new Malha().Cilindro(0, 0, -.08, .09, ri), mPreto, g);
            Por(q, new Malha().Caixa(-h * .9, -.02, -.12, h * .9, .02, -.1).Caixa(-.02, -h * .9, -.12, .02, h * .9, -.1), mPreto, g);
            if (!luz) return;
            Por(q, new Malha().Anel(0, 0, .1, h * .9, .028), Luz(fase), g);
            Por(q, new Malha().Anel(0, 0, .1, ri * .8, .014, 24), Luz(fase + 3), g);
            // Filete de luz na lateral: mantém a fan visível quando ela está de costas ou de lado.
            if (moldura) Por(q, new Malha().Caixa(-h - .006, -h - .006, .03, h + .006, -h, .06).Caixa(-h - .006, h, .03, h + .006, h + .006, .06).Caixa(-h - .006, -h, .03, -h, h, .06).Caixa(h, -h, .03, h + .006, h, .06), Luz(fase + 1), g);
            Halo(b, 0, 0, .11, h * 1.25, fase);
        }

        void Chao()
        {
            var g = new GeometryModel3D(new Malha().Plano(new Point3D(-9, -.12, 9), new Vector3D(18, 0, 0), new Vector3D(0, 0, -18), 40, 40).Fim(),
                new DiffuseMaterial(new RadialGradientBrush(Cor("#161C24"), Color.FromArgb(0, 7, 10, 14))));
            raiz.Children.Add(g);
            foreach (double r in new[] { 3.35, 3.5, 4.4 })
            {
                var a = new Model3DGroup { Transform = Girar(new Vector3D(1, 0, 0), -90, 0, -.1, 0) };
                a.Children.Add(new GeometryModel3D(new Malha().Anel(0, 0, 0, r, r == 3.35 ? .022 : .008, 96).Fim(), Luz(r == 4.4 ? 5 : 0))); raiz.Children.Add(a);
            }
        }

        void MontarGabinete()
        {
            // Estrutura
            var gab = Nova("gabinete", "Gabinete", p.TextoGabinete, new Point3D(0, 2.25, 0), new Vector3D());
            const double X = 2.25, Y = 4.7, Z = 1.12;
            Por(gab, new Malha().Plano(new Point3D(-X, 0, -.95), new Vector3D(2 * X, 0, 0), new Vector3D(0, Y, 0), 26, 26), mGabClaro);
            Por(gab, new Malha().Caixa(-X, 0, -Z, X, .07, Z).Caixa(-X, Y - .06, -Z, X, Y, -Z + .14).Caixa(-X, Y - .06, Z - .1, X, Y, Z).Caixa(-X, Y - .06, -Z, -X + .3, Y, Z).Caixa(X - .25, Y - .06, -Z, X, Y, Z)
                .Caixa(-X, 0, Z - .07, -X + .07, Y, Z).Caixa(-X, 0, -Z, X, Y, -.97), mGab);
            if (!Aquario) Por(gab, new Malha().Caixa(X - .07, 0, Z - .07, X, Y, Z), mGab);
            // Traseira: abertura para a fan e para a placa-mãe; frente em grade
            Por(gab, new Malha().Caixa(-X, 0, -Z, -X + .05, 1.2, Z).Caixa(-X, 2.6, .35, -X + .05, 2.85, Z).Caixa(-X, 1.2, .6, -X + .05, 2.6, Z).Caixa(-X, 2.85, .75, -X + .05, Y, Z), mGab);
            if (p["gab.tipo"] == "fechado") Por(gab, new Malha().Caixa(X - .02, 0, -Z, X + .04, Y, Z), mGab);
            else if (!Aquario) { var grade = new Malha(); for (double y = .25; y < Y - .2; y += .13) grade.Caixa(X - .03, y, -Z, X + .02, y + .045, Z); Por(gab, grade, mGab); }
            foreach (int sx in new[] { -1, 1 }) foreach (int sz in new[] { -1, 1 }) Por(gab, new Malha().Caixa(sx * 1.8 - .22, -.11, sz * .85 - .12, sx * 1.8 + .22, 0, sz * .85 + .12), mPreto);
            // Cobertura da fonte
            Por(gab, new Malha().Plano(new Point3D(-X, 1.1, Z - .1), new Vector3D(3.7, 0, 0), new Vector3D(0, 0, -2), 20, 10), mGab);
            Por(gab, new Malha().Caixa(-X, 1.0, Z - .16, 1.45, 1.1, Z - .1).Caixa(-X, .07, Z - .16, -1.95, 1.0, Z - .1).Caixa(-.25, .07, Z - .16, .25, 1.0, Z - .1).Caixa(1.35, .07, Z - .95 - .9, 1.45, 1.1, Z - .1).Caixa(-X, .07, Z - .16, 1.45, .2, Z - .1), mGab);
            // Vidro
            var gv = new SolidColorBrush(Color.FromArgb(20, 170, 205, 230));
            var mv = new MaterialGroup(); mv.Children.Add(new DiffuseMaterial(gv)); mv.Children.Add(new SpecularMaterial(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), 25));
            vidro.Children.Add(new GeometryModel3D(new Malha().Plano(new Point3D(-X, 0, Z + .01), new Vector3D(2 * X, 0, 0), new Vector3D(0, Y, 0), 20, 20).Fim(), mv));

            if (Aquario) vidro.Children.Add(new GeometryModel3D(new Malha().Plano(new Point3D(X, 0, Z), new Vector3D(0, 0, -2 * Z), new Vector3D(0, Y, 0), 10, 20).Fim(), mv) { BackMaterial = mv });

            PlacaMae(); Processador(); Ram(); if (d.VramGB >= 2) PlacaVideo(); Discos(); Fonte(); Fans(); Cabos();
            if (p["ctrl"] == "sim")
            {
                var c = Nova("ctrl", "Controladora RGB", p.TextoControladora, new Point3D(1.15, 4.25, -.8), new Vector3D(.3, .2, 1.4));
                Por(c, new Malha().Caixa(.75, 4.08, -.94, 1.5, 4.42, -.76), mPreto); Por(c, new Malha().Caixa(.8, 4.12, -.76, 1.45, 4.14, -.745), Luz(2)); Texto(c, "RGB HUB", .84, 4.2, -.75, .13, .6); Halo(c.Brilho, 1.12, 4.13, -.73, .4, 2);
            }
        }

        void PlacaMae()
        {
            var q = Nova("placa", "Placa-mãe", (d.PlacaMarca + " " + d.Placa).Trim(), new Point3D(-.7, 2.8, -.8), new Vector3D(0, 0, .35));
            Por(q, new Malha().Caixa(-1.92, 1.32, -.9, .52, 4.38, -.84), mPcb);
            Por(q, new Malha().Plano(new Point3D(-1.92, 1.32, -.838), new Vector3D(2.44, 0, 0), new Vector3D(0, 3.06, 0), 18, 22), mPcb);
            Por(q, new Malha().Caixa(-1.92, 2.95, -.84, -1.56, 4.38, -.4), mPreto);                     // cobertura das entradas
            Por(q, new Malha().Caixa(-1.52, 3.0, -.84, -1.34, 3.95, -.55).Caixa(-1.3, 4.05, -.84, -.35, 4.24, -.55), mCinza); // dissipadores
            var al = new Malha(); for (double y = 3.05; y < 3.95; y += .1) al.Caixa(-1.52, y, -.55, -1.34, y + .04, -.51); for (double x = -1.26; x < -.36; x += .1) al.Caixa(x, 4.05, -.55, x + .04, 4.24, -.51); Por(q, al, mMetal);
            Por(q, new Malha().Caixa(-1.14, 3.14, -.84, -.5, 3.78, -.78), mMetal);                     // soquete
            Por(q, new Malha().Caixa(-.2, 1.5, -.84, .42, 2.05, -.72), mCinza);                          // chipset
            Por(q, new Malha().Caixa(-1.75, 2.36, -.84, -.55, 2.43, -.74).Caixa(-1.75, 1.95, -.84, -1.45, 2.01, -.74).Caixa(-1.75, 1.55, -.84, -.55, 1.62, -.74), mCinza); // PCIe
            var sl = new Malha(); for (int i = 0; i < 4; i++) sl.Caixa(-.2 + i * .13, 2.74, -.84, -.13 + i * .13, 4.16, -.76); Por(q, sl, mCinza);
            Por(q, new Malha().Caixa(.38, 2.75, -.84, .5, 3.3, -.68), mPreto);
            var r = new Random(7); var c1 = new Malha(); var c2 = new Malha();
            for (int i = 0; i < 90; i++) { double x = -1.3 + r.NextDouble() * 1.75, y = 1.36 + r.NextDouble() * 1.35, s = .015 + r.NextDouble() * .03; (i % 3 == 0 ? c1 : c2).Caixa(x, y, -.84, x + s, y + s * 1.4, -.82); }
            for (int i = 0; i < 9; i++) c1.Cilindro(-1.25 + i * .11, 3.94, -.84, -.74, .038, 10);
            Por(q, c1, mMetal); Por(q, c2, mAba);
            Texto(q, d.PlacaMarca, -1.88, 3.1, -.395, .2, 1.1, "#DDE6EE", true);
            Texto(q, System.Text.RegularExpressions.Regex.Match(d.Placa, "[ABXHZQ]\\d{3}[EM]?").Value, -.14, 1.7, -.715, .17, .5);
            Por(q, new Malha().Caixa(-1.57, 2.98, -.42, -1.55, 4.34, -.395), Luz(8)); Halo(q.Brilho, -1.56, 3.66, -.39, .6, 8);
            Por(q, new Malha().Caixa(-.2, 1.47, -.74, .42, 1.49, -.71), Luz(10)); Halo(q.Brilho, .1, 1.5, -.7, .4, 10);
        }

        void Processador()
        {
            const double cx = -.82, cy = 3.46;
            var c = Nova("cpu", "Processador", d.CpuCurto, new Point3D(cx, cy, -.5), new Vector3D(0, 0, .75));
            Por(c, new Malha().Caixa(cx - .2, cy - .2, -.78, cx + .2, cy + .2, -.74), mMetal); Texto(c, d.CpuCurto.Contains("Ryzen") ? "RYZEN" : d.CpuCurto.Contains("Intel") || d.CpuCurto.Contains("Core") ? "INTEL" : "CPU", cx - .16, cy - .05, -.735, .11, .32, "#30363D");
            var q = Nova("cooler", "Cooler", p.TextoCooler, new Point3D(cx, cy, .1), new Vector3D(0, 0, 1.9));
            if (p.Radiador > 0)
            {
                int n = p.Radiador; bool frente = p["cooler.pos"] == "frente" && n * 1.2 <= 3.6;
                Por(q, new Malha().Caixa(cx - .34, cy - .34, -.73, cx + .34, cy + .34, -.6), mCinza); Por(q, new Malha().Cilindro(cx, cy, -.6, -.15, .36, 40), mPreto);
                Por(q, new Malha().Anel(cx, cy, -.15, .33, .022), Luz(4)); Halo(q.Brilho, cx, cy, -.13, .62, 4);
                Texto(q, p["cooler.marca"] == "" ? "WATER" : p["cooler.marca"].Split(' ')[0].ToUpperInvariant(), cx - .22, cy - .06, -.12, .13, .44);
                double len = n * 1.2, a0 = frente ? (n == 3 ? .85 : 1.2) : -len / 2 - .08;
                var alh = new Malha();
                if (frente && Aquario)
                {
                    Por(q, new Malha().Caixa(.95, a0, -.94, 2.17, a0 + len, -.68), mPreto);
                    for (int i = 0; i < n; i++) Fan(q, Girar(new Vector3D(0, 0, 1), 0, 1.56, a0 + .6 + i * 1.2, -.54), 1.18, p.FansRgb, i * 2);
                }
                else if (frente)
                {
                    Por(q, new Malha().Caixa(1.88, a0, -.62, 2.14, a0 + len, .62), mPreto); for (double y = a0 + .06; y < a0 + len - .05; y += .07) alh.Caixa(1.872, y, -.55, 1.879, y + .03, .55); Por(q, alh, mAba);
                    for (int i = 0; i < n; i++) Fan(q, Girar(new Vector3D(0, 1, 0), -90, 1.74, a0 + .6 + i * 1.2, 0), 1.18, p.FansRgb, i * 2);
                }
                else
                {
                    Por(q, new Malha().Caixa(a0, 4.36, -.6, a0 + len, 4.62, .62), mPreto); for (double x = a0 + .06; x < a0 + len - .05; x += .07) alh.Caixa(x, 4.4, .621, x + .03, 4.58, .628); Por(q, alh, mAba);
                    for (int i = 0; i < n; i++) Fan(q, Girar(new Vector3D(1, 0, 0), 90, a0 + .6 + i * 1.2, 4.22, .02), 1.18, p.FansRgb, i * 2);
                }
                for (int i = 0; i < 2; i++)
                {
                    double dy = i * .24 - .12;
                    var fim = frente && Aquario ? new[] { new Point3D(.55, 3.4 + dy, .1), new Point3D(.8, a0 + len - .3 + dy, -.3), new Point3D(1.0, a0 + len - .3 + dy, -.75) } : frente ? new[] { new Point3D(.9, 3.3 + dy, .45), new Point3D(1.6, a0 + len - .35 + dy, .3), new Point3D(1.9, a0 + len - .35 + dy, .2) }
                                     : new[] { new Point3D(.3 + dy, 3.75, .42), new Point3D(a0 + len - .4 + dy, 4.05, .5), new Point3D(a0 + len - .3 + dy, 4.42, .45) };
                    Por(q, new Malha().Tubo(Malha.Curva(new Point3D(cx + .3, cy + dy, -.38), new Point3D(cx + .62, cy + dy * 1.2, -.1), fim[0], fim[1], fim[2]), .055, 10), mPreto);
                }
            }
            else if (p.Cooler == "torre")
            {
                var f = new Malha(); for (int i = 0; i < 17; i++) f.Caixa(cx - .28, cy - .6, -.42 + i * .066, cx + .2, cy + .6, -.4 + i * .066);
                Por(q, f, mMetal); Por(q, new Malha().Caixa(cx - .3, cy - .62, .7, cx + .22, cy + .62, .74), mPreto);
                var h = new Malha(); for (int i = 0; i < 4; i++) { h.Cilindro(cx - .16, cy - .42 + i * .28, -.72, .69, .03, 10); h.Cilindro(cx + .08, cy - .42 + i * .28, -.72, .69, .03, 10); } Por(q, h, Mat("#B87B4F", .9, 60));
                Por(q, new Malha().Caixa(cx - .2, cy - .2, -.74, cx + .2, cy + .2, -.64), mMetal);
                Fan(q, Girar(new Vector3D(0, 1, 0), 90, cx + .36, cy, .14), 1.18, p.FansRgb, 1);
                Texto(q, p["cooler.marca"].Split(' ')[0].ToUpperInvariant(), cx - .12, cy - .4, .745, .16, .8, "#DDE6EE", true);
                Por(q, new Malha().Caixa(cx - .3, cy - .62, .742, cx - .27, cy + .62, .75), Luz(1)); Halo(q.Brilho, cx, cy, .76, .8, 1);
            }
            else
            {
                var f = new Malha(); for (int i = 0; i < 40; i++) { double a = i * Math.PI / 20; f.Quad(new Point3D(cx + .2 * Math.Cos(a), cy + .2 * Math.Sin(a), -.72), new Point3D(cx + .45 * Math.Cos(a + .25), cy + .45 * Math.Sin(a + .25), -.72), new Point3D(cx + .45 * Math.Cos(a + .25), cy + .45 * Math.Sin(a + .25), -.3), new Point3D(cx + .2 * Math.Cos(a), cy + .2 * Math.Sin(a), -.3)); }
                Por(q, f, mMetal, null, true); Por(q, new Malha().Cilindro(cx, cy, -.72, -.32, .22), mMetal);
                Por(q, new Malha().Anel(cx, cy, -.18, .48, .05, 48).Anel(cx, cy, -.28, .48, .05, 48), mPreto);
                Fan(q, Girar(new Vector3D(0, 0, 1), 0, cx, cy, -.22), .98, false, 1, false);
            }
        }

        void Ram()
        {
            int n = Math.Min(4, Math.Max(1, d.RamModulos));
            var q = Nova("ram", "Memória RAM", d.RamGB.ToString("0") + " GB · " + (p["ram.marca"] != "" ? p["ram.marca"] + " · " : d.RamMarcas != "" ? d.RamMarcas + " · " : "") + d.RamMhz + " MHz", new Point3D(0, 3.45, -.4), new Vector3D(.25, 0, 1.15));
            int[] slots = n == 1 ? new[] { 1 } : n == 2 ? new[] { 1, 3 } : n == 3 ? new[] { 0, 1, 3 } : new[] { 0, 1, 2, 3 };
            for (int i = 0; i < n; i++)
            {
                double x = -.198 + slots[i] * .13;
                bool claro = i < d.Pentes.Count && d.Pentes.Select(k => k.Marca).Distinct().ToList().IndexOf(d.Pentes[i].Marca) % 2 == 1;
                Por(q, new Malha().Caixa(x, 2.78, -.78, x + .066, 4.12, -.4), claro ? mCinza : mAba);
                if (p["ram.rgb"] != "nao") { Por(q, new Malha().Caixa(x - .003, 2.8, -.4, x + .069, 4.1, -.33), Luz(slots[i] * 2)); Halo(q.Brilho, x + .03, 3.45, -.32 + i * .002, .55, slots[i] * 2); }
                else Por(q, new Malha().Caixa(x, 2.8, -.4, x + .066, 4.1, -.36), mPreto);
            }
        }

        void PlacaVideo()
        {
            int fans = d.VramGB >= 11.5 || System.Text.RegularExpressions.Regex.IsMatch(d.Gpu, "[7-9]0( Ti| SUPER|$)|[789][89]00") && d.VramGB > 9 ? 3 : 2;
            double comp = fans == 3 ? 3.05 : 2.4, x0 = -1.9, y0 = 1.92, y1 = 2.36;
            // Radiador na frente ocupa espaço; a placa encurta para não atravessá-lo.
            if (p.Radiador > 0 && p["cooler.pos"] == "frente") comp = Math.Min(comp, 3.0);
            var q = Nova("gpu", "Placa de vídeo", (d.GpuMarca + " " + d.GpuCurta).Trim() + " · " + d.VramGB.ToString("0") + " GB", new Point3D(x0 + comp / 2, 2.1, .2), new Vector3D(.1, -.25, 1.7));
            Por(q, new Malha().Caixa(x0, y1, -.76, x0 + comp, y1 + .04, .45), mCinza);                    // backplate
            Por(q, new Malha().Caixa(x0, y0, -.68, x0 + comp, y1, .42), mPreto);
            Por(q, new Malha().Caixa(x0 + .08, y0 + .05, .42, x0 + comp - .1, y1 - .05, .47), mCinza);
            Por(q, new Malha().Caixa(x0 - .12, y0, -.8, x0, y1 + .05, .45), mMetal);
            Texto(q, d.GpuCurta.ToUpperInvariant(), x0 + .2, y0 + .12, .475, .2, comp * .5);
            Texto(q, d.GpuMarca.ToUpperInvariant(), x0 + comp * .66, y0 + .14, .475, .15, comp * .27, "#8FA0AF");
            Por(q, new Malha().Caixa(x0 + .08, y0 + .03, .44, x0 + comp - .1, y0 + .055, .48), Luz(6)); Halo(q.Brilho, x0 + comp * .3, y0, .485, .75, 6); Halo(q.Brilho, x0 + comp * .7, y0, .486, .75, 7);
            double passo = comp / fans;
            for (int i = 0; i < fans; i++) Fan(q, Girar(new Vector3D(1, 0, 0), 90, x0 + passo * (i + .5), y0 - .03, -.12), Math.Min(1.0, passo * .92), false, i + 3, false);
        }

        void Discos()
        {
            var nv = d.Discos.Where(k => k.Barramento == "NVMe").ToList(); var sata = d.Discos.Where(k => k.Tipo == "SSD" && k.Barramento == "SATA").ToList(); var hd = d.Discos.Where(k => k.Tipo == "HD" && k.Barramento != "USB").ToList();
            if (nv.Count > 0)
            {
                var q = Nova("nvme", "SSD NVMe", nv.Count + " · " + string.Join(", ", nv.Select(k => k.GB.ToString("0") + " GB")), new Point3D(-.9, 2.6, -.7), new Vector3D(-.5, .1, 1.0));
                double[] ys = { 2.5, 1.72, 1.36 };
                for (int i = 0; i < Math.Min(3, nv.Count); i++) { Por(q, new Malha().Caixa(-1.32, ys[i], -.83, -.5, ys[i] + .19, -.75), mAba); Texto(q, "NVMe " + nv[i].GB.ToString("0") + " GB", -1.26, ys[i] + .04, -.745, .11, .7); }
            }
            if (sata.Count > 0)
            {
                // No aquário a parede lateral é das fans, então os SSDs ficam deitados sobre a cobertura da fonte.
                bool deitado = Aquario && (p.FansFrente > 0 || p.Radiador > 0 && p["cooler.pos"] == "frente");
                var q = Nova("ssd", "SSD SATA", sata.Count + " · " + string.Join(", ", sata.Select(k => k.GB.ToString("0") + " GB")), deitado ? new Point3D(.7, 1.2, .7) : new Point3D(1.1, 3.2, -.8), new Vector3D(.55, 0, 1.1));
                if (deitado) for (int i = 0; i < Math.Min(3, sata.Count); i++) { double y = 1.11 + i * .13; Por(q, new Malha().Caixa(.35, y, .2, 1.3, y + .1, .85), mCinza); Texto(q, "SSD " + sata[i].GB.ToString("0") + " GB", .42, y + .015, .855, .075, .8); }
                else for (int i = 0; i < Math.Min(4, sata.Count); i++) { double y = 3.3 - i * .66; Por(q, new Malha().Caixa(.74, y, -.94, 1.52, y + .56, -.84), mCinza); Texto(q, "SSD", .82, y + .28, -.835, .18, .6); Texto(q, sata[i].GB.ToString("0") + " GB", .82, y + .08, -.835, .14, .6, "#8FA0AF"); }
            }
            if (hd.Count > 0)
            {
                var q = Nova("hd", "HD", hd.Count + " · " + string.Join(", ", hd.Select(k => k.GB.ToString("0") + " GB")), new Point3D(.8, .5, .4), new Vector3D(.3, 0, 1.6));
                for (int i = 0; i < Math.Min(3, hd.Count); i++) { double y = .22 + i * .26; Por(q, new Malha().Caixa(.32, y, -.6, 1.3, y + .22, .86), mMetal); Texto(q, "HD " + hd[i].GB.ToString("0") + " GB", .4, y + .04, .865, .14, .8, "#20262C"); }
            }
        }

        void Fonte()
        {
            var q = Nova("fonte", "Fonte", p.TextoFonte, new Point3D(-1.1, .6, .4), new Vector3D(-.2, 0, 1.6));
            Por(q, new Malha().Caixa(-1.9, .1, -.7, -.3, .95, .82), mPreto); Por(q, new Malha().Caixa(-1.8, .28, .82, -.4, .78, .835), mCinza);
            Texto(q, p.FonteW > 0 ? p.FonteW + " W" : "FONTE", -1.7, .42, .84, .26, .9); Texto(q, p["fonte.marca"].ToUpperInvariant(), -1.7, .31, .84, .12, 1.2, "#8FA0AF");
        }

        void Fans()
        {
            if (p.Fans == 0) return;
            var q = Nova("fans", "Fans", p.TextoFans, new Point3D(.6, 2.6, 0), new Vector3D(0, 0, 0)); int k = 0; bool l = p.FansRgb;
            bool radF = p.Radiador > 0 && p["cooler.pos"] == "frente", radT = p.Radiador > 0 && !radF;
            double y0 = p.FansFrente == 3 ? .85 : p.FansFrente == 2 ? 1.5 : 2.1;
            if (!radF && Aquario) for (int i = 0; i < p.FansFrente; i++) Fan(q, Girar(new Vector3D(0, 0, 1), 0, 1.56, y0 + .6 + i * 1.22, -.8), 1.2, l, k++);
            else if (!radF) for (int i = 0; i < p.FansFrente; i++) Fan(q, Girar(new Vector3D(0, 1, 0), -90, 2.05, y0 + .6 + i * 1.22, 0), 1.2, l, k++);
            if (!radT) for (int i = 0; i < p.FansTopo; i++) Fan(q, Girar(new Vector3D(1, 0, 0), 90, -.6 * (p.FansTopo - 1) + i * 1.22 - .05, 4.5, .04), 1.2, l, k++);
            if (p.FansTras > 0) Fan(q, Girar(new Vector3D(0, 1, 0), 90, -2.06, 3.62, .12), 1.2, l, k++);
            for (int i = 0; i < p.FansBaixo; i++) Fan(q, Girar(new Vector3D(1, 0, 0), -90, -1.3 + i * 1.22, 1.24, .05), 1.16, l, k++);
        }

        void Cabos()
        {
            var q = Nova("cabos", "Cabos", p.TextoCabos, new Point3D(.45, 2.6, 0), new Vector3D(1.1, 0, 2.2));
            // Ordem em que os extensores costumam ser usados: placa-mãe, placa de vídeo, processador.
            bool temGpu = d.VramGB >= 2 && (d.Nv == null || d.Nv.LimiteWatts == 0 || d.Nv.LimiteWatts > 75);
            Feixe(q, 0, 10, i => new[] { new Point3D(.72, 2.72 + i * .062, -.93), new Point3D(.74, 2.72 + i * .062, -.62), new Point3D(.6, 2.73 + i * .06, -.5), new Point3D(.46, 2.75 + i * .056, -.66) });
            if (temGpu) { double xg = -1.9 + (d.VramGB >= 11.5 ? 2.2 : 1.75); Feixe(q, 1, 8, i => new[] { new Point3D(.85 + i * .05, 1.12, .1), new Point3D(.8 + i * .045, 1.6, .75), new Point3D(xg + .15 + i * .05, 2.2, .85), new Point3D(xg + i * .055, 2.42, .6), new Point3D(xg + i * .055, 2.36, .46) }); }
            Feixe(q, temGpu ? 2 : 1, 5, i => new[] { new Point3D(-1.6 + i * .06, 4.6, -.92), new Point3D(-1.6 + i * .06, 4.55, -.6), new Point3D(-1.6 + i * .06, 4.4, -.5), new Point3D(-1.6 + i * .06, 4.28, -.7) });
        }
        void Feixe(Peca q, int ordem, int fios, Func<int, Point3D[]> f)
        {
            bool capa = ordem < p.CabosQtd; bool luz = capa && p.Cabos == "rgb";
            if (!capa) { var m = new Malha(); for (int i = 0; i < fios; i++) m.Tubo(Malha.Curva(f(i)), .024, 6); Por(q, m, mEscuro); return; }
            for (int i = 0; i < fios; i++) Por(q, new Malha().Tubo(Malha.Curva(f(i)), .03, 7), luz ? Luz(ordem * 3 + i / 2) : i % 2 == 0 ? mBranco : mAba);
            if (luz) { var c = f(fios / 2)[2]; Halo(q.Brilho, c.X, c.Y, c.Z + .06, .7, ordem * 3); }
        }

        void MontarNotebook()
        {
            var q = Nova("gabinete", "Notebook", (d.PlacaMarca + " " + d.Placa).Trim(), new Point3D(0, 1.5, 0), new Vector3D());
            Por(q, new Malha().Caixa(-1.9, .5, -1.0, 1.9, .68, 1.5), mCinza); Por(q, new Malha().Caixa(-1.85, .68, 1.0, 1.85, .682, 1.45), mAba);
            var t = new Malha(); for (int l = 0; l < 5; l++) for (int c = 0; c < 15; c++) t.Caixa(-1.72 + c * .23, .68, -.55 + l * .25, -1.53 + c * .23, .72, -.35 + l * .25); Por(q, t, mPreto);
            var tl = new Model3DGroup { Transform = Girar(new Vector3D(1, 0, 0), -14, 0, .66, -1.0) }; q.Corpo.Children.Add(tl);
            Por(q, new Malha().Caixa(-1.9, 0, -.06, 1.9, 2.4, .02), mPreto, tl); Por(q, new Malha().Quad(new Point3D(-1.8, .12, .025), new Point3D(1.8, .12, .025), new Point3D(1.8, 2.3, .025), new Point3D(-1.8, 2.3, .025)), new EmissiveMaterial(haloPincel[0]), tl);
            Por(q, new Malha().Caixa(-1.9, .5, 1.5, 1.9, .53, 1.52), Luz(3)); Halo(q.Brilho, 0, .52, 1.53, 1.3, 3);
            Texto(q, d.CpuCurto, -1.4, 2.0, -1.1, .22, 2.8); if (d.Gpu != "") Texto(q, d.GpuCurta, -1.4, 1.6, -1.05, .22, 2.8);
            Nova("cpu", "Processador", d.CpuCurto, new Point3D(-.6, .9, 0), new Vector3D()); Nova("gpu", "Placa de vídeo", d.GpuCurta, new Point3D(.7, .9, 0), new Vector3D());
            Nova("ram", "Memória RAM", d.RamGB.ToString("0") + " GB · " + d.RamMhz + " MHz", new Point3D(0, .9, .6), new Vector3D());
            Nova("ssd", "Discos", string.Join(", ", d.Discos.Where(k => k.Barramento != "USB").Select(k => k.Tipo + " " + k.GB.ToString("0") + " GB")), new Point3D(0, .8, .8), new Vector3D());
        }

        // ---------- movimento ----------
        static Color Hsv(double h, double s, double v)
        {
            h = (h % 1 + 1) % 1 * 6; int i = (int)h; double f = h - i, a = v * (1 - s), b = v * (1 - s * f), c = v * (1 - s * (1 - f));
            double r = i == 0 ? v : i == 1 ? b : i == 2 ? a : i == 3 ? a : i == 4 ? c : v, g = i == 0 ? c : i == 1 ? v : i == 2 ? v : i == 3 ? b : a, z = i == 0 ? a : i == 1 ? a : i == 2 ? c : i == 3 ? v : i == 4 ? v : b;
            return Color.FromRgb((byte)(r * 255), (byte)(g * 255), (byte)(z * 255));
        }
        static Color Esc(Color c, double k) { return Color.FromRgb((byte)Math.Min(255, c.R * k), (byte)Math.Min(255, c.G * k), (byte)Math.Min(255, c.B * k)); }
        Color CorDaFase(int i, double t)
        {
            if (ModoLuz == "temp") { double k = Math.Max(0, Math.Min(1, (temp - 40) / 45)); return Hsv(.5 * (1 - k), .85, .9 + .1 * Math.Sin(t * 2 + i)); }
            if (ModoLuz.StartsWith("#")) { try { return Esc(Cor(ModoLuz), .82 + .18 * Math.Sin(t * 1.6 + i * .5)); } catch (FormatException) { ModoLuz = "arco"; } }
            return Hsv(t * .07 + i / (double)Fases * .7, .85, 1);
        }

        public void Temperatura(double? cpu) { if (cpu.HasValue) temp = cpu.Value; }

        public void Atualizar(double t, double dt)
        {
            for (int i = 0; i < Fases; i++) { var c = CorDaFase(i, t); rgb[i].Color = c; halo[i].Color = Esc(c, .5); halo2[i].Color = Esc(c, .14); }
            luzA.Color = Esc(CorDaFase(1, t), .8); luzB.Color = Esc(CorDaFase(6, t), .7);
            if (!Parado) angulo += dt * (260 + Math.Max(0, temp - 40) * 12);
            foreach (var g in giros) g.Angle = angulo % 360;

            double s = Parado ? 1 : 1 - Math.Exp(-dt * 6);
            abrir += ((Aberto ? 1 : 0) - abrir) * s;
            foreach (var q in Pecas) { var v = q.Abrir * abrir; q.Pos.OffsetX = v.X; q.Pos.OffsetY = v.Y; q.Pos.OffsetZ = v.Z; }
            if (abrir > .02 && raiz.Children.Contains(vidro)) raiz.Children.Remove(vidro); else if (abrir <= .02 && !raiz.Children.Contains(vidro)) raiz.Children.Add(vidro);

            double balanco = tocado || Parado ? 0 : Math.Sin(t * .35) * 9;
            alvo = sel == null ? new Point3D(0, d.Notebook ? 1.5 : 2.25, 0) : sel.Foco + sel.Abrir * abrir;
            double dd = sel == null ? dist + abrir * 2.2 : Math.Min(dist, 8.2);
            yawA += (yaw + balanco - yawA) * s; pitchA += (pitch - pitchA) * s; distA += (dd - distA) * s; alvoA += (alvo - alvoA) * s;
            double y = yawA * Math.PI / 180, pt = pitchA * Math.PI / 180;
            // O campo de visão é horizontal: em áreas largas a câmera se afasta para a altura caber.
            double prop = vp.ActualHeight > 0 ? vp.ActualWidth / vp.ActualHeight : 1, dc = distA * Math.Max(1, prop);
            var dir = new Vector3D(Math.Sin(y) * Math.Cos(pt), Math.Sin(pt), Math.Cos(y) * Math.Cos(pt));
            cam.Position = alvoA + dir * dc; cam.LookDirection = -dir * dc; cam.UpDirection = new Vector3D(0, 1, 0);
        }

        public void Arrastar(double dx, double dy) { tocado = true; yaw = Math.Max(-72, Math.Min(72, yaw - dx * .35)); pitch = Math.Max(-4, Math.Min(55, pitch + dy * .3)); }
        public void Zoom(double k) { dist = Math.Max(6, Math.Min(20, dist * k)); }
        public void Selecionar(string id) { sel = id == null ? null : Pecas.FirstOrDefault(q => q.Id == id); if (sel != null && sel.Id == "gabinete") sel = null; }
        public string Selecionada { get { return sel == null ? null : sel.Id; } }
        public void Reiniciar() { sel = null; tocado = false; yaw = -24; pitch = 9; dist = 12.2; }

        public string Acertar(Point pt)
        {
            string id = null;
            VisualTreeHelper.HitTest(vp, null, r =>
            {
                var h = r as RayMeshGeometry3DHitTestResult; Peca q;
                if (h == null || !donos.TryGetValue(h.ModelHit, out q) || q.Id == "gabinete") return HitTestResultBehavior.Continue;
                id = q.Id; return HitTestResultBehavior.Stop;
            }, new PointHitTestParameters(pt));
            return id;
        }

        // Posição de uma peça na tela, para prender as etiquetas com os dados ao vivo.
        public Point? NaTela(string id)
        {
            var q = Pecas.FirstOrDefault(x => x.Id == id); if (q == null) return null;
            var v = q.Foco + q.Abrir * abrir - cam.Position; var f = cam.LookDirection; f.Normalize();
            var r = Vector3D.CrossProduct(f, cam.UpDirection); r.Normalize(); var u = Vector3D.CrossProduct(r, f);
            double z = Vector3D.DotProduct(v, f); if (z <= .1) return null;
            double k = vp.ActualWidth / 2 / Math.Tan(cam.FieldOfView * Math.PI / 360) / z;
            return new Point(vp.ActualWidth / 2 + Vector3D.DotProduct(v, r) * k, vp.ActualHeight / 2 - Vector3D.DotProduct(v, u) * k);
        }
    }
}
