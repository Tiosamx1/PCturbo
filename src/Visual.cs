using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace PCTurbo
{
    static class Tinta
    {
        public static Brush P(string h) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(h)); b.Freeze(); return b; }
        public static readonly Brush Ciano = P("#38D9E6"), Texto = P("#E6EEF4"), Suave = P("#93A3B1"), Trilha = P("#1C2732"), Ambar = P("#FFB547"), Vermelho = P("#FF5D5D"), Lilas = P("#A78BFA");
        static readonly Typeface F = new Typeface(new FontFamily("Bahnschrift, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
        public static FormattedText T(string t, double tam, Brush b) { return new FormattedText(t, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, F, tam, b); }
    }

    // Medidor em arco feito de segmentos; a cor muda conforme se aproxima do limite.
    class Medidor : FrameworkElement
    {
        double valor; string centro = "...", sub = ""; readonly string nome; readonly double atencao, critico; double nivel;
        public Medidor(string n, double at, double cr) { nome = n; atencao = at; critico = cr; Height = 176; }
        // v: preenchimento 0-100; n: número comparado com os limites de cor.
        public void Definir(double v, double n, string c, string s) { valor = Math.Max(0, Math.Min(100, v)); nivel = n; centro = c; sub = s; InvalidateVisual(); }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, r = Math.Min(w / 2 - 4, 72); var c = new Point(w / 2, 88);
            var cor = nivel >= critico ? Tinta.Vermelho : nivel >= atencao ? Tinta.Ambar : Tinta.Ciano;
            var on = new Pen(cor, 4); var off = new Pen(Tinta.Trilha, 4); on.Freeze(); off.Freeze();
            const int n = 45;
            for (int i = 0; i <= n; i++)
            {
                double a = (135 + 270.0 * i / n) * Math.PI / 180; var d = new Vector(Math.Cos(a), Math.Sin(a));
                dc.DrawLine(i <= valor / 100 * n && valor > 0 ? on : off, c + d * (r - 11), c + d * r);
            }
            Centro(dc, nome, 13, Tinta.Suave, c.X, c.Y - 34); Centro(dc, centro, centro.Length > 7 ? 18 : 27, Tinta.Texto, c.X, c.Y - 15); Centro(dc, sub, 12, Tinta.Suave, c.X, c.Y + 20);
        }
        static void Centro(DrawingContext dc, string t, double tam, Brush b, double x, double y) { var f = Tinta.T(t, tam, b); dc.DrawText(f, new Point(x - f.Width / 2, y)); }
    }

    class Grafico : FrameworkElement
    {
        readonly List<double> a = new List<double>(), b = new List<double>();
        public Grafico() { Height = 150; }
        public void Add(double x, double y) { a.Add(x); b.Add(y); if (a.Count > 90) { a.RemoveAt(0); b.RemoveAt(0); } InvalidateVisual(); }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight - 24; var g = new Pen(Tinta.Trilha, 1); g.Freeze();
            for (int i = 0; i <= 4; i++) { double y = Math.Round(h * i / 4) + .5; dc.DrawLine(g, new Point(34, y), new Point(w, y)); if (i % 2 == 0) dc.DrawText(Tinta.T((100 - i * 25) + "%", 11, Tinta.Suave), new Point(0, Math.Max(0, y - 7))); }
            Serie(dc, b, Tinta.Lilas, w, h); Serie(dc, a, Tinta.Ciano, w, h);
            dc.DrawRectangle(Tinta.Ciano, null, new Rect(34, h + 14, 14, 3)); dc.DrawText(Tinta.T("Processador", 12, Tinta.Suave), new Point(54, h + 8));
            dc.DrawRectangle(Tinta.Lilas, null, new Rect(144, h + 14, 14, 3)); dc.DrawText(Tinta.T("Placa de vídeo", 12, Tinta.Suave), new Point(164, h + 8));
        }
        void Serie(DrawingContext dc, List<double> l, Brush cor, double w, double h)
        {
            if (l.Count < 2) return;
            var g = new StreamGeometry(); double passo = (w - 34) / 89, x0 = w - (l.Count - 1) * passo;
            using (var c = g.Open()) { c.BeginFigure(new Point(x0, h * (1 - l[0] / 100)), false, false); for (int i = 1; i < l.Count; i++) c.LineTo(new Point(x0 + i * passo, h * (1 - l[i] / 100)), true, true); }
            g.Freeze(); var p = new Pen(cor, 2); p.Freeze(); dc.DrawGeometry(null, p, g);
        }
    }
}
