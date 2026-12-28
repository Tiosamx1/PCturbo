using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace PCTurbo
{
    class Achado { public string Nome; public List<string> Fotos; }
    // Uma face do modelo 3D que pode receber a foto da peça. Ideal = largura ÷ altura esperada quando a foto é de frente.
    class Face { public string Id, Rotulo; public double Min, Ideal, Max; public bool Redonda; }
    class PecaReal { public string Id, Rotulo, Pedido, Filtro, Dica; public Face[] Faces; public Func<Perfil, Diagnostico, string> Busca, Para; public bool Detectada; }

    // Fotos ficam numa pasta ao lado do perfil, só neste PC. O perfil guarda qual arquivo veste cada face.
    static class Reais
    {
        static Face F(string id, string r, double a, double i, double b, bool red = false) { return new Face { Id = id, Rotulo = r, Min = a, Ideal = i, Max = b, Redonda = red }; }
        static string Pente(Diagnostico d, int n) { var m = d.Pentes.Select(k => (k.Marca + " " + k.Modelo).Trim()).Distinct().ToList(); return n < m.Count ? m[n] : ""; }
        public static List<PecaReal> Lista(Diagnostico d)
        {
            var l = new List<PecaReal>();
            l.Add(new PecaReal { Id = "placa", Rotulo = "Placa-mãe", Pedido = "placa mae ", Filtro = "^placa.?m[ãa]e", Detectada = true, Faces = new[] { F("placa.frente", "Placa de frente", .72, .8, 1.08) }, Busca = (p, x) => (x.PlacaMarca + " " + x.Placa).Trim(), Para = (p, x) => x.Placa });
            if (d.VramGB >= 2) l.Add(new PecaReal { Id = "gpu", Rotulo = "Placa de vídeo", Pedido = "placa de video ", Filtro = "^placa de v[íi]deo", Detectada = true, Faces = new[] { F("gpu.frente", "Lado das fans", 1.6, 2.2, 3.0), F("gpu.lado", "Lateral, que aparece pelo vidro", 4.0, 5.6, 8.5) }, Busca = (p, x) => (x.GpuMarca + " " + x.GpuCurta).Trim(), Para = (p, x) => x.Gpu });
            for (int i = 0; i < 2; i++) { int k = i; string m = Pente(d, i); if (i == 0 || m != "") l.Add(new PecaReal { Id = i == 0 ? "ram" : "ram2", Rotulo = Pente(d, 1) == "" ? "Memória RAM" : "Memória " + (d.Pentes.Where(q => (q.Marca + " " + q.Modelo).Trim() == m).Select(q => q.Marca).FirstOrDefault() ?? "").Trim(), Pedido = "memoria ", Filtro = "^(kit )?mem[óo]ria", Detectada = true, Faces = new[] { F(i == 0 ? "ram.lado" : "ram2.lado", "Pente de frente", 2.9, 3.7, 4.8) }, Busca = (p, x) => Ram(Pente(x, k)), Para = (p, x) => Pente(x, k) }); }
            l.Add(new PecaReal { Id = "cooler", Rotulo = "Cooler", Pedido = "", Filtro = "cooler", Dica = "Ex.: Rise Mode Gamer Black 240mm ou AMD Wraith Stealth", Faces = new[] { F("cooler.frente", "Tampa redonda, vista de frente", .9, 1, 1.1, true) }, Busca = (p, x) => p.Cooler == "padrao" ? (x.CpuCurto.Contains("Ryzen") ? "cooler AMD Wraith Stealth" : "cooler Intel original") : p["cooler.marca"] == "" ? "" : (p.Radiador > 0 ? "water cooler " + p["cooler.marca"] + " " + p.Radiador * 120 + "mm" : "air cooler " + p["cooler.marca"]) });
            l.Add(new PecaReal { Id = "fans", Rotulo = "Fans", Pedido = "", Filtro = "fan|ventoinha", Dica = "Ex.: Rise Mode Energy 120mm", Faces = new[] { F("fans.frente", "Uma fan de frente", .92, 1, 1.09) }, Busca = (p, x) => p["fans.marca"] == "" ? "" : "fan " + p["fans.marca"] + " 120mm" });
            l.Add(new PecaReal { Id = "fonte", Rotulo = "Fonte", Pedido = "", Filtro = "^fonte", Dica = "Ex.: Corsair CX650", Faces = new[] { F("fonte.lado", "Lateral com o nome", 1.35, 1.5, 2.1) }, Busca = (p, x) => p["fonte.marca"] == "" ? "" : "fonte " + p["fonte.marca"] + (p.FonteW > 0 && !p["fonte.marca"].Contains(p.FonteW.ToString()) ? " " + p.FonteW + "W" : "") });
            l.Add(new PecaReal { Id = "gab", Rotulo = "Gabinete", Pedido = "", Filtro = "^gabinete", Dica = "Ex.: Rise Mode Galaxy Glass", Faces = new[] { F("gab.frente", "Frente do gabinete", .36, .47, .62) }, Busca = (p, x) => p["gab.marca"] == "" ? "" : "gabinete " + p["gab.marca"] });
            return l;
        }
        // O código do fabricante quase nunca aparece no nome do anúncio; a linha e a marca aparecem.
        static string Ram(string s) { return Regex.Replace(s, @"\b(KF|JHD|CM|F4|BL|HX|CT)[\w/.-]*\d[\w/.-]*", "", RegexOptions.IgnoreCase).Trim(); }

        // ---------- busca ----------
        public static string Limpo(string s)
        {
            var b = new System.Text.StringBuilder(); foreach (char c in s.Normalize(System.Text.NormalizationForm.FormD)) if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark) b.Append(char.ToLowerInvariant(c));
            return Regex.Replace(b.ToString(), "[^a-z0-9]+", " ").Trim();
        }
        static readonly HashSet<string> vagas = new HashSet<string>("placa mae de video memoria ram cooler water air fan fonte gabinete gamer rgb argb preto branco com e para 120mm 240mm 360mm geforce nvidia radeon amd intel ddr4 ddr5 ii".Split(' '));
        public static double Semelhanca(string pedido, string nome) { var n = new HashSet<string>(Limpo(nome).Split(' ')); string junto = Limpo(nome).Replace(" ", ""); var t = Limpo(pedido).Split(' ').Where(x => x != "").Distinct().ToList(); double a = 0, b = 0; foreach (var x in t) { double v = vagas.Contains(x) ? .3 : 1; b += v; if (n.Contains(x) || x.Length > 3 && junto.Contains(x)) a += v; } return b == 0 ? 0 : a / b; }
        public static List<Achado> Buscar(PecaReal q, string texto)
        {
            string pedido = Limpo(texto); if (pedido.Length < 2) return new List<Achado>(); string f = Limpo(q.Pedido); if (f != "" && !pedido.Contains(f)) pedido = f + " " + pedido;
            string gpu = q.Id == "gpu" ? Catalogo.Gpu(texto) : "";
            // Se a busca completa não acha nada, tenta com menos palavras.
            var pals = pedido.Split(' '); var tent = new List<string> { pedido }; if (f != "" && pedido.StartsWith(f + " ")) tent.Add(pedido.Substring(f.Length + 1)); if (pals.Length > 3) tent.Add(string.Join(" ", pals.Take(pals.Length - 1))); if (gpu != "") tent.Add(f + " " + Regex.Replace(gpu, @"^(rtx|gtx|rx|arc)([ab]?\d+)", "$1 $2 ").Trim());
            var tudo = new List<Achado>(); foreach (var x in tent.Distinct()) { tudo.AddRange(Loja.Vitrine(x.Replace(' ', '-'))); if (tudo.Any(a => Regex.IsMatch(a.Nome, q.Filtro, RegexOptions.IgnoreCase) && Semelhanca(texto, a.Nome) >= .6)) break; }
            return tudo.GroupBy(a => a.Nome).Select(g => g.First()).Where(a => Regex.IsMatch(a.Nome, q.Filtro, RegexOptions.IgnoreCase) && (q.Id == "cooler" || !Regex.IsMatch(a.Nome, "processador", RegexOptions.IgnoreCase)) && !Regex.IsMatch(a.Nome, @"\bpc gamer|kit upgrade|suporte", RegexOptions.IgnoreCase) && (q.Id != "fans" || !Regex.IsMatch(a.Nome, "water cooler|gabinete", RegexOptions.IgnoreCase)))
                .Select((a, i) => new { a, n = Semelhanca(texto, a.Nome) + (gpu != "" && Catalogo.Gpu(a.Nome) == gpu ? 1 : 0) - (Regex.IsMatch(a.Nome, @" \+ |^cooler.*processador amd ryzen", RegexOptions.IgnoreCase) ? 1 : 0) - i * .002 }).OrderByDescending(x => x.n).Select(x => x.a).Take(12).ToList();
        }
        // Só escolhe sozinho quando o modelo bate: numa busca vaga quem decide é a pessoa.
        public static Achado Certo(PecaReal q, string texto, List<Achado> l)
        {
            var a = l.FirstOrDefault(); if (a == null) return null; if (q.Id == "gpu" && Catalogo.Gpu(a.Nome) != Catalogo.Gpu(texto)) return null;
            var fortes = Limpo(texto).Split(' ').Where(x => !vagas.Contains(x)).ToList(); return fortes.Count >= 2 && (q.Id != "placa" && q.Id != "gpu" || fortes.All(x => Limpo(a.Nome).Replace(" ", "").Contains(x))) && Semelhanca(texto, a.Nome) >= .8 && (q.Detectada || fortes.Any(x => x.Any(char.IsDigit)) || fortes.Count >= 3) ? a : null;
        }
        // Imagens ficam fora do controle do .NET e só saem depois da segunda passada. Chamar fora da tela, para não travar a animação.
        public static void Liberar() { System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect(); }
        // Só baixa imagens do servidor de fotos da loja.
        public static byte[] Baixar(string url)
        {
            if (!url.StartsWith("https://images.kabum.com.br/")) throw new InvalidOperationException("endereço de foto inesperado"); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            var q = (HttpWebRequest)WebRequest.Create(url); q.UserAgent = "PCTurbo"; q.Timeout = 15000; q.ReadWriteTimeout = 15000; q.AllowAutoRedirect = false; q.ServicePoint.ConnectionLimit = 8;
            using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) using (var m = new MemoryStream()) { var b = new byte[32768]; int k; while ((k = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, k); if (m.Length > 12000000) throw new InvalidDataException("foto grande demais"); } return m.ToArray(); }
        }
        public static BitmapSource Abrir(byte[] b, int larg = 0)
        {
            var i = new BitmapImage(); i.BeginInit(); i.CacheOption = BitmapCacheOption.OnLoad; i.StreamSource = new MemoryStream(b); if (larg > 0) i.DecodePixelWidth = larg; i.EndInit(); i.Freeze(); return i;
        }
        public static List<T> EmParalelo<A, T>(IList<A> l, Func<A, T> f) where T : class
        {
            var r = new T[l.Count]; int n = -1; var ts = Enumerable.Range(0, Math.Min(4, l.Count)).Select(_ => new Thread(() => { int i; while ((i = Interlocked.Increment(ref n)) < l.Count) try { r[i] = f(l[i]); } catch (Exception) { } }) { IsBackground = true }).ToList();
            foreach (var t in ts) t.Start(); foreach (var t in ts) t.Join(); return r.Where(x => x != null).ToList();
        }

        // ---------- recorte ----------
        public class Img { public int W, H; public byte[] P; public bool[] Fundo; }
        public static Img Ler(BitmapSource s)
        {
            double k = Math.Min(1, 1200.0 / Math.Max(s.PixelWidth, s.PixelHeight)); if (k < 1) s = new TransformedBitmap(s, new ScaleTransform(k, k));
            var c = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); var i = new Img { W = c.PixelWidth, H = c.PixelHeight }; i.P = new byte[i.W * i.H * 4]; c.CopyPixels(i.P, i.W * 4, 0);
            // Fundo = claro ou transparente e ligado à borda da foto. O branco de dentro da peça fica.
            i.Fundo = new bool[i.W * i.H]; var fila = new Stack<int>(); Action<int> ver = n => { if (i.Fundo[n]) return; int q = n * 4; if (i.P[q + 3] < 40 || Math.Min(i.P[q], Math.Min(i.P[q + 1], i.P[q + 2])) >= 236) { i.Fundo[n] = true; fila.Push(n); } };
            for (int x = 0; x < i.W; x++) { ver(x); ver((i.H - 1) * i.W + x); } for (int y = 0; y < i.H; y++) { ver(y * i.W); ver(y * i.W + i.W - 1); }
            while (fila.Count > 0) { int n = fila.Pop(), x = n % i.W; if (x > 0) ver(n - 1); if (x < i.W - 1) ver(n + 1); if (n >= i.W) ver(n - i.W); if (n < i.W * (i.H - 1)) ver(n + i.W); }
            return i;
        }
        // Acha a peça na foto e dá uma nota: alta se ela está de frente, na proporção da face. Abaixo de zero = não serve.
        public static double Recortar(Img i, Face f, out Int32Rect r)
        {
            int x0 = 0, x1 = i.W, y0 = 0, y1 = i.H; double corte = f.Redonda ? .2 : f.Id == "fonte.lado" ? .8 : .6;
            Func<int, int> col = x => { int n = 0; for (int y = y0; y < y1; y++) if (!i.Fundo[y * i.W + x]) n++; return n; }; Func<int, int> lin = y => { int n = 0; for (int x = x0; x < x1; x++) if (!i.Fundo[y * i.W + x]) n++; return n; };
            for (int v = 0; v < 2; v++)
            {
                double c = v == 0 ? 0 : corte; // primeiro tira o vazio; depois cabos, pinos e suportes que sobram para fora
                while (x0 < x1 - 8 && col(x0) <= (y1 - y0) * c) x0++; while (x1 > x0 + 8 && col(x1 - 1) <= (y1 - y0) * c) x1--; while (y0 < y1 - 8 && lin(y0) <= (x1 - x0) * c) y0++; while (y1 > y0 + 8 && lin(y1 - 1) <= (x1 - x0) * c) y1--;
            }
            r = new Int32Rect(x0, y0, x1 - x0, y1 - y0); double prop = (double)r.Width / r.Height; if (r.Width < 60 || r.Height < 30 || prop < f.Min || prop > f.Max) return -1;
            double cheio = 0, soma = 0, quad = 0; int tot = r.Width * r.Height; for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) { int n = y * i.W + x; if (!i.Fundo[n]) cheio++; double l = (i.P[n * 4] + i.P[n * 4 + 1] + i.P[n * 4 + 2]) / 765.0; soma += l; quad += l * l; }
            cheio /= tot; double det = Math.Sqrt(Math.Max(0, quad / tot - soma / tot * soma / tot)); if (det < (f.Id == "fonte.lado" ? .02 : .035)) return -1; // lateral lisa, sem nada
            // Peça inclinada deixa cantos vazios no retângulo.
            double canto = 1; int cx = Math.Max(3, r.Width / 12), cy = Math.Max(3, r.Height / 12); if (!f.Redonda) foreach (int sx in new[] { x0, x1 - cx }) foreach (int sy in new[] { y0, y1 - cy }) { int n = 0; for (int y = sy; y < sy + cy; y++) for (int x = sx; x < sx + cx; x++) if (!i.Fundo[y * i.W + x]) n++; canto = Math.Min(canto, (double)n / (cx * cy)); }
            double alvo = f.Redonda ? Math.PI / 4 : 1; if (f.Redonda ? Math.Abs(cheio - alvo) > .09 : cheio < .88) return -1; if (!f.Redonda && canto < (f.Id == "fans.frente" ? .2 : .45)) return -1;
            // A traseira da fonte é cheia de furos; a lateral com o nome é quase lisa.
            double furos = 0; if (f.Id == "fonte.lado") { int n = 0; for (int y = y0 + 2; y < y1; y += 2) for (int x = x0 + 4; x < x1; x += 2) { n++; if (Math.Abs(i.P[(y * i.W + x) * 4 + 1] - i.P[(y * i.W + x - 4) * 4 + 1]) > 22) furos++; } furos /= n; furos = furos < .012 ? .15 : Math.Min(.6, Math.Max(0, furos - .1) * 4); }
            return 1 - furos - Math.Abs(cheio - alvo) - Math.Abs(Math.Log(prop / f.Ideal)) * .8 + (f.Redonda ? 0 : canto * .3);
        }
        // Grava a face: recorta, gira e troca o fundo branco pela cor escura do modelo.
        public static void Gravar(string arq, Img i, Int32Rect r, int giro)
        {
            int w = r.Width, h = r.Height; var o = new byte[w * h * 4];
            for (int y = 0; y < h; y++) for (int x = 0; x < w; x++)
                {
                    int n = (y + r.Y) * i.W + x + r.X, k = (y * w + x) * 4; bool f = false; // 2 pontos em volta do fundo também saem, senão fica um contorno branco
                    for (int dy = -2; dy <= 2 && !f; dy++) for (int dx = -2; dx <= 2 && !f; dx++) { int a = x + r.X + dx, b = y + r.Y + dy; if (a >= 0 && b >= 0 && a < i.W && b < i.H && i.Fundo[b * i.W + a]) f = true; }
                    if (f) { o[k] = 0x1D; o[k + 1] = 0x18; o[k + 2] = 0x15; } else { o[k] = i.P[n * 4]; o[k + 1] = i.P[n * 4 + 1]; o[k + 2] = i.P[n * 4 + 2]; } o[k + 3] = 255;
                }
            BitmapSource s = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, o, w * 4); if (giro != 0) s = new TransformedBitmap(s, new RotateTransform(giro));
            Directory.CreateDirectory(Path.GetDirectoryName(arq)); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(s)); using (var z = File.Create(arq)) p.Save(z);
        }
        // Na lateral da placa de vídeo, o suporte de metal é a ponta mais clara. No PC ele fica à esquerda, na traseira do gabinete.
        public static int Giro(Img i, Int32Rect r, Face f)
        {
            if (f.Id != "gpu.lado") return 0; int l = Math.Max(3, r.Width / 16); Func<int, double> claro = x0 => { double s = 0; for (int y = r.Y; y < r.Y + r.Height; y++) for (int x = x0; x < x0 + l; x++) { int n = (y * i.W + x) * 4; s += i.P[n] + i.P[n + 1] + i.P[n + 2]; } return s; };
            return claro(r.X + r.Width - l) > claro(r.X) ? 180 : 0;
        }
        static BitmapSource Pedaco(Img i, Int32Rect r) { return new CroppedBitmap(BitmapSource.Create(i.W, i.H, 96, 96, PixelFormats.Bgra32, null, i.P, i.W * 4), r); }
        // Escolhe a melhor foto para a face. Devolve o índice, ou -1.
        public static int Melhor(List<Img> l, Face f, out Int32Rect r) { int m = -1; double nota = 0; r = new Int32Rect(); for (int i = 0; i < l.Count; i++) { Int32Rect q; double n = Recortar(l[i], f, out q) - i * .015; if (n > -.5 && f.Id == "gpu.frente" && Achar(Pedaco(l[i], q), 3).Count > 0) n += .6; /* a traseira da placa também é um retângulo: prefere a foto com hélices */ if (n > nota) { nota = n; m = i; r = q; } } return m; }

        public static string Curto(string nome)
        {
            string s = nome.Split(new[] { ',', '|' })[0]; s = Regex.Replace(s, @"\s+-\s.*$", ""); s = Regex.Replace(s, @"^(kit\s+)?(com\s+\d+\s+unidades\s+)?((water|air|cooler|fan|ventoinha|fonte|gabinete|gamer|para|processador|kit|com|\d unidades|unidades|\d+)\s+)+", "", RegexOptions.IgnoreCase).Trim(); return s.Length > 40 ? s.Substring(0, 40).Trim() : s;
        }
        // O nome do anúncio também responde perguntas do setup.
        public static void Aprender(PecaReal q, string nome, Perfil p)
        {
            Func<string, bool> tem = r => Regex.IsMatch(nome, r, RegexOptions.IgnoreCase); string rgb = tem("rgb|led") ? "sim" : "nao";
            if (q.Id == "cooler") { var m = Regex.Match(nome, @"\b(120|240|280|360)\s*mm", RegexOptions.IgnoreCase); if (tem("water|watercooler|liquid")) { if (m.Success) p["cooler"] = "wc" + (m.Groups[1].Value == "280" ? "240" : m.Groups[1].Value); } else p["cooler"] = tem("wraith|box|original|stealth|spire|prism") ? "padrao" : "torre"; p["cooler.marca"] = Curto(nome); }
            if (q.Id == "fans") { p["fans.marca"] = Curto(nome); p["fans.rgb"] = rgb; }
            if (q.Id == "fonte") { p["fonte.marca"] = Curto(nome); var m = Regex.Match(nome, @"\b(\d{3,4})\s*W\b", RegexOptions.IgnoreCase); if (m.Success) p["fonte.w"] = m.Groups[1].Value; }
            if (q.Id == "gab") { p["gab.marca"] = Curto(nome); p["gab.cor"] = tem(@"\b(branco|white|branca)\b") ? "branco" : "preto"; if (tem("aqu[áa]rio|front(al)?( e lateral)? em vidro|lateral e front(al)?|panor[âa]mic")) p["gab.tipo"] = "aquario"; else if (tem("mesh|malha|airflow")) p["gab.tipo"] = "malha"; }
            if (q.Id.StartsWith("ram") && rgb == "sim") p["ram.rgb"] = "sim";
        }

        // ---------- hélices ----------
        // U, V = centro e Ru, Rv = raio, em fração da foto.
        public class Helice { public double U, V, Ru, Rv, Nota; }
        static readonly Dictionary<string, List<Helice>> helices = new Dictionary<string, List<Helice>>();
        // Acha as hélices pela repetição das pás: em volta do centro certo, a luz sobe e desce de 5 a 13 vezes por volta, por igual.
        public static List<Helice> Helices(string arq, int max)
        {
            List<Helice> r; if (helices.TryGetValue(arq + max, out r)) return r;
            try { r = Achar(Abrir(File.ReadAllBytes(arq)), max); } catch (IOException) { } catch (NotSupportedException) { } catch (UnauthorizedAccessException) { }
            return helices[arq + max] = r ?? new List<Helice>();
        }
        static List<Helice> Achar(BitmapSource s, int max)
        {
            var r = new List<Helice>();
            {
                double k = 130.0 / s.PixelHeight; if (k < 1) s = new TransformedBitmap(s, new ScaleTransform(k, k));
                var c = new FormatConvertedBitmap(s, PixelFormats.Gray8, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var p = new byte[w * h]; c.CopyPixels(p, w, 0);
                const int A = 48; var co = new double[A]; var si = new double[A]; for (int i = 0; i < A; i++) { co[i] = Math.Cos(2 * Math.PI * i / A); si[i] = Math.Sin(2 * Math.PI * i / A); }
                var v = new double[A]; Func<double, double, double, double[]> anel = (x, y, ra) =>
                {
                    // força de cada repetição (5 a 13) e, na posição 0, a variação total
                    double m = 0; for (int i = 0; i < A; i++) { int a = Math.Max(0, Math.Min(w - 1, (int)(x + ra * co[i] + .5))), b = Math.Max(0, Math.Min(h - 1, (int)(y + ra * si[i] + .5))); v[i] = Math.Sqrt(p[b * w + a]); m += v[i]; }
                    m /= A; var o = new double[14]; for (int i = 0; i < A; i++) o[0] += (v[i] - m) * (v[i] - m) / A;
                    for (int n = 1; n <= 13; n++) { if (n == 4) continue; double a = 0, b = 0; for (int i = 0; i < A; i++) { int j = i * n % A; a += (v[i] - m) * co[j]; b += (v[i] - m) * si[j]; } double f = 2 * (a * a + b * b) / A / A; if (n < 4) o[0] -= f; else o[n] = f; } return o; /* o que varia só 1 a 3 vezes por volta é reflexo de luz */
                };
                double[] fr = { .45, .55, .65, .75, .85 }; int vez = 0;
                Func<double, double, double, double[]> nota = (x, y, ra) => { var t = new double[14]; foreach (double f in fr) { var o = anel(x, y, ra * f); for (int n = 0; n < 14; n++) t[n] += o[n] / (o[0] + .15); } int q = 5; for (int n = 6; n <= 13; n++) if (t[n] > t[q]) q = n; return new[] { t[q] / fr.Length, q }; };
                var cand = new List<double[]>(); double r0 = max > 1 ? h * .38 : h * .4;
                for (double y = h * .3; y <= h * .72; y += 2) for (double x = max > 1 ? h * .35 : w * .35; x <= (max > 1 ? w - h * .35 : w * .65); x += 2) cand.Add(new[] { nota(x, y, r0)[0], x, y });
                foreach (var q in cand.OrderByDescending(z => z[0]))
                {
                    if (r.Count == max || ++vez > 4000 || q[0] < .45 && r.Count == 0) break; if (r.Any(z => Math.Abs(z.U * w - q[1]) < h * .7)) continue; if (r.Count > 0 && (q[0] < r[0].Nota * .55 || Math.Abs(r[0].V * h - q[2]) > h * .12)) continue;
                    double mx = q[1], my = q[2], mn = 0; for (double y = q[2] - 2; y <= q[2] + 2; y += .5) for (double x = q[1] - 2; x <= q[1] + 2; x += .5) { double n = nota(x, y, r0)[0]; if (n > mn) { mn = n; mx = x; my = y; } }
                    // o raio vai até onde as pás somem
                    int pas = (int)nota(mx, my, r0)[1]; double raio = r0 * .7, bom = 0; for (double ra = h * .2; ra < h * .5; ra += 1) { var o = anel(mx, my, ra); double f = o[pas] / (o[0] + .15); bom = Math.Max(bom, f); if (f > bom * .4 && ra - raio < h * .06) raio = Math.Max(raio, ra); }
                    r.Add(new Helice { U = mx / w, V = my / h, Ru = raio / w, Rv = raio / h, Nota = mn });
                }
                // Fans da mesma placa têm o mesmo tamanho. Se só uma apareceu, a outra está do lado oposto.
                if (max > 1 && r.Count == 1 && Math.Abs(r[0].U - .5) > r[0].Ru) r.Add(new Helice { U = 1 - r[0].U, V = r[0].V, Ru = r[0].Ru, Rv = r[0].Rv, Nota = 0 });
                double ru = r.Select(z => z.Ru).DefaultIfEmpty(0).Min(), rv = r.Select(z => z.Rv).DefaultIfEmpty(0).Min(); foreach (var z in r) { z.Ru = ru; z.Rv = rv; }
            }
            return r;
        }

        // ---------- pinceis para a cena ----------
        static readonly Dictionary<string, ImageBrush[]> cache = new Dictionary<string, ImageBrush[]>();
        // [0] = foto inteira ou só a parte apagada; [1] = só a parte acesa, em cinza, para o app pintar com a cor da luz.
        public static ImageBrush[] Pinceis(string arq, bool luz, out double prop)
        {
            prop = 1; ImageBrush[] r; string ch = arq + "|" + luz;
            if (!cache.TryGetValue(ch, out r))
            {
                try
                {
                    var s = Abrir(File.ReadAllBytes(arq)); double k = Math.Min(1, 900.0 / Math.Max(s.PixelWidth, s.PixelHeight)); if (k < 1) s = new TransformedBitmap(s, new ScaleTransform(k, k));
                    if (!luz) r = new[] { P(s), null };
                    else
                    {
                        var c = new FormatConvertedBitmap(s, PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var a = new byte[w * h * 4]; c.CopyPixels(a, w * 4, 0); var b = new byte[a.Length];
                        for (int i = 0; i < a.Length; i += 4)
                        {
                            double mx = Math.Max(a[i], Math.Max(a[i + 1], a[i + 2])), mn = Math.Min(a[i], Math.Min(a[i + 1], a[i + 2])), sat = mx < 1 ? 0 : (mx - mn) / mx, q = Math.Max(0, Math.Min(1, (sat - .18) / .3)) * Math.Max(0, Math.Min(1, (mx - 60) / 70));
                            byte v = (byte)(mx * q); b[i] = b[i + 1] = b[i + 2] = v; b[i + 3] = 255; for (int j = 0; j < 3; j++) a[i + j] = (byte)(a[i + j] * (1 - q) + mn * .25 * q);
                        }
                        r = new[] { P(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, a, w * 4)), P(BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, b, w * 4)) };
                    }
                    foreach (var velha in cache.Keys.Where(z => !z.StartsWith(arq + "|") && Path.GetFileName(z.Split('|')[0]).Split('-')[0] == Path.GetFileName(arq).Split('-')[0]).ToList()) cache.Remove(velha); // a foto trocada sai da memória
                    cache[ch] = r;
                }
                catch (IOException) { return null; } catch (NotSupportedException) { return null; } catch (FileFormatException) { return null; } catch (UnauthorizedAccessException) { return null; }
            }
            var im = (BitmapSource)r[0].ImageSource; prop = (double)im.PixelWidth / im.PixelHeight; return r;
        }
        // Coordenadas absolutas: sem isso o WPF estica a foto inteira em cada pedacinho da peça.
        public static ImageBrush P(BitmapSource s) { { if (s.Format != PixelFormats.Pbgra32) s = new FormatConvertedBitmap(s, PixelFormats.Pbgra32, null, 0); var a = new byte[s.PixelWidth * s.PixelHeight * 4]; s.CopyPixels(a, s.PixelWidth * 4, 0); s = BitmapSource.Create(s.PixelWidth, s.PixelHeight, 96, 96, PixelFormats.Pbgra32, null, a, s.PixelWidth * 4); } s.Freeze(); var b = new ImageBrush(s) { ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 1, 1), Stretch = Stretch.Fill, TileMode = TileMode.Tile }; /* com Tile a placa de vídeo usa a imagem direto */ RenderOptions.SetBitmapScalingMode(b, BitmapScalingMode.HighQuality); b.Freeze(); return b; }
    }

    // Tela "Peças reais" do assistente.
    class EscolhaReal
    {
        readonly Window w; readonly Perfil p; readonly Diagnostico d; readonly StackPanel onde; readonly Action mudou; readonly List<PecaReal> pecas; PecaReal q; bool morto;
        readonly Dictionary<string, List<byte[]>> fotos = new Dictionary<string, List<byte[]>>(); // guarda o arquivo compactado; aberta, cada foto ocuparia uns 6 MB
        Reais.Img Aberta(int n) { return Reais.Ler(Reais.Abrir(fotos[q.Id][n])); }
         readonly Dictionary<string, List<Achado>> achados = new Dictionary<string, List<Achado>>(); readonly Dictionary<string, List<BitmapSource>> minis = new Dictionary<string, List<BitmapSource>>(), miniFotos = new Dictionary<string, List<BitmapSource>>();
        readonly Dictionary<string, string> texto = new Dictionary<string, string>(); string aviso = "", ajustar = ""; int fotoAjuste; public bool Ocupado { get; private set; }
        public EscolhaReal(Window win, Perfil perfil, Diagnostico diag, StackPanel em, Action aoMudar) { w = win; p = perfil; d = diag; onde = em; mudou = aoMudar; pecas = Reais.Lista(d); q = pecas[0]; foreach (var x in pecas) texto[x.Id] = p["real." + x.Id] != "" ? p["real." + x.Id] : x.Busca(p, d); }
        public void Fechar() { morto = true; }
        TextBlock Tx(string s, Brush c = null, double tam = 14, bool forte = false) { return new TextBlock { Text = s, Foreground = c ?? Tinta.Texto, FontSize = tam, FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }; }
        Button Bt(string s, Action f, bool pr = false) { var b = new Button { Content = s, IsEnabled = !Ocupado, Margin = new Thickness(0, 0, 8, 8) }; if (pr) b.Style = (Style)w.FindResource("Principal"); b.Click += (o, e) => f(); return b; }
        void Fundo<T>(Func<T> f, Action<T> depois)
        {
            Ocupado = true; Desenhar();
            new Thread(() => { T r = default(T); Exception x = null; try { r = f(); } catch (Exception e) { x = e; } w.Dispatcher.BeginInvoke(new Action(() => { Ocupado = false; if (morto) return; if (x != null) aviso = "Não deu certo: " + x.Message.Trim(); else depois(r); Desenhar(); })); }) { IsBackground = true }.Start();
        }
        bool Vestida(PecaReal x) { return x.Faces.Any(f => p.Foto(f.Id) != null); }

        public void Desenhar()
        {
            onde.Children.Clear();
            var s = Tx("Procure cada peça pelo nome e escolha a igual ou a mais parecida. O app veste o modelo em 3D com a foto dela.", Tinta.Suave); s.Margin = new Thickness(0, 0, 0, 12); onde.Children.Add(s);
            var a = new WrapPanel(); a.Children.Add(Bt("Buscar minhas peças", Tudo, !pecas.Any(Vestida))); onde.Children.Add(a);
            var n = new WrapPanel { Margin = new Thickness(0, 4, 0, 8) };
            foreach (var x in pecas) { var k = x; var r = new RadioButton { Content = x.Rotulo + (Vestida(x) ? "  ✓" : ""), GroupName = "PecaReal", IsChecked = x == q, IsEnabled = !Ocupado, Style = (Style)w.FindResource("Chip"), Margin = new Thickness(0, 0, 6, 6) }; r.Checked += (o, e) => { q = k; aviso = ""; ajustar = ""; Desenhar(); }; n.Children.Add(r); } onde.Children.Add(n);
            var t = new TextBox { Text = texto[q.Id], MaxLength = 80, Width = 380, Margin = new Thickness(0, 0, 8, 8), IsEnabled = !Ocupado }; System.Windows.Automation.AutomationProperties.SetName(t, "Marca e modelo: " + q.Rotulo); t.TextChanged += (o, e) => texto[q.Id] = t.Text; t.KeyDown += (o, e) => { if (e.Key == Key.Enter) { e.Handled = true; Procurar(); } };
            var l = new WrapPanel(); l.Children.Add(t); l.Children.Add(Bt("Procurar", Procurar)); l.Children.Add(Bt("Usar foto minha", Minha)); if (Vestida(q)) l.Children.Add(Bt("Tirar foto", () => { foreach (var f in q.Faces) p["foto." + f.Id] = ""; aviso = ""; mudou(); Desenhar(); })); onde.Children.Add(l);
            if (!string.IsNullOrEmpty(q.Dica) && texto[q.Id] == "") onde.Children.Add(Tx(q.Dica, Tinta.Suave, 13)); if (Ocupado) onde.Children.Add(Tx("Procurando...", Tinta.Ciano)); else if (aviso != "") onde.Children.Add(Tx(aviso, Tinta.Ciano));
            if (Ocupado) return; if (ajustar != "") { Ajuste(q.Faces.First(f => f.Id == ajustar)); return; }
            List<BitmapSource> mf; if (miniFotos.TryGetValue(q.Id, out mf)) foreach (var f in q.Faces)
                {
                    var fc = f; var h = Tx(f.Rotulo, null, 14, true); h.Margin = new Thickness(0, 14, 0, 4); onde.Children.Add(h); onde.Children.Add(Tx(p.Foto(f.Id) != null ? "Para trocar, clique em outra foto." : "Não achei uma foto de frente. Clique na melhor e marque a peça.", Tinta.Suave, 13));
                    var g = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; for (int i = 0; i < mf.Count; i++) { int k = i; g.Children.Add(Mini(mf[i], 74, "Foto " + (i + 1) + ", " + f.Rotulo, p["foto." + f.Id + ".n"] == i.ToString() && p.Foto(f.Id) != null, () => Usar(fc, k))); } onde.Children.Add(g); if (p.Foto(f.Id) != null) { var b = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) }; b.Children.Add(Bt("Ajustar recorte", () => { ajustar = fc.Id; fotoAjuste = Math.Min(mf.Count - 1, p.Num("foto." + fc.Id + ".n", 99)); Desenhar(); })); b.Children.Add(Bt("Virar", () => Virar(fc))); onde.Children.Add(b); }
                }
            List<Achado> ac; if (!achados.TryGetValue(q.Id, out ac)) return; var tt = Tx(ac.Count == 0 ? "Nada encontrado. Tente só a marca e o modelo, ou use uma foto sua." : "Escolha a sua peça", null, 14, true); tt.Margin = new Thickness(0, 16, 0, 8); onde.Children.Add(tt); var w2 = new WrapPanel(); onde.Children.Add(w2);
            for (int i = 0; i < ac.Count; i++)
            {
                var x = ac[i]; var c = new StackPanel { Width = 128 }; if (minis[q.Id][i] != null) c.Children.Add(new Border { Background = Brushes.White, CornerRadius = new CornerRadius(3), Child = new Image { Source = minis[q.Id][i], Height = 100, Margin = new Thickness(4) } }); var nt = Tx(x.Nome, null, 12); nt.MaxHeight = 50; nt.TextTrimming = TextTrimming.CharacterEllipsis; nt.Margin = new Thickness(0, 6, 0, 0); c.Children.Add(nt);
                var b = Bt("", () => Fundo(() => Vestir(q, x), r => aviso = r)); b.Content = c; b.ToolTip = x.Nome; b.Padding = new Thickness(8); if (p["real." + q.Id] == x.Nome) b.BorderBrush = Tinta.Ciano; System.Windows.Automation.AutomationProperties.SetName(b, x.Nome); w2.Children.Add(b);
            }
        }
        Button Mini(BitmapSource s, double alt, string nome, bool on, Action f) { var b = Bt("", f); b.Content = new Border { Background = Brushes.White, Child = new Image { Source = s, Height = alt, Width = alt } }; b.Padding = new Thickness(3); b.Margin = new Thickness(0, 0, 6, 6); if (on) { b.BorderBrush = Tinta.Ciano; b.BorderThickness = new Thickness(2); } System.Windows.Automation.AutomationProperties.SetName(b, nome); return b; }

        List<Achado> Achar(PecaReal x) { var l = Reais.Buscar(x, texto[x.Id]); var m = new BitmapSource[l.Count]; Reais.EmParalelo(Enumerable.Range(0, l.Count).ToList(), i => { m[i] = Reais.Abrir(Reais.Baixar(l[i].Fotos[0].Replace("_gg.", "_m.")), 220); return ""; }); lock (minis) { minis[x.Id] = m.ToList(); achados[x.Id] = l; } return l; }
        void Procurar() { var x = q; if (Reais.Limpo(texto[x.Id]).Length < 2) { aviso = "Escreva a marca e o modelo."; Desenhar(); return; } ajustar = ""; Fundo(() => Achar(x), l => aviso = ""); }
        // Baixa as fotos do anúncio e escolhe sozinho a que está de frente para cada face.
        string Vestir(PecaReal x, Achado a)
        {
            var bs = Reais.EmParalelo(a.Fotos.Take(12).ToList(), u => { var b = Reais.Baixar(u); Reais.Abrir(b, 32); return b; }); if (bs.Count == 0) throw new InvalidOperationException("as fotos não abriram");
            int ok = Aplicar(x, bs); w.Dispatcher.Invoke(new Action(() => { p["real." + x.Id] = a.Nome; Reais.Aprender(x, a.Nome, p); }));
            return ok == x.Faces.Length ? "Pronto. Confira no PC ao lado." : ok > 0 ? "Vesti uma parte. A outra não tinha foto de frente: escolha abaixo." : "Achei a peça, mas nenhuma foto está de frente. Escolha uma abaixo e marque a peça.";
        }
        int Aplicar(PecaReal x, List<byte[]> bs)
        {
            lock (fotos) { fotos[x.Id] = bs; miniFotos[x.Id] = bs.Select(b => Reais.Abrir(b, 160)).ToList(); } var im = Reais.EmParalelo(bs, b => Reais.Ler(Reais.Abrir(b)));
            int ok = 0; foreach (var f in x.Faces) { Int32Rect r; int m = Reais.Melhor(im, f, out r); if (m >= 0) { Guardar(x, f, im[m], r, Reais.Giro(im[m], r, f), m); ok++; } else { var fc = f; w.Dispatcher.Invoke(new Action(() => p["foto." + fc.Id] = "")); } } im = null; Reais.Liberar(); w.Dispatcher.BeginInvoke(mudou); return ok;
        }
        void Guardar(PecaReal x, Face f, Reais.Img i, Int32Rect r, int giro, int n)
        {
            string arq = f.Id + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".png"; Reais.Gravar(Path.Combine(p.PastaFotos, arq), i, r, giro);
            w.Dispatcher.Invoke(new Action(() => { p["foto." + f.Id] = arq; p["foto." + f.Id + ".n"] = n.ToString(); p["foto." + f.Id + ".r"] = r.X + "," + r.Y + "," + r.Width + "," + r.Height + "," + giro; p["foto." + f.Id + ".para"] = x.Para == null ? "" : x.Para(p, d); }));
        }
        void Usar(Face f, int n) { var im = Aberta(n); Int32Rect r; if (Reais.Recortar(im, f, out r) > 0) { Guardar(q, f, im, r, Reais.Giro(im, r, f), n); aviso = "Pronto. Confira no PC ao lado."; mudou(); } else { ajustar = f.Id; fotoAjuste = n; aviso = ""; } Desenhar(); }
        void Virar(Face f)
        {
            var v = p["foto." + f.Id + ".r"].Split(',').Select(int.Parse).ToArray(); int n = p.Num("foto." + f.Id + ".n", 99); if (n >= fotos[q.Id].Count) return; Guardar(q, f, Aberta(n), new Int32Rect(v[0], v[1], v[2], v[3]), (v[4] + 180) % 360, n); mudou(); Desenhar();
        }
        void Ajuste(Face f)
        {
            var im = Aberta(fotoAjuste); double k = Math.Min(470.0 / im.W, 420.0 / im.H); var h = Tx("Arraste sobre a foto para marcar só a peça: " + f.Rotulo.ToLower() + ".", null, 14, true); h.Margin = new Thickness(0, 10, 0, 8); onde.Children.Add(h);
            var c = new Canvas { Width = im.W * k, Height = im.H * k, HorizontalAlignment = HorizontalAlignment.Left, Background = Brushes.White, Cursor = Cursors.Cross, ClipToBounds = true }; var bmp = BitmapSource.Create(im.W, im.H, 96, 96, PixelFormats.Bgra32, null, im.P, im.W * 4); c.Children.Add(new Image { Source = bmp, Width = c.Width, Height = c.Height });
            Shape m = f.Redonda ? (Shape)new Ellipse() : new Rectangle(); m.Stroke = Tinta.P("#0891B2"); m.StrokeThickness = 3; m.Fill = Tinta.P("#3322D3EE"); m.IsHitTestVisible = false; c.Children.Add(m); Point ini = new Point(); Rect sel = new Rect(); bool arr = false;
            Action<Rect> por = r => { sel = r; Canvas.SetLeft(m, r.X); Canvas.SetTop(m, r.Y); m.Width = r.Width; m.Height = r.Height; }; Int32Rect a; Reais.Recortar(im, f, out a); por(new Rect(a.X * k, a.Y * k, a.Width * k, a.Height * k));
            c.MouseLeftButtonDown += (o, e) => { ini = e.GetPosition(c); arr = true; c.CaptureMouse(); e.Handled = true; }; c.MouseLeftButtonUp += (o, e) => { arr = false; c.ReleaseMouseCapture(); };
            c.MouseMove += (o, e) => { if (!arr) return; var g = e.GetPosition(c); g = new Point(Math.Max(0, Math.Min(c.Width, g.X)), Math.Max(0, Math.Min(c.Height, g.Y))); var r = new Rect(ini, g); por(r); };
            onde.Children.Add(c); var b = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            b.Children.Add(Bt("Usar este recorte", () => { var r = new Int32Rect((int)(sel.X / k), (int)(sel.Y / k), (int)(sel.Width / k), (int)(sel.Height / k)); r.Width = Math.Min(r.Width, im.W - r.X); r.Height = Math.Min(r.Height, im.H - r.Y); if (r.Width < 20 || r.Height < 10) { aviso = "Marque uma área maior."; Desenhar(); return; } Guardar(q, f, im, r, 0, fotoAjuste); ajustar = ""; aviso = "Pronto. Confira no PC ao lado."; mudou(); Desenhar(); }, true)); b.Children.Add(Bt("Cancelar", () => { ajustar = ""; Desenhar(); })); onde.Children.Add(b);
        }
        void Minha()
        {
            var o = new Microsoft.Win32.OpenFileDialog { Title = "Foto da peça, de frente", Filter = "Fotos|*.jpg;*.jpeg;*.png;*.bmp" }; if (o.ShowDialog(w) != true) return; var x = q; string arq = o.FileName;
            Fundo(() => Aplicar(x, new List<byte[]> { File.ReadAllBytes(arq) }), n => { if (n == 0) { ajustar = x.Faces[0].Id; fotoAjuste = 0; } aviso = n > 0 ? "Pronto. Confira no PC ao lado." : ""; });
        }
        public void Tudo()
        {
            ajustar = ""; var l = pecas.Where(x => Reais.Limpo(texto[x.Id]).Length > 1 && !Vestida(x)).ToList();
            Fundo(() => { var ok = new List<string>(); var falta = pecas.Where(x => !l.Contains(x) && !Vestida(x)).Select(x => x.Rotulo).ToList(); foreach (var x in l) { bool foi = false; try { var a = Reais.Certo(x, texto[x.Id], Achar(x)); if (a != null) { Vestir(x, a); foi = Vestida(x); } } catch (WebException) { } catch (InvalidOperationException) { } catch (InvalidDataException) { } (foi ? ok : falta).Add(x.Rotulo); } return Tuple.Create(ok, falta); },
                r => aviso = (r.Item1.Count > 0 ? "Encontrei: " + string.Join(", ", r.Item1) + ". Confira se são as suas." : "") + (r.Item2.Count > 0 ? (r.Item1.Count > 0 ? " " : "") + "Escolha você: " + string.Join(", ", r.Item2) + "." : ""));
        }
#if TESTE
        // Marca na foto as hélices encontradas.
        public static void ProvarHelices(string pasta)
        {
            foreach (var f in Directory.GetFiles(pasta, "*.png").Where(x => !x.EndsWith(".m.png")))
            {
                var t = System.Diagnostics.Stopwatch.StartNew(); var l = Reais.Helices(f, f.Contains("gpu") ? 3 : 1); var s = Reais.Abrir(File.ReadAllBytes(f)); int w = s.PixelWidth, h = s.PixelHeight; var v = new DrawingVisual();
                using (var c = v.RenderOpen()) { c.DrawImage(s, new Rect(0, 0, w, h)); foreach (var x in l) { c.DrawEllipse(null, new Pen(Brushes.Red, 4), new Point(x.U * w, x.V * h), x.Ru * w, x.Rv * h); c.DrawEllipse(Brushes.Yellow, null, new Point(x.U * w, x.V * h), 5, 5); } c.DrawText(Tinta.T(string.Join(" ", l.Select(x => x.Nota.ToString("0.00"))) + " " + t.ElapsedMilliseconds + "ms", h / 10.0, Brushes.Yellow), new Point(4, 2)); }
                var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); using (var z = File.Create(f + ".m.png")) e.Save(z);
            }
        }
        // Confere a escolha automática com peças de vários PCs e grava os recortes para olhar.
        public static void Provar(string pasta)
        {
            Directory.CreateDirectory(pasta); var d = new Diagnostico { VramGB = 8, Gpu = "x" }; d.Pentes.Clear(); var l = Reais.Lista(d); var o = new System.Text.StringBuilder();
            var ps = "placa=MSI PRO B660M-A DDR4;placa=Gigabyte B550M AORUS ELITE;placa=ASUS TUF GAMING B650-PLUS WIFI;gpu=Gigabyte RTX 4060;gpu=XFX RX 7600;gpu=Galax RTX 5070;gpu=ASUS RTX 4070 SUPER;gpu=MSI RTX 5060 Ventus;gpu=Galax RTX 5060 Ti;gpu=Gigabyte RTX 5070 Ti;gpu=PNY RTX 5070;gpu=Sapphire RX 9060 XT;gpu=XFX RX 9070 XT;gpu=Zotac RTX 5060;ram=Corsair Vengeance RGB;ram=XPG Spectrix D35G;cooler=cooler AMD Wraith Stealth;cooler=air cooler Rise Mode G700;cooler=water cooler Corsair H100i 240mm;fans=fan Corsair iCUE 120mm;fans=fan Husky Gaming 120mm;fonte=fonte XPG Pylon 650W;fonte=fonte Corsair CX650;fonte=fonte MSI MAG A650BN;gab=gabinete Rise Mode Galaxy Glass;gab=gabinete Corsair 4000D".Split(';');
            var r = Reais.EmParalelo(ps, s =>
            {
                try
                {
                    var x = s.Split('='); var q = l.First(z => z.Id == x[0]); var a = Reais.Buscar(q, x[1]); if (a.Count == 0) return s + " -> nada"; var im = Reais.EmParalelo(Reais.EmParalelo(a[0].Fotos.Take(12).ToList(), u => Reais.Abrir(Reais.Baixar(u))), Reais.Ler); string t = s + " -> " + a[0].Nome + (Reais.Certo(q, x[1], a) != null ? " [sozinho]" : " [pessoa escolhe]");
                    foreach (var f in q.Faces) { Int32Rect c; int m = Reais.Melhor(im, f, out c); t += "\r\n    " + f.Id + ": foto " + m; if (m >= 0) Reais.Gravar(Path.Combine(pasta, Reais.Limpo(s).Replace(' ', '_') + "-" + f.Id + ".png"), im[m], c, Reais.Giro(im[m], c, f)); } return t;
                }
                catch (Exception e) { return s + " ERRO " + e.Message; }
            }); foreach (var x in r) o.AppendLine(x); o.AppendLine("nomes: " + string.Join(" / ", new[] { "Water Cooler Rise Mode Gamer Black, RGB, 240mm", "Kit Fan Com 3 Unidades Rise Mode Energy, ARGB", "Fonte Corsair CX Series CX650, 650W", "Gabinete Gamer Rise Mode Wave White, Mid Tower" }.Select(Reais.Curto))); File.WriteAllText(Path.Combine(pasta, "r.txt"), o.ToString(), new System.Text.UTF8Encoding(true));
        }
        public void Ver(string id) { q = pecas.First(x => x.Id == id); ajustar = ""; Desenhar(); }
        public void VerAjuste(string face) { ajustar = face; fotoAjuste = 0; Desenhar(); }
#endif
    }
}
