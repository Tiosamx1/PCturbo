using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace PCTurbo
{
    class Produto
    {
        public string Loja = "KaBuM!", Link = "", Nome, Vendedor, Tipo, Modelo; public double Preco; public int Watts, GB, Indice;
        public List<Produto> Outras = new List<Produto>(); // a mesma peça nas outras lojas
        public bool DaLoja { get { return Vendedor == Loja; } }
        public string Chave { get { return Tipo + Modelo + (Tipo == "gpu" || Tipo == "ram" ? GB : 0); } }
    }

    // Lê as páginas públicas de busca das lojas que permitem consulta. Só vai o nome da peça, nada sobre o PC ou a pessoa.
    // Google, Terabyte e Pichau recusam programas: para eles existe o botão que abre a busca no navegador.
    static class Loja
    {
        static readonly Dictionary<string, Tuple<DateTime, List<Produto>>> memoria = new Dictionary<string, Tuple<DateTime, List<Produto>>>();
        static readonly Dictionary<string, string> sites = new Dictionary<string, string> { { "KaBuM!", "https://www.kabum.com.br" }, { "Waz", "https://www.waz.com.br" }, { "Chipart", "https://www.chipart.com.br" }, { "Patoloco", "https://patoloco.com.br" } };
        // Cada busca é "loja|caminho". Uma loja fora do ar não derruba as outras: volta em "falharam".
        public static List<Produto> Buscar(IEnumerable<string> buscas, List<string> falharam)
        {
            var r = new List<Produto>(); var ts = new List<Thread>(); Exception erro = null;
            foreach (var g in buscas.Distinct().GroupBy(b => b.Split('|')[0]))
            {
                string loja = g.Key; var fila = new Queue<string>(g); int total = fila.Count, falhas = 0;
                for (int i = 0; i < (loja == "KaBuM!" ? 3 : 2); i++)
                {
                    var t = new Thread(() =>
                    {
                        while (true)
                        {
                            string b; lock (fila) { if (fila.Count == 0) return; b = fila.Dequeue(); }
                            try { var l = Uma(b); lock (r) r.AddRange(l); } catch (Exception e) { lock (r) { erro = e; if (++falhas * 2 >= total && !falharam.Contains(loja)) falharam.Add(loja); } }
                        }
                    }) { IsBackground = true }; ts.Add(t); t.Start();
                }
            }
            foreach (var t in ts) t.Join();
            if (r.Count == 0) throw new InvalidOperationException("nenhuma loja respondeu (" + (erro == null ? "sem detalhes" : erro.Message.Trim()) + ")");
            return r.GroupBy(p => p.Link).Select(g => g.First()).ToList();
        }
        static List<Produto> Uma(string busca)
        {
            lock (memoria) { Tuple<DateTime, List<Produto>> m; if (memoria.TryGetValue(busca, out m) && (DateTime.Now - m.Item1).TotalMinutes < 60) return m.Item2; }
            var x = busca.Split('|'); ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(sites[x[0]] + x[1]);
            q.UserAgent = "PCTurbo"; q.Timeout = 15000; q.ReadWriteTimeout = 15000; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            string h; using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream())) h = s.ReadToEnd();
            var l = Ler(x[0], h); lock (memoria) memoria[busca] = Tuple.Create(DateTime.Now, l); return l;
        }
        public static List<Produto> Ler(string loja, string html)
        {
            var l = new List<Produto>(); string site = sites[loja];
            Action<string, double, string, string> novo = (nome, preco, link, vend) =>
            {
                // O link vem da página: só vale se continuar dentro da própria loja.
                link = WebUtility.HtmlDecode(link); if (link.StartsWith("/") && !link.StartsWith("//")) link = site + link; if (preco <= 0 || !link.StartsWith(site + "/")) return;
                var n = new Produto { Loja = loja, Link = link, Nome = Regex.Replace(WebUtility.HtmlDecode(nome), @"\s+", " ").Trim(), Vendedor = vend, Preco = preco }; if (Catalogo.Reconhecer(n)) l.Add(n);
            };
            if (loja == "KaBuM!") Kabum(html, novo); else if (loja == "Waz") Waz(html, novo);
            else if (loja == "Chipart")
            {
                var ps = Regex.Split(html, "class=\"productCarrousselCard"); if (ps.Length < 2) throw Mudou();
                foreach (var p in ps.Skip(1)) { var a = Regex.Match(p, "<a href=\"(/produto/[^\"]+)\"[^>]*? title=\"([^\"]+)\""); var v = Regex.Match(p, "texto-preco-produto\">\\s*R\\$\\s*([\\d.]+,\\d\\d)"); if (a.Success && v.Success && p.Contains("buy-product")) novo(a.Groups[2].Value, Real(v.Groups[1].Value), a.Groups[1].Value, loja); }
            }
            else
            {
                var ps = Regex.Split(html, "<article id=\"variacao"); if (ps.Length < 2) throw Mudou();
                foreach (var p in ps.Skip(1)) { var a = Regex.Match(p, "<a href=\"([^\"]+)\" title=\"([^\"]+)\""); var v = Regex.Match(p, "class=\"price-new\">.*?>\\s*([\\d.]+,\\d\\d)\\s*<", RegexOptions.Singleline); if (a.Success && v.Success) novo(a.Groups[2].Value, Real(v.Groups[1].Value), a.Groups[1].Value, loja); }
            }
            return l;
        }
        // Busca com fotos, para vestir o PC em 3D. Traz também o que está sem estoque.
        public static List<Achado> Vitrine(string termo)
        {
            // Para termos comuns a loja manda para a página da categoria. Segue uma vez, só dentro da própria loja.
            return Pagina(sites["KaBuM!"] + "/busca/" + Uri.EscapeDataString(termo), true);
        }
        static List<Achado> Pagina(string url, bool segue)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(url); q.AllowAutoRedirect = false; q.UserAgent = "PCTurbo"; q.Timeout = 15000; q.ReadWriteTimeout = 15000; q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            string h = "", ir = null; Action<HttpWebResponse> ler = r => { int c = (int)r.StatusCode; if (c >= 300 && c < 400) ir = r.Headers["Location"]; else using (var s = new StreamReader(r.GetResponseStream())) h = s.ReadToEnd(); };
            try { using (var r = (HttpWebResponse)q.GetResponse()) ler(r); } catch (WebException e) { var r = e.Response as HttpWebResponse; if (r == null || (int)r.StatusCode < 300 || (int)r.StatusCode >= 400) throw; using (r) ler(r); }
            if (ir != null) { var u = new Uri(new Uri(url), ir); return segue && u.Scheme == "https" && u.Host == "www.kabum.com.br" ? Pagina(u.AbsoluteUri, false) : new List<Achado>(); }
            var l = new List<Achado>(); if (h.Contains("__NEXT_DATA__") && !h.Contains("catalogServer")) return l; // busca sem resultado
            foreach (var p in ItensKabum(h)) { var g = Campo(p, "photos"); var f = (Campo(g, "gg") ?? Campo(g, "g") ?? Campo(p, "images")) as object[]; if (f != null && f.Length > 0) l.Add(new Achado { Nome = Regex.Replace(WebUtility.HtmlDecode(Convert.ToString(Campo(p, "name"))), @"\s+", " ").Trim(), Fotos = f.Select(Convert.ToString).ToList() }); }
            return l;
        }
        static Exception Mudou() { return new InvalidDataException("a página da loja mudou"); }
        static double Real(string s) { return double.Parse(s.Replace(".", "").Replace(',', '.'), System.Globalization.CultureInfo.InvariantCulture); }
        static JavaScriptSerializer Js() { return new JavaScriptSerializer { MaxJsonLength = 50000000 }; }
        static object Campo(object d, string k) { var m = d as Dictionary<string, object>; object x; return m != null && m.TryGetValue(k, out x) ? x : null; }
        static object[] ItensKabum(string html)
        {
            int a = html.IndexOf("__NEXT_DATA__"); if (a < 0) throw Mudou(); a = html.IndexOf('>', a) + 1; int b = html.IndexOf("</script>", a); object d = Js().DeserializeObject(html.Substring(a, b - a));
            foreach (var k in new[] { "props", "pageProps", "data", "catalogServer", "data" }) { if (d is string) d = Js().DeserializeObject((string)d); d = Campo(d, k); if (d == null) throw Mudou(); }
            return (object[])d;
        }
        static void Kabum(string html, Action<string, double, string, string> novo)
        {
            foreach (var p in ItensKabum(html))
            {
                if (!Equals(Campo(p, "available"), true)) continue; double pr = Convert.ToDouble(Campo(p, "priceWithDiscount") ?? 0); if (pr <= 0) pr = Convert.ToDouble(Campo(p, "price") ?? 0);
                string cod = Convert.ToString(Campo(p, "code")); if (Regex.IsMatch(cod, @"^\d+$")) novo(Convert.ToString(Campo(p, "name")), pr, "/produto/" + cod, Convert.ToString(Campo(p, "sellerName")).Trim());
            }
        }
        static void Waz(string html, Action<string, double, string, string> novo)
        {
            bool achou = false;
            foreach (Match m in Regex.Matches(html, "<script type=\"application/ld\\+json\"[^>]*>(.*?)</script>", RegexOptions.Singleline))
            {
                var itens = Campo(Js().DeserializeObject(m.Groups[1].Value), "itemListElement") as object[]; if (itens == null) continue;
                foreach (var i in itens)
                {
                    var p = Campo(i, "item"); var of = Campo(p, "offers"); var o = Campo(of, "offers") as object[]; if (o == null) continue; achou = true;
                    if (o.Any(x => Convert.ToString(Campo(x, "availability")).EndsWith("/InStock"))) novo(Convert.ToString(Campo(p, "name")), Convert.ToDouble(Campo(of, "lowPrice") ?? 0), Convert.ToString(Campo(p, "@id")), "Waz");
                }
            }
            if (!achou) throw Mudou();
        }
        public static string NoGoogle(Produto p) { return "https://www.google.com/search?udm=28&hl=pt-BR&gl=br&q=" + Uri.EscapeDataString(Catalogo.ParaBusca(p)); }
    }

    // Força aproximada em jogos. Serve para comparar uma peça com a outra, não para prever FPS.
    static class Catalogo
    {
        const string Cpus = "am4 4500=48 4600g=50 5500=57 5600g=56 5600gt=57 5500gt=55 5600=66 5600x=67 5600xt=68 5600t=67 5700=59 5700g=59 5700x=69 5800x=70 5800xt=71 5900x=72 5900xt=72 5950x=72 5500x3d=74 5600x3d=80 5700x3d=80 5800x3d=83 3600=52 3600x=53 3500x=48 3500=47 3700x=54 3800x=55 3900x=56 3100=44 3300x=50 3200g=35 3400g=37 2600=43 2600x=44 2700=43 2700x=45 1600=38 1700=38 4100=43 " +
            "am5 7400f=72 7500f=76 7600=78 7600x=80 7700=81 7700x=82 8400f=65 8500g=60 8600g=66 8700g=68 8700f=69 9600=82 9600x=83 9700x=85 7900=81 7900x=82 7950x=84 9900x=85 9950x=86 7600x3d=88 7700x3d=91 7800x3d=95 7900x3d=90 7950x3d=94 9800x3d=100 9850x3d=101 9900x3d=95 9950x3d=99 " +
            "1700 12100=62 13100=63 14100=64 12400=67 12500=68 12600=69 12600k=74 12700=77 12700k=78 12900k=81 13400=71 13500=74 13600k=83 13700=84 13700k=87 13900k=90 14400=72 14500=75 14600k=84 14700=86 14700k=88 14900=89 14900k=91 " +
            "1200 10100=50 10105=50 10400=54 10500=55 10600k=58 10700=60 10700k=61 10900k=63 11400=58 11600k=62 11700=62 11700k=64 11900k=65 1151 8100=40 8400=49 8700=55 8700k=57 9100=42 9400=50 9600k=54 9700=57 9700k=59 9900k=62";
        // modelo = força / potência de fonte indicada
        const string Gpus = "gtx1050=17/300 gtx1050ti=22/300 gtx1060=35/400 gtx1070=46/500 gtx1070ti=51/500 gtx1080=56/500 gtx1080ti=73/600 gtx1650=30/300 gtx1650super=38/350 gtx1660=42/450 gtx1660super=47/450 gtx1660ti=48/450 rtx2060=56/500 rtx2060super=65/550 rtx2070=68/550 rtx2070super=76/650 rtx2080=81/650 rtx2080super=85/650 rtx2080ti=95/650 " +
            "rtx3050=40/450 rtx3060=68/550 rtx3060ti=88/600 rtx3070=99/650 rtx3070ti=105/750 rtx3080=128/750 rtx3080ti=142/750 rtx3090=145/750 rtx4060=84/550 rtx4060ti=100/550 rtx4070=127/650 rtx4070super=147/650 rtx4070ti=155/700 rtx4070tisuper=168/700 rtx4080=195/750 rtx4080super=198/750 rtx4090=240/850 rtx5050=67/550 rtx5060=100/550 rtx5060ti=116/600 rtx5070=152/650 rtx5070ti=190/750 rtx5080=215/850 rtx5090=290/1000 " +
            "rx550=12/400 rx560=18/400 rx570=30/450 rx580=35/500 rx590=39/500 rx5500xt=43/450 rx5600xt=62/550 rx5700=69/600 rx5700xt=77/600 rx6400=24/350 rx6500xt=35/400 rx6600=71/500 rx6600xt=82/500 rx6650xt=84/500 rx6700xt=103/650 rx6750xt=110/650 rx6800=130/650 rx6800xt=148/750 rx6900xt=160/850 rx6950xt=170/850 rx7600=88/550 rx7600xt=94/600 rx7700xt=122/700 rx7800xt=146/700 rx7900gre=156/750 rx7900xt=180/750 rx7900xtx=210/800 rx9060xt=108/550 rx9070=172/650 rx9070xt=195/750 " +
            "arca380=28/400 arca580=62/550 arca750=68/600 arca770=73/650 arcb570=75/550 arcb580=90/600";
        static readonly Dictionary<string, Tuple<string, int>> cpus = new Dictionary<string, Tuple<string, int>>(); static readonly Dictionary<string, int[]> gpus = new Dictionary<string, int[]>();
        static Catalogo()
        {
            string s = ""; foreach (var x in Cpus.Split(' ')) { var p = x.Split('='); if (p.Length == 1) s = x; else cpus[(s.StartsWith("am") ? "r" : "i") + p[0]] = Tuple.Create(s, int.Parse(p[1])); }
            foreach (var x in Gpus.Split(' ')) { var p = x.Split('=', '/'); gpus[p[0]] = new[] { int.Parse(p[1]), int.Parse(p[2]) }; }
        }
        public static string Cpu(string n)
        {
            var m = Regex.Match(n, @"ryzen\s*[3579][\s-]*(\d{4}(?:x3d|xt|gt|x|g|f|t)?)\b", RegexOptions.IgnoreCase); if (m.Success) return "r" + m.Groups[1].Value.ToLowerInvariant();
            m = Regex.Match(n, @"\bi[3579][\s-]*(\d{4,5})(k?)(?:f|s)?\b", RegexOptions.IgnoreCase); return m.Success ? "i" + m.Groups[1].Value + m.Groups[2].Value.ToLowerInvariant() : "";
        }
        public static string ParaBusca(Produto p) { return p.Tipo == "cooler" ? "air cooler 120mm AMD Intel" : p.Tipo == "fonte" ? "fonte " + p.Watts + "W 80 plus" : (p.Tipo == "cpu" ? "processador " : p.Tipo == "gpu" ? "placa de vídeo " : "") + Bonito(p); }
        public static string Gpu(string n)
        {
            n = Regex.Replace(n, @"geforce\s+(?=[345]0[5-9]0\b)", "GeForce RTX ", RegexOptions.IgnoreCase);
            var m = Regex.Match(n, @"\b(rtx|gtx|rx|arc)\s*-?\s*([ab]?\d{3,4})\s*-?\s*(ti\s*super|ti|super|xtx|xt|gre)?\b", RegexOptions.IgnoreCase); return m.Success ? Regex.Replace(m.Value, @"[\s-]", "").ToLowerInvariant() : "";
        }
        public static int ForcaCpu(string m) { Tuple<string, int> t; return cpus.TryGetValue(m, out t) ? t.Item2 : 0; }
        public static string Soquete(string m) { Tuple<string, int> t; return cpus.TryGetValue(m, out t) ? t.Item1 : ""; }
        public static int ForcaGpu(string m) { int[] t; return gpus.TryGetValue(m, out t) ? t[0] : 0; }
        // Processadores que o cooler que vem na caixa não dá conta, ou que vêm sem cooler.
        public static bool PedeCooler(string m) { return Regex.IsMatch(m, @"x3d|k$|^r5[789][05]0x|^r[79]\d{3}x"); }
        public static string Bonito(Produto p)
        {
            if (p.Tipo == "cpu") return p.Modelo[0] == 'r' ? "Ryzen " + (Regex.Match(p.Nome, @"(?i)ryzen\s*([3579])").Groups[1].Value) + " " + p.Modelo.Substring(1).ToUpperInvariant() : "Core i" + Regex.Match(p.Nome, @"(?i)\bi([3579])").Groups[1].Value + "-" + p.Modelo.Substring(1).ToUpperInvariant();
            if (p.Tipo == "gpu") { var m = Regex.Match(p.Modelo, @"^(rtx|gtx|rx|arc)([ab]?\d+)(.*)$"); return m.Groups[1].Value.ToUpperInvariant() + " " + m.Groups[2].Value.ToUpperInvariant() + (m.Groups[3].Value == "" ? "" : " ") + m.Groups[3].Value.Replace("tisuper", "Ti Super").Replace("ti", "Ti").Replace("super", "Super").Replace("xtx", "XTX").Replace("xt", "XT").Replace("gre", "GRE") + (p.GB > 0 ? " " + p.GB + " GB" : ""); }
            return p.Tipo == "fonte" ? "Fonte de " + p.Watts + " W" : p.Tipo == "ssd" ? "SSD NVMe de " + (p.GB >= 1000 ? p.GB / 1000 + " TB" : p.GB + " GB") : p.Tipo == "ram" ? "Memória " + p.Modelo.ToUpperInvariant() + " de " + p.GB + " GB" : "Cooler em torre";
        }

        static readonly Regex Fora = new Regex(@"placa[\s-]*m[aãâ]e|\+|\busad[oa]|seminov|recondicion|open box|mostru[aá]rio|refurb|notebook|\bpc gamer|computador|water ?block|suporte|sodimm|so-dimm|para note|extern[oa]|adaptador|\bcase\b|riser|servidor|\becc\b", RegexOptions.IgnoreCase);
        public static bool Reconhecer(Produto p)
        {
            string n = p.Nome; if (Fora.IsMatch(n)) return false; Match m;
            if (Regex.IsMatch(n, "^processador", RegexOptions.IgnoreCase)) { p.Tipo = "cpu"; p.Modelo = Cpu(n); p.Indice = ForcaCpu(p.Modelo); return p.Indice > 0 && p.Preco > 200; }
            if (Regex.IsMatch(n, @"^placa\s+de\s+v", RegexOptions.IgnoreCase))
            {
                p.Tipo = "gpu"; p.Modelo = Gpu(n); int[] g; if (!gpus.TryGetValue(p.Modelo, out g) || !Regex.IsMatch(p.Modelo, @"^(rtx[345]|rx[679]\d{3}|arc|gtx1650)")) return false; // séries antigas à venda costumam ser recondicionadas
                m = Regex.Match(n, @"\b(\d{1,2})\s?gb?\b", RegexOptions.IgnoreCase); p.GB = m.Success ? int.Parse(m.Groups[1].Value) : 0; p.Indice = g[0]; p.Watts = g[1]; if (p.Modelo == "rtx3050" && p.GB == 8) p.Indice = 46; return p.Preco > 500;
            }
            if (Regex.IsMatch(n, "^fonte", RegexOptions.IgnoreCase)) { m = Regex.Match(n, @"\b(\d{3,4})\s*w\b", RegexOptions.IgnoreCase); if (!m.Success || !Regex.IsMatch(n, "bronze|silver|gold|platinum", RegexOptions.IgnoreCase) || Regex.IsMatch(n, "sfx|tfx|flex", RegexOptions.IgnoreCase)) return false; p.Tipo = "fonte"; p.Watts = int.Parse(m.Groups[1].Value); p.Modelo = "fonte" + p.Watts; return p.Preco > 150; }
            if (Regex.IsMatch(n, "^ssd", RegexOptions.IgnoreCase) && Regex.IsMatch(n, "nvme", RegexOptions.IgnoreCase)) { m = Regex.Match(n, @"\b(\d)\s*tb\b", RegexOptions.IgnoreCase); if (!m.Success) return false; p.Tipo = "ssd"; p.GB = int.Parse(m.Groups[1].Value) * 1000; p.Modelo = "ssd" + p.GB; return p.Preco > 150; }
            if (Regex.IsMatch(n, @"^(kit\s+)?(\d\s+)?mem[oó]ria", RegexOptions.IgnoreCase)) { m = Regex.Match(n, "ddr[45]", RegexOptions.IgnoreCase); if (!m.Success) return false; p.Tipo = "ram"; p.Modelo = m.Value.ToLowerInvariant(); m = Regex.Match(n, @"\b(\d{1,2})\s*gb", RegexOptions.IgnoreCase); p.GB = m.Success ? int.Parse(m.Groups[1].Value) : 0; return p.GB >= 8 && p.Preco > 100; }
            if (Regex.IsMatch(n, "^air cooler", RegexOptions.IgnoreCase) && n.Contains("120mm") && Regex.IsMatch(n, "amd", RegexOptions.IgnoreCase) && Regex.IsMatch(n, "intel", RegexOptions.IgnoreCase)) { p.Tipo = "cooler"; p.Modelo = "cooler"; return p.Preco > 60; }
            return false;
        }
    }

    class Plano
    {
        public string Titulo = ""; public List<Produto> Itens = new List<Produto>(); public List<string> Notas = new List<string>(); public double Ganho; public string Porque = "";
        public double Total { get { return Itens.Sum(i => i.Preco); } }
    }

    class Orcamento
    {
        readonly Diagnostico d; readonly string cpu, gpu, soquete; readonly int fc, fg; readonly bool coolerPadrao; public readonly string Ddr;
        public Orcamento(Diagnostico diag)
        {
            d = diag; cpu = Catalogo.Cpu(d.Cpu ?? ""); fc = Catalogo.ForcaCpu(cpu); soquete = Catalogo.Soquete(cpu); gpu = d.VramGB < 2 ? "" : Catalogo.Gpu(d.Gpu ?? ""); fg = d.VramGB < 2 ? 8 : Catalogo.ForcaGpu(gpu);
            coolerPadrao = d.P != null && d.P.Cooler == "padrao"; Ddr = soquete == "am5" || d.RamMhz >= 4800 ? "ddr5" : "ddr4";
        }
        bool PoucaRam { get { return d.RamGB > 0 && d.RamGB < 15; } }
        bool PedeSsd { get { var s = d.Discos.FirstOrDefault(k => k.Sistema); return s != null && (s.GB < 250 || s.Tipo == "HD"); } }
        bool TemHd { get { var s = d.Discos.FirstOrDefault(k => k.Sistema); return s != null && s.Tipo == "HD"; } }
        public List<string> Buscas()
        {
            var l = new List<string>(); Action<string, string> b = (loja, caminhos) => { foreach (var c in caminhos.Split(' ')) l.Add(loja + "|" + c); };
            const string k = "KaBuM!", w = "Waz", c1 = "Chipart", pl = "Patoloco", ch = "/pesquisa?f_departamento=hardware&sort=disponivel+desc%2c+data_lancamento+desc&f_secao=", pb = "/busca/?buscar-por=";
            b(k, "/busca/ssd-nvme-1tb"); b(w, "/hardware/armazenamento/ssd"); b(c1, ch + "ssd"); b(pl, pb + "nvme"); if (d.Notebook) return l;
            if (soquete == "am4") b(k, "/busca/processador-ryzen-am4 /busca/ryzen-5-5600 /busca/ryzen-7-5700x"); if (soquete == "am5") b(k, "/busca/processador-ryzen-am5 /busca/ryzen-7-7800x3d"); if (soquete == "1700") b(k, "/busca/processador-intel-lga1700 /busca/processador-core-i7-14700k");
            if (soquete == "am4" || soquete == "am5" || soquete == "1700") { b(w, "/hardware/processador /hardware/processador?page=2 /hardware/processador?page=3 /hardware/processador?page=4"); b(c1, ch + "processadores " + ch + "processadores&page=2"); b(pl, soquete == "1700" ? pb + "core+i5 " + pb + "core+i7" : pb + "ryzen"); }
            b(k, "/busca/placa-de-video-rtx-3050 /busca/placa-de-video-rtx-5060 /busca/placa-de-video-rtx-5070 /busca/placa-de-video-rx-7600 /busca/placa-de-video-rx-9060-xt /busca/placa-de-video-rx-9070 /busca/placa-de-video-arc-b580 /busca/fonte-650w-80-plus /busca/fonte-atx-750w /busca/fonte-850w-80-plus-gold");
            b(w, "/hardware/placa-de-video--vga- /hardware/placa-de-video--vga-?page=2 /hardware/placa-de-video--vga-?page=3 /hardware/placa-de-video--vga-?page=4"); b(c1, ch + "placa-de-video " + ch + "fonte"); b(pl, pb + "rtx " + pb + "radeon " + pb + "fonte");
            if (coolerPadrao) b(k, "/busca/air-cooler-120mm"); if (PoucaRam) { b(k, "/busca/memoria-ram-" + Ddr + "-16gb"); b(w, "/hardware/memoria-ram"); b(pl, pb + "memoria+" + Ddr); } return l;
        }

        // Uma oferta por peça, a mais barata. Quem vende direto ganha de parceiro de marketplace que não seja ao menos 10% mais barato.
        public static List<Produto> Ofertas(IEnumerable<Produto> ps)
        {
            var r = new List<Produto>();
            foreach (var g in ps.GroupBy(p => p.Chave))
            {
                var o = g.OrderBy(p => p.Preco).ToList(); double med = o[o.Count / 2].Preco; o = o.Where(p => p.Preco >= med * .5).ToList(); // barato demais costuma ser golpe ou anúncio errado
                Func<List<Produto>, Produto> escolhe = x => { var direta = x.FirstOrDefault(p => p.DaLoja); return direta != null && direta.Preco * .9 <= x[0].Preco ? direta : x[0]; };
                var m = escolhe(o); m.Outras = o.Where(p => p.Loja != m.Loja).GroupBy(p => p.Loja).Select(x => escolhe(x.ToList())).OrderBy(p => p.Preco).ToList(); r.Add(m);
            }
            return r;
        }

        // objetivo: 0 competitivo, 1 história, 2 os dois
        public List<Plano> Montar(List<Produto> produtos, double valor, int objetivo)
        {
            var of = Ofertas(produtos); var r = new List<Plano>(); double pc = new[] { .7, .2, .45 }[objetivo], pg = 1 - pc; Func<string, IEnumerable<Produto>> tipo = t => of.Where(p => p.Tipo == t).OrderBy(p => p.Preco);
            var cs = new List<Produto> { null }; var gs = new List<Produto> { null };
            if (!d.Notebook)
            {
                if (fc > 0) cs.AddRange(tipo("cpu").Where(p => Catalogo.Soquete(p.Modelo) == soquete && p.Indice >= fc * 1.12));
                if (fg > 0) gs.AddRange(tipo("gpu").Where(p => p.Indice >= fg * 1.25 && p.GB >= Math.Min(8, d.VramGB - .5)));
            }
            var todos = new List<Plano>();
            var rs = new List<Produto> { null }; if (PoucaRam && !d.Notebook) { var m = tipo("ram").FirstOrDefault(x => x.Modelo == Ddr && x.GB >= 16); if (m != null) rs.Add(m); }
            foreach (var c in cs) foreach (var g in gs) foreach (var ram in rs)
                {
                    if (c == null && g == null && ram == null) continue;
                    if (c != null && g == null && d.VramGB < 2) continue; // o processador novo pode não ter vídeo, e o PC ficaria sem imagem
                    var p = new Plano();
                    if (c != null)
                    {
                        p.Itens.Add(c); p.Ganho += pc * Math.Log(c.Indice / (double)fc, 2); p.Porque = "Processador cerca de " + Pct(c.Indice, fc) + " mais forte em jogos. "; bool vem = Regex.IsMatch(c.Nome, @"(com|c/)\s*cooler", RegexOptions.IgnoreCase);
                        if (coolerPadrao && !vem && Catalogo.PedeCooler(c.Modelo)) { var k = tipo("cooler").FirstOrDefault(); if (k != null) p.Itens.Add(k); else p.Notas.Add("Inclua um cooler em torre: o padrão não dá conta deste processador."); }
                        p.Notas.Add("Serve no seu soquete. Antes de comprar, confirme o modelo na lista de processadores da sua placa-mãe e atualize a BIOS.");
                    }
                    if (g != null)
                    {
                        p.Itens.Add(g); p.Ganho += pg * (Math.Log(g.Indice / (double)fg, 2) + (objetivo > 0 && g.GB >= 12 && d.VramGB < 11 ? .05 : 0)); p.Porque += d.VramGB < 2 ? "Hoje o PC usa o vídeo integrado, então a diferença nos jogos é enorme. " : "Placa de vídeo cerca de " + Pct(g.Indice, fg) + " mais forte. ";
                        int w = d.P == null ? 0 : d.P.FonteW; if (w > 0 && w < g.Watts) { var k = tipo("fonte").FirstOrDefault(x => x.Watts >= g.Watts); if (k != null) { p.Itens.Add(k); p.Notas.Add("Sua fonte de " + w + " W fica abaixo dos " + g.Watts + " W indicados para esta placa, por isso entrou uma nova."); } else p.Notas.Add("Você também vai precisar de uma fonte de " + g.Watts + " W."); }
                        else if (w == 0) p.Notas.Add("Esta placa pede uma fonte de " + g.Watts + " W. Confira a etiqueta da sua."); p.Notas.Add("Meça o espaço no gabinete antes de comprar.");
                        int fcf = c != null ? c.Indice : fc; if (fcf > 0 && g.Indice > fcf * 2.4) p.Notas.Add("O processador vai segurar parte da força desta placa em jogos competitivos.");
                    }
                    if (ram != null) { p.Itens.Add(ram); p.Ganho += .4; p.Porque += "Com " + d.RamGB.ToString("0") + " GB, os jogos novos travam por falta de memória. "; p.Notas.Add("Memória: confira quantos encaixes livres a placa-mãe tem. Dois pentes iguais rendem mais que um."); }
                    if (p.Ganho >= .12) todos.Add(p); // abaixo disso a pessoa mal nota a diferença
                }
            todos = todos.OrderBy(p => p.Total).ToList();

            var cabem = todos.Where(p => p.Total <= valor).ToList(); Plano melhor = null;
            if (cabem.Count > 0)
            {
                double max = cabem.Max(p => p.Ganho); melhor = cabem.First(p => p.Ganho >= max * .93); melhor.Titulo = "Melhor para o seu orçamento"; r.Add(melhor);
                var eco = cabem.FirstOrDefault(p => p.Ganho >= melhor.Ganho * .6 && p.Total <= melhor.Total * .75); if (eco != null) { eco.Titulo = "Gastando menos"; r.Add(eco); }
            }
            double sobra = valor - (melhor == null ? 0 : melhor.Total); var ssd = PedeSsd || d.Notebook ? tipo("ssd").FirstOrDefault() : null;
            if (ssd != null && ssd.Preco <= sobra) r.Add(new Plano { Titulo = melhor == null ? "Conforto, sem aumentar o FPS" : "Com o que sobra", Itens = { ssd }, Porque = TemHd ? "Seu Windows está num HD. A troca deixa o PC inteiro muito mais rápido, sem mudar o FPS. " : "Mais espaço e carregamentos mais rápidos, sem mudar o FPS. ", Notas = { "Confira se há um slot M.2 NVMe livre." } });
            var alem = todos.FirstOrDefault(p => p.Total > valor && p.Total <= Math.Max(valor * 1.6, valor + 2200) && p.Ganho >= (melhor == null ? 0 : melhor.Ganho * 1.3)); if (alem != null) { alem.Titulo = "Se juntar mais " + Reais(alem.Total - valor); r.Add(alem); }
            return r;
        }
        public string Resumo(List<Plano> l, double valor)
        {
            if (d.Notebook) return "Em notebook, processador e placa de vídeo não são trocáveis. O que dá para melhorar é o armazenamento.";
            bool fps = l.Any(p => p.Titulo == "Melhor para o seu orçamento"); if (fps) return "";
            string s = "Com " + Reais(valor) + ", nenhuma peça à venda agora traria um ganho que compense. "; if (fc > 0 && soquete != "am4" && soquete != "am5" && soquete != "1700") s += "Processadores novos também não servem na sua placa-mãe. ";
            return s + (l.Any(p => p.Titulo.StartsWith("Se juntar")) ? "Melhor guardar o dinheiro até alcançar a opção \"Se juntar mais\"." : "Melhor guardar o dinheiro por enquanto.");
        }
        public string NaoReconheci { get { return d.Notebook ? "" : fc == 0 ? "Não tenho comparação para o seu processador, então a lista só avalia placa de vídeo." : fg == 0 ? "Não tenho comparação para a sua placa de vídeo, então a lista só avalia processador." : ""; } }
        // Preço de hoje para as sugestões gerais da aba.
        public static string Desde(List<Produto> ps, string filtro) { var p = Ofertas(ps).Where(x => Regex.IsMatch(x.Tipo + ":" + x.Modelo + ":" + x.GB, filtro)).OrderBy(x => x.Preco).FirstOrDefault(); return p == null ? "" : Catalogo.Bonito(p) + " por " + Reais(p.Preco); }
        static string Pct(int novo, int velho) { return (int)(Math.Round((novo * 100.0 / velho - 100) / 5) * 5) + "%"; }
        public static string Reais(double v) { return "R$ " + Math.Ceiling(v).ToString("N0", new System.Globalization.CultureInfo("pt-BR")); }
        public static double Valor(string s) { s = Regex.Replace(s ?? "", @",\d{1,2}\s*$", ""); s = Regex.Replace(s, @"\D", ""); double v; return s.Length > 0 && s.Length < 8 && double.TryParse(s, out v) ? v : 0; }
    }
}
