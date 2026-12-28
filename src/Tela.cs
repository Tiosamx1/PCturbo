using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using Path = System.IO.Path;

namespace PCTurbo
{
    class Tela
    {
        public readonly Window W;
        readonly string capturar;
        readonly UsoCpu uso = new UsoCpu();
        readonly Perfil perfil;
        SensorAsus sensor;
        volatile bool fechando; bool capturou;
        double? ultimaTemp;
        volatile Diagnostico diag;
        Medicao med;
        List<Ajuste> ajustes;
        Cena3D cena;
        Assistente assistente;
        Central central; Compra compra; Rede rede;
        internal Diagnostico Diag { get { return diag; } }
        readonly Medidor mCpu = new Medidor("Processador", 75, 88), mGpu = new Medidor("Placa de vídeo", 75, 84), mVram = new Medidor("Memória de vídeo", 85, 95), mRam = new Medidor("Memória RAM", 80, 92);
        readonly Grafico hist = new Grafico();
        readonly Stopwatch relogio = Stopwatch.StartNew();
        double ultimoQuadro;
        readonly Dictionary<string, TextBlock> etq = new Dictionary<string, TextBlock>();
        readonly Dictionary<string, Polyline> linhas = new Dictionary<string, Polyline>();
        readonly DispatcherTimer remontar = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(180) };

        T A<T>(string n) where T : class { return W.FindName(n) as T; }
        void Txt(string n, string v) { A<TextBlock>(n).Text = v; }
        internal void Rodape(string v) { Txt("Rodape", v); }
        void Clique(string n, Action f) { A<Button>(n).Click += (o, e) => f(); }

        public Tela(string cap, string arqPerfil)
        {
            capturar = cap; perfil = new Perfil(arqPerfil);
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Janela.xaml")) W = (Window)XamlReader.Load(s);
            Clique("Analisar", Analisar); Clique("SalvarRel", Salvar); Clique("Aplicar", Aplicar); Clique("Desfazer", Desfazer); Clique("Medir", Medir);
            Clique("Fechar", W.Close); Clique("Minimizar", () => W.WindowState = WindowState.Minimized);
            Clique("Maximizar", () => W.WindowState = W.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized);
            W.StateChanged += (o, e) => { if (W.WindowState == WindowState.Minimized) Aliviar(); };
            W.StateChanged += (o, e) => A<Grid>("Raiz").Margin = new Thickness(W.WindowState == WindowState.Maximized ? 7 : 0); // sem isso as bordas saem da tela
            Clique("PecasReais", () => { AbrirAssistente(); if (assistente != null) assistente.Ir(4); }); Clique("Editar", AbrirAssistente); Clique("AvisoRevisar", () => { FecharAviso(); AbrirAssistente(); }); Clique("AvisoOk", FecharAviso);
            Clique("Separar", () => { if (cena == null) return; cena.Aberto = !cena.Aberto; A<Button>("Separar").Content = cena.Aberto ? "Montar peças" : "Separar peças"; });
            Clique("Centralizar", () => { if (cena != null) { cena.Reiniciar(); Partes(); } });
            Clique("Ampliar", () => A<TabControl>("Abas").SelectedIndex = A<TabControl>("Abas").SelectedIndex == 1 ? 0 : 1);
            Clique("Luzes", TrocarLuz);
            A<ItemsControl>("ListaInicio").AddHandler(System.Windows.Controls.Primitives.ButtonBase.ClickEvent, new RoutedEventHandler(MudarInicio));
            foreach (var m in new[] { mCpu, mGpu, mVram, mRam }) A<Panel>("Medidores").Children.Add(m);
            A<Border>("HistGrafico").Child = hist;
            A<TabControl>("Abas").SelectionChanged += (o, e) => { if (e.OriginalSource == A<TabControl>("Abas")) Arrumar(); };
            remontar.Tick += (o, e) => { remontar.Stop(); MontarCena(); };
            foreach (var id in new[] { "cpu", "ram", "gpu" })
            {
                linhas[id] = new Polyline { Stroke = Tinta.Ciano, StrokeThickness = 1, Opacity = .55 }; A<Canvas>("Etiquetas").Children.Add(linhas[id]);
                etq[id] = new TextBlock { FontFamily = new FontFamily("Bahnschrift, Segoe UI"), FontSize = 15, Foreground = Tinta.Texto, Background = Tinta.P("#C00A0E14"), Padding = new Thickness(0, 1, 4, 1) }; A<Canvas>("Etiquetas").Children.Add(etq[id]);
            }
            Mouse3D();
            central = new Central(this, A<WrapPanel>("OtNav"), A<Grid>("OtCorpo"), A<DockPanel>("OtWindows"));
            compra = new Compra(this, A<StackPanel>("Orcamento")); rede = new Rede(this, A<StackPanel>("Internet"));
            W.Closed += (o, e) => fechando = true;
            W.Loaded += (o, e) => { CarregarAjustes(); CarregarInicio(); new Thread(Laco) { IsBackground = true }.Start(); A<Canvas>("Etiquetas").Children.Add(pulso); CompositionTarget.Rendering += Quadro; Analisar(); new Thread(VigiarVersao) { IsBackground = true }.Start(); };
            Clique("Atualizar", Atualizar);
        }

        // ---------- atualização ----------
        Atualizacao nova; bool baixando;
        void VigiarVersao()
        {
            Atualizacao.ApagarAntigo();
            while (!fechando)
            {
                Atualizacao a = null; bool falhou = false; try { a = Atualizacao.Procurar(); } catch (Exception) { falhou = true; } // sem internet, tenta de novo em 5 minutos
                if (a != null) W.Dispatcher.BeginInvoke(new Action(() => Oferecer(a)));
                for (int i = 0; i < (falhou ? 300 : 3600) && !fechando; i++) Thread.Sleep(1000);
            }
        }
        void Oferecer(Atualizacao a)
        {
            if (baixando) return; nova = a; var b = A<Button>("Atualizar"); b.Content = "Atualizar para a versão " + Atualizacao.Curta(a.Versao); b.Visibility = Visibility.Visible;
            if (a.Notas != "") b.ToolTip = new TextBlock { Text = a.Notas.Length > 900 ? a.Notas.Substring(0, 900) + "..." : a.Notas, TextWrapping = TextWrapping.Wrap, MaxWidth = 420 };
            Rodape("Saiu a versão " + Atualizacao.Curta(a.Versao) + " do PC Turbo. Clique em Atualizar, no alto da janela.");
#if TESTE
            if (Environment.GetEnvironmentVariable("PCTURBO_CLICAR") != null) Atualizar();
#endif
        }
        // Mostra o preço de hoje nas sugestões gerais da aba Upgrades.
        internal void PrecosHoje(List<Produto> ps)
        {
            foreach (var u in diag.Upgrades.Where(x => x.Filtro != null)) { if (u.CustoBase == null) u.CustoBase = u.Custo; string p = Orcamento.Desde(ps, u.Filtro); u.Custo = p == "" ? u.CustoBase : p; }
            A<ItemsControl>("ListaUpgrades").ItemsSource = null; A<ItemsControl>("ListaUpgrades").ItemsSource = diag.Upgrades;
        }
        void Atualizar()
        {
            if (nova == null || baixando) return; if (central.Ocupado) { Rodape("Espere a tarefa atual terminar para atualizar."); return; }
            baixando = true; var a = nova; var b = A<Button>("Atualizar"); b.IsEnabled = false; b.Content = "Baixando...";
            EmFundo(() => { try { return Tuple.Create(a.Baixar(p => W.Dispatcher.BeginInvoke(new Action(() => b.Content = "Baixando " + p + "%"))), ""); } catch (Exception e) { return Tuple.Create((string)null, e.Message.Trim()); } }, r =>
            {
                string erro = r.Item2;
                if (r.Item1 != null) try { Atualizacao.Trocar(r.Item1, string.Join(" ", Environment.GetCommandLineArgs().Skip(1).Select(x => "\"" + x + "\""))); W.Close(); return; } catch (Exception e) { erro = e.Message.Trim(); }
                baixando = false; b.IsEnabled = true; b.Content = "Tentar atualizar de novo"; Rodape("Não foi possível atualizar: " + erro + ". Você continua na versão " + Atualizacao.Curta(Atualizacao.Atual) + ".");
            });
        }

        // ---------- PC em 3D ----------
        void Mouse3D()
        {
            var b = A<Border>("Palco"); Point ini = new Point(), ult = new Point(); bool arr = false;
            b.MouseLeftButtonDown += (o, e) => { ini = ult = e.GetPosition(b); arr = true; b.CaptureMouse(); };
            b.MouseMove += (o, e) => { if (!arr || cena == null) return; var p = e.GetPosition(b); if ((p - ini).Length > 4) cena.Arrastar(p.X - ult.X, p.Y - ult.Y); ult = p; };
            b.MouseLeftButtonUp += (o, e) =>
            {
                if (!arr) return; arr = false; b.ReleaseMouseCapture(); var p = e.GetPosition(b); if (cena == null || (p - ini).Length > 4) return;
                Escolher(cena.Acertar(e.GetPosition(A<Viewport3D>("Vista"))));
            };
            b.MouseWheel += (o, e) => { if (cena != null) cena.Zoom(e.Delta > 0 ? .9 : 1.1); e.Handled = true; };
        }
        void Escolher(string id)
        {
            if (cena == null) return;
            cena.Selecionar(id == cena.Selecionada ? null : id); Partes();
            var q = cena.Pecas.FirstOrDefault(x => x.Id == cena.Selecionada); if (q != null) Rodape(q.Nome + ": " + q.Valor);
        }
        void MontarCena()
        {
            if (diag == null) return;
            string sel = cena == null ? null : cena.Selecionada; bool ab = cena != null && cena.Aberto;
            foreach (var x in Reais.Lista(diag)) if (x.Para != null) foreach (var f in x.Faces) perfil.Atual[f.Id] = x.Para(perfil, diag);
            cena = new Cena3D(A<Viewport3D>("Vista"), diag, perfil) { Aberto = ab, Parado = !SystemParameters.ClientAreaAnimation };
            cena.Temperatura(ultimaTemp); cena.Selecionar(sel);
            A<TextBlock>("PalcoTexto").Visibility = Visibility.Collapsed; A<Button>("PecasReais").Visibility = A<Button>("Separar").Visibility = diag.Notebook ? Visibility.Collapsed : Visibility.Visible;
            Partes(); Arrumar();
        }
        void Partes()
        {
            var l = A<StackPanel>("ListaPartes"); l.Children.Clear();
            foreach (var q in cena.Pecas)
            {
                bool on = q.Id == cena.Selecionada; string id = q.Id;
                var s = new StackPanel(); s.Children.Add(new TextBlock { Text = q.Nome, Foreground = on ? Tinta.Ciano : Tinta.Suave, FontSize = 12 }); s.Children.Add(new TextBlock { Text = q.Valor, TextWrapping = TextWrapping.Wrap });
                var b = new Button { Content = s, HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 6), Background = on ? Tinta.P("#0F3339") : Tinta.P("#0E151D"), BorderBrush = on ? Tinta.Ciano : Tinta.P("#1A2530") };
                s.Width = 280; b.Click += (o, e) => Escolher(id); l.Children.Add(b);
            }
        }
        void TrocarLuz()
        {
            string[] m = { "arco", "temp", "#22D3EE", "#3B6BFF", "#8B5CF6", "#FF3DA5", "#FF3B3B", "#FF8A1F", "#2EE66B", "#F2F6FF" }, n = { "arco-íris", "pela temperatura do processador", "ciano", "azul", "roxo", "rosa", "vermelho", "laranja", "verde", "branco" };
            int i = (Array.IndexOf(m, perfil.Luz) + 1) % m.Length; perfil["luz"] = m[i]; if (cena != null) cena.ModoLuz = m[i];
            Rodape("Luzes: " + n[i] + "."); if (perfil.Completo) perfil.Salvar();
        }
        // O mesmo PC em 3D fica ao lado de todas as abas; em "Meu PC" ele ocupa quase a tela toda.
        void Arrumar()
        {
            bool grande = A<TabControl>("Abas").SelectedIndex == 1 && assistente == null; var b = A<Border>("Palco");
            bool ot = A<TabControl>("Abas").SelectedIndex == 3 && assistente == null; if (assistente == null) A<ColumnDefinition>("ColPc").Width = new GridLength(ot ? 330 : 450);
            A<StackPanel>("PalcoBotoes").Visibility = cena == null || ot ? Visibility.Collapsed : Visibility.Visible; if (ot) central.Entrar();
            Grid.SetColumn(b, grande ? 1 : 2); Grid.SetColumnSpan(b, grande ? 2 : 1); b.Margin = new Thickness(grande ? 368 : 0, 0, 16, 0);
            A<Button>("Ampliar").Content = grande ? "Reduzir" : "Ampliar"; A<Button>("Ampliar").Visibility = assistente == null ? Visibility.Visible : Visibility.Collapsed;
            if (!grande && cena != null && cena.Selecionada != null) { cena.Selecionar(null); Partes(); }
        }
#if TESTE
        readonly List<double> fps = new List<double>(), custo = new List<double>(); double fpsIni; TimeSpan fpsCpu; int fpsN;
#endif
        readonly Line pulso = new Line { Stroke = Tinta.P("#01000000"), StrokeThickness = 1, X2 = .2 };
        void Quadro(object o, EventArgs e)
        {
            // Vai no ritmo do monitor, até cerca de 120 quadros com todas as peças. Fora da tomada fica em 30 quadros, e para quando a janela não está em uso, para não gastar a placa de vídeo durante o jogo.
            double t = relogio.Elapsed.TotalSeconds, dt = t - ultimoQuadro;
            if (cena == null || dt < (SystemParameters.PowerLineStatus == PowerLineStatus.Offline ? .03 : .001) || capturar != null || W.WindowState == WindowState.Minimized || !W.IsActive && Environment.GetEnvironmentVariable("PCTURBO_FPS") == null) return;
            ultimoQuadro = t; cena.Atualizar(t, Math.Min(dt, .1)); Prender();
            pulso.X2 = pulso.X2 > .5 ? .2 : .8; // risco invisível que muda sempre: mantém o WPF no ritmo do monitor; só com o 3D mudando ele cai para o relógio do Windows, uns 70 quadros
#if TESTE
            string ex_ = Environment.GetEnvironmentVariable("PCTURBO_EXP") ?? ""; if (ex_.Contains("R")) cena.Arrastar(2, 0); if (ex_.Contains("S") && cena.Selecionada == null) cena.Selecionar("gpu");
            string qf = Environment.GetEnvironmentVariable("PCTURBO_FPS");
            if (qf != null && diag != null)
            {
                if (fps.Count == 0) { fpsCpu = Process.GetCurrentProcess().TotalProcessorTime; fpsIni = t; } if (t - fpsIni > 3 && fps.Count < 100000) { if (fpsN == 0) fpsCpu = Process.GetCurrentProcess().TotalProcessorTime; fpsN++; } fps.Add(dt * 1000); custo.Add((relogio.Elapsed.TotalSeconds - t) * 1000);
                if (t - fpsIni > 6) { var l = fps.Skip(fps.Count - fpsN).OrderBy(x => x).ToList(); var u = custo.Skip(custo.Count - fpsN).OrderBy(x => x).ToList(); File.WriteAllText(qf, string.Format("quadros/s {0:0} | mediana {1:0.00} ms | 99% ate {2:0.00} ms | pior {3:0.0} ms | custo mediano {4:0.00} ms | CPU {5:0.0} nucleos", fpsN / 3.0, l[l.Count / 2], l[l.Count * 99 / 100], l.Last(), u[u.Count / 2], (Process.GetCurrentProcess().TotalProcessorTime - fpsCpu).TotalSeconds / 3)); W.Close(); }
            }
#endif
        }
        // Devolve ao Windows a memória que sobrou: ao minimizar e ao sair da escolha de peças.
        void Aliviar() { new Thread(() => { Thread.Sleep(1500); Reais.Liberar(); }) { IsBackground = true }.Start(); }
        void Prender()
        {
            var v = A<Viewport3D>("Vista"); double w = v.ActualWidth, h = v.ActualHeight; bool foco = cena.Selecionada != null || cena.Aberto;
            foreach (var id in etq.Keys.ToList())
            {
                var pt = cena.NaTela(id); var t = etq[id]; var l = linhas[id]; bool ver = pt.HasValue && t.Text != "" && !foco;
                t.Visibility = l.Visibility = ver ? Visibility.Visible : Visibility.Collapsed; if (!ver) continue;
                bool dir = id == "ram", baixo = id == "gpu"; t.Measure(new Size(400, 60));
                double x = dir ? w - 18 - t.DesiredSize.Width : 18, y = baixo ? h - 106 : 18, by = baixo ? y - 5 : y + t.DesiredSize.Height + 4;
                Canvas.SetLeft(t, x); Canvas.SetTop(t, y);
                double x2 = dir ? x : x + t.DesiredSize.Width;
                l.Points = new PointCollection { new Point(dir ? w - 18 : 18, by), new Point(x2, by), pt.Value };
            }
        }

        // ---------- primeiro acesso ----------
        void AbrirAssistente()
        {
            if (diag == null) { Rodape("Espere a leitura do computador terminar."); return; }
            foreach (var x in Reais.Lista(diag)) if (x.Para != null) foreach (var f in x.Faces) perfil.Atual[f.Id] = x.Para(perfil, diag);
            A<ColumnDefinition>("ColPc").Width = new GridLength(560);
            assistente = new Assistente(W, A<Grid>("Assistente"), perfil, diag, () => { remontar.Stop(); remontar.Start(); }, () =>
            {
                assistente = null; A<ColumnDefinition>("ColPc").Width = new GridLength(450); perfil.Lembrar(diag.Assinatura());
                try { perfil.Salvar(); } catch (Exception x) { Rodape("Não foi possível salvar o setup: " + x.Message); }
                A<TabControl>("Abas").SelectedIndex = 1; Arrumar(); MontarCena(); Analisar(); Aliviar();
            }, () => { remontar.Stop(); assistente = null; A<ColumnDefinition>("ColPc").Width = new GridLength(450); Arrumar(); MontarCena(); Aliviar(); });
            Arrumar();
        }
        void FecharAviso() { A<Border>("Aviso").Visibility = Visibility.Collapsed; }
        void VerMudancas()
        {
            var agora = diag.Assinatura(); var m = perfil.Mudancas(agora); if (m.Count == 0) return;
            if (m.Any(x => x.StartsWith("Memória"))) perfil["ram.marca"] = diag.RamMarcas;
            perfil.Lembrar(agora); try { perfil.Salvar(); } catch (IOException) { }
            Txt("AvisoTexto", "Seu setup mudou, e o PC em 3D já foi atualizado. " + string.Join(". ", m) + "." + (m.Any(x => x.StartsWith("Processador")) ? " Trocou o cooler também?" : ""));
            A<Border>("Aviso").Visibility = Visibility.Visible;
        }

        internal void EmFundo<T>(Func<T> f, Action<T> depois)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                T r = default(T); Exception erro = null;
                try { r = f(); } catch (Exception e) { erro = e; }
                if (!fechando) W.Dispatcher.BeginInvoke(new Action(() => { if (erro != null) Rodape("Não foi possível concluir: " + erro.Message); else depois(r); }));
            });
        }

        void Laco()
        {
            sensor = new SensorAsus(); GpuGenerica gen = null; LeituraGpu ultima = null; int volta = 0;
            while (!fechando)
            {
                var a = new Amostra();
                uso.Atualizar(); a.Cpu = uso.Total; a.Nucleo = uso.MaiorNucleo;
                a.CpuTemp = ultimaTemp = sensor.Ler();
                var dg = diag;
                if (dg == null || dg.Nv != null) a.Gpu = Nvidia.Ler();
                else { if (gen == null) gen = new GpuGenerica(dg.VramGB); if (volta++ % 2 == 0) ultima = gen.Ler(); a.Gpu = ultima; }
                Memoria.Ler(out a.RamUsada, out a.RamTotal);
                W.Dispatcher.BeginInvoke(new Action(() => Mostrar(a)));
                Thread.Sleep(1000);
            }
            sensor.Dispose();
        }

        void Mostrar(Amostra a)
        {
            bool tc = a.CpuTemp.HasValue; double ram = 100 * a.RamUsada / a.RamTotal;
            mCpu.Definir(a.Cpu, tc ? a.CpuTemp.Value : 0, tc ? a.CpuTemp.Value.ToString("0") + " °C" : a.Cpu.ToString("0") + "%", tc ? "uso " + a.Cpu.ToString("0") + "%" : "de uso");
            mCpu.ToolTip = tc ? null : "Temperatura indisponível: " + sensor.Motivo;
            if (a.Gpu != null)
            {
                bool tg = a.Gpu.Temp > 0; double vr = a.Gpu.MemTotalGB > 0 ? 100 * a.Gpu.MemUsadaGB / a.Gpu.MemTotalGB : 0;
                mGpu.Definir(a.Gpu.Uso, a.Gpu.Temp, tg ? a.Gpu.Temp + " °C" : a.Gpu.Uso + "%", tg ? "uso " + a.Gpu.Uso + "%" : "de uso");
                mVram.Definir(vr, vr, a.Gpu.MemUsadaGB.ToString("0.0") + " GB", "de " + a.Gpu.MemTotalGB.ToString("0.0") + " GB");
                etq["gpu"].Text = "Placa de vídeo  " + (tg ? a.Gpu.Temp + " °C  " : "") + a.Gpu.Uso + "%";
            }
            else { mGpu.Definir(0, 0, "Sem leitura", ""); mVram.Definir(0, 0, "Sem leitura", ""); }
            mRam.Definir(ram, ram, a.RamUsada.ToString("0.0") + " GB", "de " + a.RamTotal.ToString("0") + " GB");
            etq["cpu"].Text = "Processador  " + (tc ? a.CpuTemp.Value.ToString("0") + " °C  " : "") + a.Cpu.ToString("0") + "%"; etq["ram"].Text = "RAM  " + ram.ToString("0") + "%";
            hist.Add(a.Cpu, a.Gpu == null ? 0 : a.Gpu.Uso);
            if (cena != null) { cena.Temperatura(a.CpuTemp); if (!W.IsActive) Prender(); }
            if (med != null) { med.Add(a); Txt("MedirTexto", "Medindo há " + TimeSpan.FromSeconds(med.Quantidade).ToString(@"mm\:ss") + ". Pode abrir o jogo."); }
        }

        void Medir()
        {
            if (med == null) { med = new Medicao(); A<Button>("Medir").Content = "Parar e ver resultado"; Txt("MedirTexto", "Medindo. Pode abrir o jogo."); }
            else { Txt("MedirTexto", med.Resumo()); med = null; A<Button>("Medir").Content = "Iniciar medição"; }
        }

        void Analisar()
        {
            A<Button>("Analisar").IsEnabled = false; Rodape("Analisando o computador...");
            EmFundo(() => { Thread.Sleep(1500); return Diagnostico.Executar(ultimaTemp, perfil); }, d =>
            {
                diag = d; A<Button>("Analisar").IsEnabled = true;
                A<ItemsControl>("ListaProblemas").ItemsSource = d.Problemas.Count > 0 ? d.Problemas : new List<Problema> { new Problema { Titulo = "Nenhum problema encontrado", Texto = "Seu PC está em ordem." } };
                A<ItemsControl>("ListaPecas").ItemsSource = d.Linhas; A<ItemsControl>("ListaUpgrades").ItemsSource = d.Upgrades;
                Txt("Nota", d.Nota.ToString());
                int g = d.Problemas.Count(p => p.Peso >= 20), m = d.Problemas.Count(p => p.Peso >= 8 && p.Peso < 20), i = d.Problemas.Count(p => p.Peso < 8);
                Txt("NotaTexto", "Críticos: " + g + "   ·   Atenção: " + m + "   ·   Dicas: " + i + "\nVeja os detalhes na aba Diagnóstico.");
                Rodape("Análise concluída às " + DateTime.Now.ToString("HH:mm") + ".");
                if (perfil.Completo) VerMudancas();
                MontarCena();
                if (!perfil.Completo && assistente == null) AbrirAssistente();
                if (capturar != null && !capturou) { capturou = true; Capturar(); }
            });
        }

        void Salvar()
        {
            if (diag == null) { Rodape("Espere a análise terminar."); return; }
            var s = new SaveFileDialog { FileName = "Relatório do PC.txt", Filter = "Texto|*.txt" };
            if (s.ShowDialog(W) == true) { File.WriteAllText(s.FileName, diag.Texto(ultimaTemp, sensor.Motivo), new UTF8Encoding(true)); Rodape("Relatório salvo."); }
        }

        void CarregarAjustes() { ajustes = Ajustes.Todos(); A<ItemsControl>("ListaAjustes").ItemsSource = ajustes; }
        void CarregarInicio() { A<ItemsControl>("ListaInicio").ItemsSource = ItemInicio.Listar(); }

        void Executar(List<Ajuste> l, Action<Ajuste> f, string feito)
        {
            var erros = new List<string>();
            foreach (var a in l) { try { f(a); } catch (Exception e) { erros.Add(a.Titulo + " (" + e.Message.Trim() + ")"); } }
            bool reiniciar = l.Any(a => a.Reinicia);
            CarregarAjustes();
            Rodape(erros.Count > 0 ? "Alguns ajustes falharam: " + string.Join("; ", erros) : feito + (reiniciar ? " Reinicie o PC para concluir." : ""));
        }
        void Aplicar()
        {
            var l = ajustes.Where(a => a.Marcado && !a.Feito()).ToList();
            if (l.Count == 0) { Rodape("Nenhum ajuste marcado."); return; }
            Executar(l, a => a.Aplicar(), l.Count + " ajuste(s) aplicado(s).");
        }
        void Desfazer()
        {
            var l = ajustes.Where(a => Copia.Existe(a.Id)).ToList();
            if (l.Count == 0) { Rodape("Não há ajustes do PC Turbo para desfazer."); return; }
            if (Confirmar.Perguntar(W, "Desfazer ajustes", "Estes ajustes voltam ao valor que tinham antes do PC Turbo:", l.Select(a => a.Titulo), "Desfazer", null))
                Executar(l, a => a.Desfazer(), "Ajustes desfeitos.");
        }
        void MudarInicio(object o, RoutedEventArgs e)
        {
            var c = e.OriginalSource as CheckBox; var i = c == null ? null : c.Tag as ItemInicio;
            if (i == null) return;
            bool ligar = c.IsChecked == true;
            try { i.Definir(ligar); Rodape(i.Nome + (ligar ? " vai abrir com o Windows." : " não vai mais abrir com o Windows.")); }
            catch (Exception x) { c.IsChecked = !ligar; Rodape("Não foi possível mudar " + i.Nome + ": " + x.Message.Trim()); }
        }

        // Usado só nos testes: grava uma imagem de cada tela.
        void Capturar()
        {
            Directory.CreateDirectory(capturar); int n = 0; var abas = A<TabControl>("Abas"); bool ass = assistente != null; int total = ass ? assistente.Passos : abas.Items.Count + 1;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1200) };
            string so = Environment.GetEnvironmentVariable("PCTURBO_CENTRAL"); bool ce = so != null && !ass; if (ce) total = central.Secoes;
            Action preparar = () => { if (ce) { abas.SelectedIndex = 3; central.Ir(n); } else if (ass) assistente.Ir(n); else if (n < abas.Items.Count) abas.SelectedIndex = n; else { abas.SelectedIndex = 1; cena.Aberto = true; } };
#if TESTE
            string sf = Environment.GetEnvironmentVariable("PCTURBO_FOTO");
            if (ass && sf != null) { assistente.SimularFoto(File.ReadAllText(sf)); int i0 = 0; total = 4; preparar = () => { if (i0++ == 1) assistente.UsarResposta(); assistente.Ir(n < 2 ? 1 : n); }; }
#endif
#if TESTE
            if (so == "2" && ce) { total = 5; central.Ir(0); preparar = () => { abas.SelectedIndex = 3; central.Cena(n); }; int pre = 0; Action pr2 = preparar; preparar = () => { if (pre++ > 0 || !central.Ocupado) pr2(); }; }
#endif
#if TESTE
            string orc = Environment.GetEnvironmentVariable("PCTURBO_ORCAMENTO"); if (orc != null && !ass) { ce = true; total = 3; var ov = orc.Split(';'); preparar = () => { abas.SelectedIndex = 5; if (n < ov.Length) compra.Simular(ov[n].Split(':')[0], int.Parse(ov[n].Split(':')[1])); }; total = ov.Length; }
#endif
#if TESTE
            if (Environment.GetEnvironmentVariable("PCTURBO_REDE") != null && !ass) { ce = true; total = 2; preparar = () => { abas.SelectedIndex = 6; if (n == 0) rede.Testar(); else { rede.Cena((ScrollViewer)((FrameworkElement)A<StackPanel>("Internet").Parent).Parent); W.UpdateLayout(); t.Interval = TimeSpan.FromSeconds(12); } }; }
            if (so == "3" && ce) { total = 2; preparar = () => { abas.SelectedIndex = 3; central.Ir(1); if (n == 1) central.Cena(4); }; }
#endif
#if TESTE
            string rea = Environment.GetEnvironmentVariable("PCTURBO_REAIS"); int pq = 0;
            if (rea != null && !ass)
            {
                ce = true; var cenas = rea.Split(';'); total = cenas.Length;
                preparar = () =>
                {
                    var x = cenas[n].Split(':'); if (pq != n + 1) pq = n + 1; else return;
                    if (x[0] == "tudo") { AbrirAssistente(); assistente.Ir(4); assistente.Real.Tudo(); }
                    else if (x[0] == "ver") assistente.Real.Ver(x[1]); else if (x[0] == "ajuste") assistente.Real.VerAjuste(x[1]);
                    else { if (x[0] == "depois" || x[0] == "espera") return; if (assistente != null) assistente.Concluir(); remontar.Stop(); abas.SelectedIndex = 1; Arrumar(); MontarCena(); cena.Reiniciar(); if (x[0] == "peca") cena.Selecionar(x[1]); else if (x[0] == "aberto") cena.Aberto = true; else if (x[0] == "giro") { cena.Arrastar((-24 - double.Parse(x[1])) / .35, x.Length > 2 ? (double.Parse(x[2]) - 9) / .3 : 0); } }
                };
            }
#endif
            preparar();
            t.Tick += (o, e) =>
            {
                if (ce && central.Ocupado || compra.Ocupado || rede.Ocupado || assistente != null && assistente.Real != null && assistente.Real.Ocupado) return; if (remontar.IsEnabled) return;
                W.UpdateLayout(); for (int i = 0; i < 90; i++) cena.Atualizar(3 + i * .033, .033); Prender(); W.UpdateLayout();
#if TESTE
                if (rea != null && rea.Split(';')[Math.Min(n, rea.Split(';').Length - 1)] == "espera") { if (++n >= total) { t.Stop(); W.Close(); } else preparar(); return; }
#endif
                var v = (FrameworkElement)W.Content; const double k = 1.25;
                var b = new RenderTargetBitmap((int)(W.ActualWidth * k), (int)(W.ActualHeight * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
                var f = new DrawingVisual(); using (var d = f.RenderOpen()) d.DrawRectangle(W.Background, null, new Rect(0, 0, W.ActualWidth, W.ActualHeight));
                b.Render(f); b.Render(v);
                var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var s = File.Create(Path.Combine(capturar, (ce ? "ot" : ass ? "passo" : "aba") + (n + 1) + ".png"))) p.Save(s);
                if (!ass && !ce && n == 1)
                {
                    // Confere se clicar no centro de cada peça visível seleciona alguma peça do PC.
                    var r = new StringBuilder(); foreach (var q in cena.Pecas) { var pt = cena.NaTela(q.Id); r.AppendLine(q.Id + " -> " + (pt.HasValue ? cena.Acertar(pt.Value) ?? "nada" : "fora")); }
                    Escolher("gpu"); r.AppendLine("escolhida: " + cena.Selecionada); Escolher("gpu"); r.AppendLine("solta: " + (cena.Selecionada ?? "nenhuma")); File.WriteAllText(Path.Combine(capturar, "cliques.txt"), r.ToString());
                }
                if (++n >= total) { t.Stop(); if (ass) assistente.Concluir(); W.Close(); } else preparar();
            };
            t.Start();
        }
    }
}
