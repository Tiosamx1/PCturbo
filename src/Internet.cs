using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace PCTurbo
{
    class Alvo
    {
        public string Nome, Dica; public IPAddress End; public List<double> Tempos = new List<double>(); public int Enviados;
        public bool Responde { get { return Tempos.Count > 0; } }
        public double Media { get { return Responde ? Tempos.Average() : 0; } }
        public double Perda { get { return Enviados == 0 ? 0 : 100.0 * (Enviados - Tempos.Count) / Enviados; } }
        public double Oscila { get { double s = 0; for (int i = 1; i < Tempos.Count; i++) s += Math.Abs(Tempos[i] - Tempos[i - 1]); return Tempos.Count < 2 ? 0 : s / (Tempos.Count - 1); } }
        // Tempo em ms, ou -1 se a resposta não voltou.
        public static double Um(IPAddress e) { try { using (var p = new Ping()) { var r = p.Send(e, 1000); return r.Status == IPStatus.Success ? r.RoundtripTime : -1; } } catch (PingException) { return -1; } }
        public void Medir(int vezes, Func<bool> parar) { for (int i = 0; i < vezes && !parar(); i++) { double v = Um(End); Enviados++; if (v >= 0) Tempos.Add(v); Thread.Sleep(120); } }
    }
    class Veredito { public int Nivel; public string Titulo, Texto; }

    // Mede ping, download e upload. A velocidade usa os servidores públicos de teste da Cloudflare; nada sobre o PC é enviado.
    class TesteRede
    {
        // O servidor aceita poucos testes grandes por hora, então cada conexão faz um único pedido de 25 MB: no máximo 200 MB de download e 100 MB de upload.
        static string Servidor = "https://speed.cloudflare.com/"; const int Pedido = 25000000;
#if TESTE
        static TesteRede() { string s = Environment.GetEnvironmentVariable("PCTURBO_VEL"); if (s != null) Servidor = s; }
#endif
        public List<Alvo> Alvos = new List<Alvo>(); public Alvo Roteador; public bool Cabo, Sem, PingPronto; public int Pausa; public double LinkMbps, Down, Up, PingLivre, PingOcupado; public string Ligacao = "", ErroVel = ""; volatile bool parar;
        public void Parar() { parar = true; }
        public Alvo Jogo { get { return Alvos.LastOrDefault(a => a != Roteador && a.Responde); } }

        public void Rodar(Action<string, TesteRede> aviso)
        {
            Ligar(); if (Sem) return; aviso("Medindo o ping...", this);
            var ts = Alvos.Select(a => new Thread(() => a.Medir(25, () => parar)) { IsBackground = true }).ToList(); foreach (var t in ts) t.Start(); foreach (var t in ts) t.Join(); PingPronto = true; if (parar) return;
            Tentar(() =>
            {
                var ocup = new Alvo { End = IPAddress.Parse("1.1.1.1") }; bool fim = false; var tp = new Thread(() => { Thread.Sleep(1200); while (!fim && !parar) { double v = Alvo.Um(ocup.End); if (!fim) { ocup.Enviados++; if (v >= 0) ocup.Tempos.Add(v); } Thread.Sleep(150); } }) { IsBackground = true }; tp.Start();
                try { Down = Vazao(false, 8, 8, v => { Down = v; aviso("Medindo o download...", this); }); } finally { fim = true; } tp.Join(1500);
                var livre = Alvos.FirstOrDefault(a => a.End.Equals(ocup.End)); if (livre != null && livre.Responde && ocup.Tempos.Count > 2) { PingLivre = livre.Media; PingOcupado = ocup.Media; }
            }); if (parar) return;
            Tentar(() => Up = Vazao(true, 4, 7, v => { Up = v; aviso("Medindo o upload...", this); }));
        }
        void Tentar(Action f)
        {
            try { f(); }
            catch (IOException e) { ErroVel = e.Message.Trim(); }
            catch (WebException e) { var r = e.Response as HttpWebResponse; int s; if (r != null && (int)r.StatusCode == 429) Pausa = int.TryParse(r.Headers["Retry-After"], out s) ? Math.Max(1, (s + 59) / 60) : 60; ErroVel = e.Message.Trim(); }
        }
        void Ligar()
        {
            NetworkInterface ni = null; IPAddress porta = null;
            try
            {
                IPAddress meu; using (var s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)) { s.Connect(IPAddress.Parse("1.1.1.1"), 53); meu = ((IPEndPoint)s.LocalEndPoint).Address; } // só escolhe a rota, não envia nada
                ni = NetworkInterface.GetAllNetworkInterfaces().FirstOrDefault(n => n.GetIPProperties().UnicastAddresses.Any(u => u.Address.Equals(meu)));
            }
            catch (SocketException) { Sem = !NetworkInterface.GetIsNetworkAvailable(); if (Sem) return; }
            if (ni != null)
            {
                Cabo = ni.NetworkInterfaceType == NetworkInterfaceType.Ethernet || ni.NetworkInterfaceType == NetworkInterfaceType.GigabitEthernet; LinkMbps = ni.Speed / 1e6;
                Ligacao = (Cabo ? "Rede com cabo" : ni.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : "Conexão " + ni.Name) + (LinkMbps > 0 ? ", ligada a " + (LinkMbps >= 1000 ? (LinkMbps / 1000).ToString("0.#") + " Gbps" : LinkMbps.ToString("0") + " Mbps") : "");
                var g = ni.GetIPProperties().GatewayAddresses.FirstOrDefault(x => x.Address.AddressFamily == AddressFamily.InterNetwork && !x.Address.Equals(IPAddress.Any)); if (g != null) porta = g.Address;
            }
            if (porta != null) Alvos.Add(Roteador = new Alvo { Nome = "Seu roteador", Dica = "dentro de casa", End = porta });
            Alvos.Add(new Alvo { Nome = "Cloudflare", Dica = "servidor mais próximo", End = IPAddress.Parse("1.1.1.1") }); Alvos.Add(new Alvo { Nome = "Google", Dica = "servidor mais próximo", End = IPAddress.Parse("8.8.8.8") });
            try { var ip = Dns.GetHostAddresses("dynamodb.sa-east-1.amazonaws.com").FirstOrDefault(x => x.AddressFamily == AddressFamily.InterNetwork); if (ip != null) Alvos.Add(new Alvo { Nome = "São Paulo", Dica = "servidor da Amazon", End = ip }); } catch (SocketException) { }
        }
        // Média em Mbps depois do primeiro meio segundo, quando a conexão já pegou velocidade. Para quando a primeira conexão termina, para não medir com menos conexões.
        double Vazao(bool sobe, int conexoes, double seg, Action<double> progresso)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; long total = 0; bool fim = false, acabou = false; int vivas = conexoes; Exception erro = null; var abertas = new List<HttpWebRequest>(); var cron = Stopwatch.StartNew();
            for (int i = 0; i < conexoes; i++) new Thread(() =>
            {
                var bf = new byte[65536]; if (sobe) new Random().NextBytes(bf);
                try
                {
                    {
                        const int tam = Pedido; var q = (HttpWebRequest)WebRequest.Create(Servidor + (sobe ? "__up" : "__down?bytes=" + tam)); q.UserAgent = "PCTurbo"; q.Timeout = 10000; q.ReadWriteTimeout = 10000; q.ServicePoint.ConnectionLimit = 12; q.ServicePoint.Expect100Continue = false; lock (abertas) abertas.Add(q);
                        if (sobe)
                        {
                            q.Method = "POST"; q.ContentType = "application/octet-stream"; q.AllowWriteStreamBuffering = false; q.ContentLength = tam;
                            using (var s = q.GetRequestStream()) for (int f = tam; f > 0 && !fim && !parar;) { int k = Math.Min(f, bf.Length); s.Write(bf, 0, k); f -= k; Interlocked.Add(ref total, k); }
                            acabou = true;
                        }
                        else using (var r = q.GetResponse()) using (var s = r.GetResponseStream()) { int k; while (!fim && !parar && (k = s.Read(bf, 0, bf.Length)) > 0) Interlocked.Add(ref total, k); if (fim || parar) q.Abort(); else acabou = true; }
                    }
                }
                catch (Exception e) { if (!fim && !parar) erro = e; }
                finally { Interlocked.Decrement(ref vivas); }
            }) { IsBackground = true }.Start();
            long b0 = 0, b = 0; double t0 = 0, t = 0;
            while (!parar)
            {
                Thread.Sleep(100); t = cron.Elapsed.TotalSeconds; b = Interlocked.Read(ref total); if (t0 == 0 && t >= .5) { t0 = t; b0 = b; }
                if (t - t0 > .3) progresso((b - b0) * 8 / 1e6 / (t - t0)); if (t >= seg || acabou || Thread.VolatileRead(ref vivas) == 0) break;
            }
            fim = true; lock (abertas) foreach (var q in abertas) try { q.Abort(); } catch (WebException) { }
            if (b == 0 && !parar) throw new WebException(erro == null ? "o servidor de teste não respondeu" : erro.Message, erro, WebExceptionStatus.UnknownError, erro is WebException ? ((WebException)erro).Response : null); if (t - t0 < .5) { t0 = 0; b0 = 0; }
            return (b - b0) * 8 / 1e6 / Math.Max(.1, t - t0);
        }

        public List<Veredito> Avaliar()
        {
            var l = new List<Veredito>(); Action<int, string, string> v = (n, t, x) => l.Add(new Veredito { Nivel = n, Titulo = t, Texto = x });
            if (Sem) { v(2, "O PC está sem rede", "Confira o cabo ou o Wi-Fi e teste de novo."); return l; }
            var j = Jogo; bool casa = Roteador != null && Roteador.Responde && (Roteador.Media > 10 || Roteador.Oscila > 8 || Roteador.Perda >= 5);
            if (j == null && ErroVel != "" && Down <= 0 && Up <= 0) { v(2, "Sem acesso à internet", "O PC está ligado à rede, mas nada respondeu lá fora. Reinicie o roteador; se continuar, fale com o provedor."); return l; }
            if (j == null) v(1, "Esta rede bloqueia o ping", "A internet funciona, mas não dá para medir o ping daqui. É comum em redes de empresa e em algumas VPNs.");
            else
            {
                int n = j.Media > 90 || j.Perda >= 7 || j.Oscila > 25 ? 2 : j.Media > 50 || j.Perda > 0 || j.Oscila > 10 ? 1 : 0; string o = j.Perda > 0 ? "Alguns pacotes se perderam (" + j.Perda.ToString("0") + "%). É isso que faz o boneco voltar e o tiro não registrar." : j.Oscila > 10 ? "O ping fica subindo e descendo, o que causa travadinhas." : j.Media > 50 ? "O ping está alto, e a resposta dos comandos demora mais." : "Ping baixo, estável e sem perda.";
                v(n, n == 0 ? "Boa para jogar online" : n == 1 ? "Dá para jogar, com ressalvas" : "Ruim para jogar online", o);
            }
            // Muitos roteadores ignoram parte dos pings. Só é defeito se a internet lá fora também estiver ruim.
            if (casa && j != null && l[0].Nivel > 0) v(2, "O problema começa dentro de casa", Cabo ? "A resposta do roteador já chega ruim. Troque o cabo ou a porta e reinicie o roteador." : "O Wi-Fi está falhando antes de chegar na internet. Use cabo, ou chegue mais perto do roteador e prefira a rede de 5 GHz.");
            else if (j != null && l[0].Nivel > 0 && Roteador != null && Roteador.Responde) v(1, "Sua rede de casa está boa", "A demora acontece depois do roteador. Se for sempre assim, mostre este teste ao provedor.");
            if (PingOcupado > 0) { double d = PingOcupado - PingLivre; if (d > 30) v(d > 100 ? 2 : 1, "O ping sobe quando alguém baixa algo", "Foi de " + Ms(PingLivre) + " para " + Ms(PingOcupado) + " com a internet ocupada. Pause downloads e vídeos ao jogar, ou ative o controle de banda (QoS) no roteador."); else v(0, "Aguenta jogar com download aberto", "O ping quase não mudou com a internet ocupada: " + Ms(PingLivre) + " para " + Ms(PingOcupado) + "."); }
            if (Down > 0) { double min = 50 * 8000 / Down / 60; v(Down < 10 ? 2 : Down < 50 ? 1 : 0, Down < 10 ? "Download lento" : Down < 50 ? "Download razoável" : "Download bom", "Um jogo de 50 GB levaria uns " + (min >= 90 ? (min / 60).ToString("0.#") + " horas" : Math.Max(1, min).ToString("0") + " minutos") + "."); }
            if (Up > 0 && Up < 8) v(1, "Upload baixo para transmitir", "Lives em 1080p pedem uns 8 Mbps. Para só jogar, não atrapalha.");
            if (Cabo && LinkMbps > 0 && LinkMbps <= 100 && Down > 80) v(1, "O cabo está limitando a velocidade", "A ligação está em 100 Mbps. Um cabo Cat5e ou melhor, numa porta Gigabit, libera o resto do seu plano, se ele for maior.");
            if (Pausa > 0) v(1, "Velocidade só daqui a pouco", "O servidor de teste aceita poucos testes por hora. Tente a velocidade de novo em " + Pausa + (Pausa == 1 ? " minuto" : " minutos") + ". O ping pode ser testado quantas vezes quiser.");
            else if (ErroVel != "") v(1, "Não consegui medir a velocidade", "O ping foi medido, mas o servidor de teste falhou: " + ErroVel);
            return l;
        }
        public static string Ms(double v) { return v < 1 ? "menos de 1 ms" : v.ToString("0") + " ms"; }
    }

    class GraficoPing : FrameworkElement
    {
        readonly List<double> l = new List<double>(); public GraficoPing() { Height = 130; }
        public void Limpar() { l.Clear(); InvalidateVisual(); }
        public void Add(double v) { l.Add(v); if (l.Count > 90) l.RemoveAt(0); InvalidateVisual(); }
        public string Resumo() { var b = l.Where(x => x >= 0).ToList(); return b.Count == 0 ? "Sem resposta" : "Agora " + (l.Last() < 0 ? "sem resposta" : TesteRede.Ms(l.Last())) + "  ·  média " + TesteRede.Ms(b.Average()) + "  ·  pior " + TesteRede.Ms(b.Max()) + "  ·  perdidos " + (l.Count - b.Count); }
        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight - 8, topo = 50; foreach (var t in new[] { 50.0, 100, 200, 500, 1000 }) { topo = t; if (l.Count == 0 || l.Max() <= t) break; } var g = new Pen(Tinta.Trilha, 1); g.Freeze();
            for (int i = 0; i <= 2; i++) { double y = Math.Round(h * i / 2) + .5; dc.DrawLine(g, new Point(52, y), new Point(w, y)); dc.DrawText(Tinta.T((topo - topo * i / 2).ToString("0") + " ms", 11, Tinta.Suave), new Point(0, Math.Max(0, Math.Min(y - 7, h - 10)))); }
            double p = (w - 52) / 89, x0 = w - Math.Max(0, l.Count - 1) * p; var c = new Pen(Tinta.Ciano, 2); c.Freeze(); var ruim = new Pen(Tinta.Vermelho, 3); ruim.Freeze();
            for (int i = 0; i < l.Count; i++) if (l[i] < 0) dc.DrawLine(ruim, new Point(x0 + i * p, 0), new Point(x0 + i * p, h)); else if (i > 0 && l[i - 1] >= 0) dc.DrawLine(c, new Point(x0 + (i - 1) * p, h * (1 - Math.Min(1, l[i - 1] / topo))), new Point(x0 + i * p, h * (1 - Math.Min(1, l[i] / topo))));
        }
    }

    class Rede
    {
        readonly Tela t; readonly Window w; readonly Button testar; readonly TextBlock estado; readonly StackPanel saida = new StackPanel(); TesteRede atual;
        readonly Medidor ping = new Medidor("Ping", 1, 2), osc = new Medidor("Variação", 1, 2), down = new Medidor("Download", 1, 2), up = new Medidor("Upload", 1, 2);
        readonly GraficoPing graf = new GraficoPing(); readonly TextBlock vivo; readonly Button seguir; readonly DispatcherTimer rel = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; bool pingando;
        public bool Ocupado { get { return atual != null; } }
        public Rede(Tela tela, StackPanel onde)
        {
            t = tela; w = t.W; var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 4 }; foreach (var m in new[] { ping, osc, down, up }) { m.Definir(0, 0, "-", ""); g.Children.Add(m); } onde.Children.Add(g);
            testar = new Button { Content = "Testar internet", Style = (Style)w.FindResource("Principal") }; testar.Click += (o, e) => { if (atual != null) atual.Parar(); else Testar(); };
            estado = Tx("Leva uns 20 segundos e usa até 300 MB. Feche downloads antes, para o resultado sair certo.", Tinta.Suave, 13); estado.VerticalAlignment = VerticalAlignment.Center;
            var d = new DockPanel { Margin = new Thickness(0, 6, 0, 16) }; DockPanel.SetDock(testar, Dock.Left); d.Children.Add(testar); d.Children.Add(estado); onde.Children.Add(d); onde.Children.Add(saida);
            vivo = Tx("Deixe ligado enquanto joga para ver se o ping pula. As barras vermelhas são respostas perdidas.", Tinta.Suave, 13); vivo.Margin = new Thickness(0, 0, 0, 12); seguir = new Button { Content = "Acompanhar", Margin = new Thickness(14, 0, 0, 0) }; seguir.Click += (o, e) => Seguir(!rel.IsEnabled);
            var c = new DockPanel(); DockPanel.SetDock(seguir, Dock.Right); c.Children.Add(seguir); var ti = Tx("Ping ao vivo", null, 16, true); ti.VerticalAlignment = VerticalAlignment.Center; c.Children.Add(ti); var s = new StackPanel(); s.Children.Add(c); s.Children.Add(vivo); s.Children.Add(graf); onde.Children.Add(Cartao(s));
            onde.Children.Add(Tx("A velocidade é medida com os servidores públicos de teste da Cloudflare.", Tinta.Suave, 12)); rel.Tick += (o, e) => Bater(); w.Closed += (o, e) => { rel.Stop(); if (atual != null) atual.Parar(); };
        }
        TextBlock Tx(string s, Brush c = null, double tam = 14, bool forte = false) { return new TextBlock { Text = s, Foreground = c ?? Tinta.Texto, FontSize = tam, FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }; }
        Border Cartao(UIElement c) { return new Border { Style = (Style)w.FindResource("Cartao"), Child = c }; }
        void Seguir(bool liga) { rel.IsEnabled = liga; seguir.Content = liga ? "Parar" : "Acompanhar"; if (liga) { graf.Limpar(); Bater(); } }
        void Bater() { if (pingando) return; pingando = true; t.EmFundo(() => Alvo.Um(IPAddress.Parse("1.1.1.1")), v => { pingando = false; if (!rel.IsEnabled) return; graf.Add(v); vivo.Text = graf.Resumo(); }); }
        static string Mb(double v) { return v >= 100 ? v.ToString("0") : v.ToString("0.0"); }
        void Mostrar(TesteRede r)
        {
            var j = r.Jogo; if (j != null && r.PingPronto) { ping.Definir(j.Media, j.Media > 90 ? 2 : j.Media > 50 ? 1 : 0, j.Media < 1 ? "<1" : j.Media.ToString("0"), "ms"); osc.Definir(j.Oscila * 3, j.Oscila > 25 ? 2 : j.Oscila > 10 ? 1 : 0, j.Oscila.ToString("0.0"), "ms"); }
            // Escala logarítmica: 1 Gbps enche o arco e 10 Mbps fica em um terço.
            if (r.Down > 0) down.Definir(Math.Log10(Math.Max(1, r.Down)) / 3 * 100, r.Down < 10 ? 2 : r.Down < 50 ? 1 : 0, Mb(r.Down), "Mbps"); if (r.Up > 0) up.Definir(Math.Log10(Math.Max(1, r.Up)) / 3 * 100, r.Up < 3 ? 2 : r.Up < 8 ? 1 : 0, Mb(r.Up), "Mbps");
        }
        public void Testar()
        {
            var r = atual = new TesteRede(); bool parou = false; saida.Children.Clear(); foreach (var m in new[] { ping, osc, down, up }) m.Definir(0, 0, "...", ""); testar.Content = "Parar"; estado.Text = "Preparando..."; bool seguia = rel.IsEnabled; if (seguia) Seguir(false); RoutedEventHandler h = (o, e) => parou = true; testar.Click += h;
            t.EmFundo(() => { try { r.Rodar((s, x) => w.Dispatcher.BeginInvoke(new Action(() => { if (atual != r) return; estado.Text = s; Mostrar(x); }))); return ""; } catch (Exception e) { return e.Message.Trim(); } }, erro =>
            {
                atual = null; testar.Click -= h; testar.Content = "Testar de novo"; if (seguia) Seguir(true); if (parou) { estado.Text = "Teste interrompido."; foreach (var m in new[] { ping, osc, down, up }) m.Definir(0, 0, "-", ""); return; } if (erro != "") { estado.Text = "Não foi possível testar: " + erro; return; }
                foreach (var m in new[] { ping, osc, down, up }) m.Definir(0, 0, "-", ""); Mostrar(r);
                estado.Text = (r.Ligacao == "" ? "" : r.Ligacao + ". ") + "Testado às " + DateTime.Now.ToString("HH:mm") + "."; Resultado(r);
            });
        }
        void Resultado(TesteRede r)
        {
            foreach (var v in r.Avaliar())
            {
                var cor = v.Nivel == 2 ? Tinta.Vermelho : v.Nivel == 1 ? Tinta.Ambar : Tinta.P("#6CC08B"); var s = new StackPanel(); s.Children.Add(Tx(v.Titulo, cor, 14, true)); var x = Tx(v.Texto, Tinta.Suave); x.Margin = new Thickness(0, 4, 0, 0); s.Children.Add(x); var c = Cartao(s); c.Padding = new Thickness(16, 12, 16, 12); saida.Children.Add(c);
            }
            if (r.Alvos.Count == 0) return; var g = new Grid(); foreach (var k in new[] { 2.2, 1, 1, 1 }) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(k, GridUnitType.Star) }); int li = 0;
            Action<string[], bool, Brush> por = (cs, cab, cor) => { g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); for (int i = 0; i < cs.Length; i++) { var x = Tx(cs[i], cab ? Tinta.Suave : i == 3 ? cor : Tinta.Texto, 13); x.Margin = new Thickness(0, 6, 10, 6); Grid.SetRow(x, li); Grid.SetColumn(x, i); g.Children.Add(x); } li++; };
            por(new[] { "Distância até", "Ping", "Variação", "Perda" }, true, null); foreach (var a in r.Alvos) por(a.Responde ? new[] { a.Nome + ", " + a.Dica, TesteRede.Ms(a.Media), a.Oscila.ToString("0.0") + " ms", a.Perda.ToString("0") + "%" } : new[] { a.Nome + ", " + a.Dica, "não responde", "", "" }, false, a.Perda > 0 && a != r.Roteador ? Tinta.Vermelho : Tinta.Texto); saida.Children.Add(Cartao(g));
        }
#if TESTE
        public void Cena(ScrollViewer s) { Seguir(true); s.ScrollToEnd(); }
        public static void Provar(string saida)
        {
            var b = new System.Text.StringBuilder(); Action<string, bool> ok = (n, c) => b.AppendLine((c ? "PASSOU: " : "FALHOU: ") + n);
            Func<double[], int, Alvo> al = (ts, env) => new Alvo { Nome = "x", End = IPAddress.Loopback, Tempos = ts.ToList(), Enviados = env }; Func<Alvo, Alvo, TesteRede> te = (rot, fora) => new TesteRede { Roteador = rot, Alvos = new List<Alvo> { rot, fora }, Down = 300, Up = 100, PingLivre = 10, PingOcupado = 15 };
            ok("calcula média, variação e perda", al(new double[] { 10, 20, 10 }, 4).Media > 13 && al(new double[] { 10, 20, 10 }, 4).Oscila == 10 && al(new double[] { 10, 20, 10 }, 4).Perda == 25);
            var bom = al(new double[] { 1, 1, 1 }, 3); var r = te(bom, al(new double[] { 12, 13, 12 }, 3)); ok("internet boa só tem notas boas", r.Avaliar().All(v => v.Nivel == 0));
            r = te(bom, al(new double[] { 12, 13, 12 }, 4)); ok("perda de pacotes reprova e aponta o provedor", r.Avaliar()[0].Nivel == 2 && r.Avaliar().Any(v => v.Titulo.StartsWith("Sua rede de casa")));
            r = te(al(new double[] { 40, 2, 60 }, 3), al(new double[] { 60, 20, 90 }, 3)); ok("Wi-Fi ruim aponta para dentro de casa", r.Avaliar().Any(v => v.Texto.Contains("5 GHz"))); r = te(bom, al(new double[] { 12 }, 1)); r.PingOcupado = 180; ok("avisa quando o download atrapalha o ping", r.Avaliar().Any(v => v.Nivel == 2 && v.Titulo.StartsWith("O ping sobe")));
            r = te(al(new double[] { 1, 1 }, 4), al(new double[] { 12, 12 }, 2)); ok("roteador que ignora ping não é culpado", r.Avaliar().All(v => v.Nivel == 0));
            r = te(bom, al(new double[0], 5)); ok("ping bloqueado não vira internet ruim", r.Avaliar()[0].Titulo.Contains("bloqueia")); r.ErroVel = "x"; r.Down = r.Up = 0; ok("sem internet é avisado", r.Avaliar()[0].Titulo.StartsWith("Sem acesso")); r = te(bom, al(new double[] { 12 }, 1)); r.Cabo = true; r.LinkMbps = 100; r.Down = 94; ok("avisa do cabo de 100 Mbps", r.Avaliar().Any(v => v.Titulo.StartsWith("O cabo")));
            r = te(bom, al(new double[] { 12 }, 1)); r.Down = 0; r.ErroVel = "429"; r.Pausa = 40; ok("limite do servidor vira aviso claro", r.Avaliar().Any(v => v.Texto.Contains("40 minutos")) && !r.Avaliar().Any(v => v.Texto.Contains("429")));
            { var q = new TesteRede(); var c = Stopwatch.StartNew(); q.Rodar((s, x) => { }); b.AppendLine(string.Format("REAL {0:0}s {1} | down {2:0.0} up {3:0.0} | livre {4:0.0} ocupado {5:0.0} | erro '{6}' | {7}", c.Elapsed.TotalSeconds, q.Ligacao, q.Down, q.Up, q.PingLivre, q.PingOcupado, q.ErroVel, string.Join("; ", q.Alvos.Select(a => a.Nome + " " + a.Media.ToString("0.0") + "/" + a.Oscila.ToString("0.0") + "/" + a.Perda + "%")))); foreach (var v in q.Avaliar()) b.AppendLine("   " + v.Nivel + " " + v.Titulo + ": " + v.Texto); }
            var pr = new TesteRede(); var cr = Stopwatch.StartNew(); new Thread(() => { Thread.Sleep(1500); pr.Parar(); }).Start(); pr.Rodar((s, x) => { }); ok("para quando a pessoa pede (" + cr.Elapsed.TotalSeconds.ToString("0.0") + "s)", cr.Elapsed.TotalSeconds < 4); File.WriteAllText(saida, b.ToString(), new System.Text.UTF8Encoding(true));
        }
#endif
    }
}
