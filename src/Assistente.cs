using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace PCTurbo
{
    // Primeiro acesso: mostra o que foi lido e pergunta só o que o Windows não informa.
    class Assistente
    {
        readonly Window w; readonly Grid host; readonly Perfil p; readonly Diagnostico d;
        readonly Action mudou, fim;
        readonly StackPanel corpo = new StackPanel(); readonly TextBlock titulo = new TextBlock(), passo = new TextBlock();
        readonly Button voltar, seguir, cancelar;
        readonly ScrollViewer rolagem;
        bool fotoAberta; string respostaFoto = "", avisoFoto = "";
        int n; EscolhaReal real; public EscolhaReal Real { get { return real; } }
        static readonly string[] Cores = { "#22D3EE", "#3B6BFF", "#8B5CF6", "#FF3DA5", "#FF3B3B", "#FF8A1F", "#2EE66B", "#F2F6FF" };
        public int Passos { get { return d.Notebook ? 2 : 5; } }

        public Assistente(Window win, Grid h, Perfil perfil, Diagnostico diag, Action aoMudar, Action aoTerminar, Action aoCancelar)
        {
            w = win; host = h; p = perfil; d = diag; mudou = aoMudar; fim = aoTerminar;
            Padrao("ram.marca", d.RamMarcas); Padrao("ram.rgb", d.Pentes.Any(x => x.Modelo.ToUpperInvariant().Contains("RGB")) || d.Pentes.Count == 0 ? "sim" : "nao");
            Padrao("cooler", "torre"); Padrao("cooler.pos", "topo"); Padrao("fans.frente", "0"); Padrao("fans.topo", "0"); Padrao("fans.tras", "1"); Padrao("fans.baixo", "0"); Padrao("fans.rgb", "sim");
            Padrao("fonte.w", "0"); Padrao("cabos", "comuns"); Padrao("cabos.qtd", "3"); Padrao("ctrl", "nao"); Padrao("gab.cor", "preto"); Padrao("gab.tipo", "malha"); Padrao("luz", "arco");
            voltar = new Button { Content = "Voltar" }; seguir = new Button { Style = (Style)w.FindResource("Principal") };
            cancelar = new Button { Content = "Cancelar", Visibility = p.Completo ? Visibility.Visible : Visibility.Collapsed };
            cancelar.Click += (o, e) => { p.Recarregar(); Sair(); aoCancelar(); };
            voltar.Click += (o, e) => Ir(n - 1); seguir.Click += (o, e) => { if (n + 1 < Passos) Ir(n + 1); else Concluir(); };
            var dock = new DockPanel { Margin = new Thickness(40, 20, 32, 24) };
            var topo = new StackPanel { Margin = new Thickness(0, 0, 0, 16) }; passo.Foreground = Tinta.Ciano; passo.FontFamily = new FontFamily("Bahnschrift, Segoe UI"); titulo.FontSize = 28; titulo.FontFamily = passo.FontFamily; titulo.Margin = new Thickness(0, 4, 0, 0); titulo.TextWrapping = TextWrapping.Wrap;
            topo.Children.Add(passo); topo.Children.Add(titulo); DockPanel.SetDock(topo, Dock.Top); dock.Children.Add(topo);
            var pe = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 16, 0, 0) }; pe.Children.Add(seguir); pe.Children.Add(voltar); pe.Children.Add(cancelar); DockPanel.SetDock(pe, Dock.Bottom); dock.Children.Add(pe);
            rolagem = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = corpo }; dock.Children.Add(rolagem);
            host.Children.Clear(); host.Children.Add(dock); host.Visibility = Visibility.Visible; Ir(0);
        }
        void Sair() { if (real != null) real.Fechar(); host.Visibility = Visibility.Collapsed; host.Children.Clear(); }
        public void Concluir() { p.Completo = true; Sair(); p.LimparFotos(); fim(); }
        void Padrao(string k, string v) { if (p[k] == "") p[k] = v; }

        public void Ir(int i)
        {
            n = Math.Max(0, Math.Min(Passos - 1, i)); if (real != null) { real.Fechar(); real = null; } corpo.Children.Clear(); rolagem.ScrollToTop();
            passo.Text = "Passo " + (n + 1) + " de " + Passos; voltar.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible; seguir.Content = n + 1 < Passos ? "Continuar" : "Entrar no PC Turbo";
            if (n == 0) Lido(); else if (d.Notebook) Aparencia(); else if (n == 1) Refrigeracao(); else if (n == 2) Energia(); else if (n == 3) Aparencia(); else { titulo.Text = "Deixe igual ao seu PC"; var em = new StackPanel(); corpo.Children.Add(em); real = new EscolhaReal(w, p, d, em, mudou); real.Desenhar(); }
            mudou();
        }

        // ---------- blocos ----------
        void Secao(string t, string s = null)
        {
            corpo.Children.Add(new TextBlock { Text = t, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, corpo.Children.Count == 0 ? 0 : 22, 0, s == null ? 8 : 2) });
            if (s != null) corpo.Children.Add(new TextBlock { Text = s, Foreground = Tinta.Suave, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
        }
        void Opcoes(string chave, bool refaz, params string[] ops)
        {
            var wp = new WrapPanel();
            foreach (var o in ops)
            {
                var v = o.Split('|');
                var r = new RadioButton { Content = v[1], GroupName = chave, IsChecked = p[chave] == v[0], Style = (Style)w.FindResource("Chip"), Margin = new Thickness(0, 0, 8, 8) };
                r.Checked += (s, e) => { p[chave] = v[0]; if (refaz) { double y = rolagem.VerticalOffset; Ir(n); rolagem.ScrollToVerticalOffset(y); } else mudou(); };
                wp.Children.Add(r);
            }
            corpo.Children.Add(wp);
        }
        void Campo(string chave, string rotulo)
        {
            corpo.Children.Add(new TextBlock { Text = rotulo, Foreground = Tinta.Suave, Margin = new Thickness(0, 6, 0, 4) });
            var t = new TextBox { Text = p[chave], MaxLength = 40, MaxWidth = 420, HorizontalAlignment = HorizontalAlignment.Left, Width = 420 };
            System.Windows.Automation.AutomationProperties.SetName(t, rotulo);
            t.TextChanged += (s, e) => { p[chave] = t.Text; mudou(); };
            corpo.Children.Add(t);
        }
        void Contador(Panel em, string chave, string rotulo, int max, int min = 0)
        {
            var sp = new StackPanel { Margin = new Thickness(0, 0, 24, 8) }; sp.Children.Add(new TextBlock { Text = rotulo, Foreground = Tinta.Suave, Margin = new Thickness(0, 0, 0, 6) });
            var l = new StackPanel { Orientation = Orientation.Horizontal }; var num = new TextBlock { Text = p.Num(chave, max).ToString(), FontSize = 20, Width = 36, TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (int dir in new[] { -1, 1 })
            {
                var b = new Button { Content = dir < 0 ? "−" : "+", Width = 40, Padding = new Thickness(0, 6, 0, 6), Margin = new Thickness(0) };
                System.Windows.Automation.AutomationProperties.SetName(b, (dir < 0 ? "Menos: " : "Mais: ") + rotulo);
                b.Click += (s, e) => { int v = Math.Max(min, Math.Min(max, p.Num(chave, max) + dir)); p[chave] = v.ToString(); num.Text = v.ToString(); mudou(); };
                if (dir > 0) l.Children.Add(num); l.Children.Add(b);
            }
            sp.Children.Add(l); em.Children.Add(sp);
        }

        // ---------- passos ----------
        void Lido()
        {
            titulo.Text = "Encontrei estas peças no seu PC";
            foreach (var l in d.Linhas.Where(x => !x.Nome.StartsWith("Conex") && !x.Nome.StartsWith("Driver") && x.Nome != "Windows" && !p.Completo || x.Nome == "Processador" || x.Nome == "Placa de vídeo" || x.Nome.StartsWith("Mem") || x.Nome == "Placa-mãe" || x.Nome.StartsWith("Disco")))
            {
                var g = new DockPanel { Margin = new Thickness(0, 4, 0, 4) }; g.Children.Add(new TextBlock { Text = l.Nome, Foreground = Tinta.Suave, Width = 160 }); g.Children.Add(new TextBlock { Text = l.Valor, TextWrapping = TextWrapping.Wrap }); corpo.Children.Add(g);
            }
            Secao("Memória RAM", d.RamMarcas == "" ? "O Windows não informou a marca da sua memória. Está escrita no próprio pente." : "Confira se a marca está certa.");
            Campo("ram.marca", "Marca da memória");
            corpo.Children.Add(new TextBlock { Text = "Ela tem luz RGB?", Foreground = Tinta.Suave, Margin = new Thickness(0, 12, 0, 6) }); Opcoes("ram.rgb", false, "sim|Sim", "nao|Não");
        }
        void Refrigeracao()
        {
            titulo.Text = "Como seu PC é refrigerado?";
            Foto();
            Secao("Cooler do processador (" + d.CpuCurto + ")");
            Opcoes("cooler", true, "padrao|Padrão da caixa", "torre|A ar, em torre", "wc120|Water cooler 120 mm", "wc240|Water cooler 240 ou 280 mm", "wc360|Water cooler 360 mm");
            if (p.Radiador > 0) { corpo.Children.Add(new TextBlock { Text = "Onde fica o radiador?", Foreground = Tinta.Suave, Margin = new Thickness(0, 6, 0, 6) }); Opcoes("cooler.pos", false, "topo|No topo", "frente|Na frente ou na lateral"); }
            Campo("cooler.marca", "Marca e modelo do cooler (opcional)");
            Secao("Fans do gabinete", p.Radiador > 0 ? "Não conte as fans do radiador: elas já aparecem com o water cooler." : "Conte só as do gabinete, sem a do cooler.");
            var wp = new WrapPanel(); Contador(wp, "fans.frente", "Frente ou lateral", 3); Contador(wp, "fans.topo", "No topo", 3); Contador(wp, "fans.tras", "Atrás", 1); Contador(wp, "fans.baixo", "Embaixo", 3); corpo.Children.Add(wp);
            corpo.Children.Add(new TextBlock { Text = "Elas têm luz RGB?", Foreground = Tinta.Suave, Margin = new Thickness(0, 4, 0, 6) }); Opcoes("fans.rgb", false, "sim|Sim", "nao|Não");
            Campo("fans.marca", "Marca das fans (opcional)");
        }
        void Energia()
        {
            titulo.Text = "Fonte, cabos e controladora";
            Secao("Potência da fonte", "Está na etiqueta lateral da fonte. Ela é usada para avaliar upgrades.");
            Opcoes("fonte.w", false, new[] { 400, 450, 500, 550, 600, 650, 700, 750, 800, 850, 1000, 1200 }.Select(x => x + "|" + x + " W").Concat(new[] { "0|Não sei" }).ToArray());
            Campo("fonte.marca", "Marca e modelo da fonte (opcional)");
            Secao("Cabos"); Opcoes("cabos", true, "comuns|Comuns", "sleeve|Com capa (sleeve)", "rgb|Com capa RGB");
            if (p.CabosQtd > 0) { var wp = new WrapPanel(); Contador(wp, "cabos.qtd", "Quantos cabos com capa?", 6, 1); corpo.Children.Add(wp); }
            Secao("Controladora RGB"); Opcoes("ctrl", true, "sim|Tenho", "nao|Não tenho");
            if (p["ctrl"] == "sim") Campo("ctrl.marca", "Marca e modelo da controladora (opcional)");
        }
        void Aparencia()
        {
            titulo.Text = d.Notebook ? "Escolha a iluminação" : "Gabinete e iluminação";
            if (!d.Notebook)
            {
                Secao("Gabinete"); Campo("gab.marca", "Marca e modelo (opcional)");
                corpo.Children.Add(new TextBlock { Text = "Tipo", Foreground = Tinta.Suave, Margin = new Thickness(0, 12, 0, 6) }); Opcoes("gab.tipo", false, "malha|Frente em grade", "fechado|Frente fechada", "aquario|Aquário (vidro na frente e no lado)");
                corpo.Children.Add(new TextBlock { Text = "Cor", Foreground = Tinta.Suave, Margin = new Thickness(0, 12, 0, 6) }); Opcoes("gab.cor", false, "preto|Preto", "branco|Branco");
            }
            Secao("Luzes do PC em 3D"); Opcoes("luz", false, "arco|Arco-íris", "temp|Pela temperatura", "#22D3EE|Ciano", "#3B6BFF|Azul", "#8B5CF6|Roxo", "#FF3DA5|Rosa", "#FF3B3B|Vermelho", "#FF8A1F|Laranja", "#2EE66B|Verde", "#F2F6FF|Branco");
            if (p.Luz.StartsWith("#") && !Cores.Contains(p.Luz)) Opcoes("luz", false, p.Luz + "|Cor da foto (" + p.Luz + ")");
        }
        // ---------- preencher com foto ----------
        void Foto()
        {
            var cx = new StackPanel();
            var card = new Border { Style = (Style)w.FindResource("Cartao"), Child = cx, Margin = new Thickness(0, 0, 0, 18) };
            corpo.Children.Add(card);
            cx.Children.Add(new TextBlock { Text = "Preencher com uma foto (grátis)", FontSize = 17, FontWeight = FontWeights.SemiBold });
            cx.Children.Add(Texto("Uma IA gratuita olha a foto do PC aberto e responde estas perguntas por você. Se preferir, ignore e responda à mão."));
            if (avisoFoto != "") cx.Children.Add(new TextBlock { Text = avisoFoto, Foreground = Tinta.Ciano, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            if (!fotoAberta) { cx.Children.Add(Botao(avisoFoto == "" ? "Usar uma foto" : "Tentar outra foto", () => { fotoAberta = true; Ir(n); })); return; }

            cx.Children.Add(Passo("1. Copie o pedido e abra a IA que você já usa."));
            var l = new WrapPanel(); var copiar = Botao("Copiar pedido", null); copiar.Style = (Style)w.FindResource("Principal");
            copiar.Click += (o, e) => { try { Clipboard.SetText(FotoIA.Pedido); copiar.Content = "Copiado"; } catch (System.Runtime.InteropServices.ExternalException) { copiar.Content = "Tente de novo"; } };
            l.Children.Add(copiar); l.Children.Add(Botao("Abrir Gemini", () => Abrir("https://gemini.google.com/app"))); l.Children.Add(Botao("Abrir ChatGPT", () => Abrir("https://chatgpt.com/"))); cx.Children.Add(l);
            cx.Children.Add(Passo("2. Lá, cole o pedido, anexe a foto e envie."));
            cx.Children.Add(Texto("Tire a foto de lado, sem o vidro e com o PC ligado. Ela vai para o serviço que você escolher, então evite mostrar pessoas ou documentos."));
            cx.Children.Add(Passo("3. Cole a resposta aqui."));
            var tb = new TextBox { Text = respostaFoto, AcceptsReturn = true, Height = 96, MaxLength = 6000, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            System.Windows.Automation.AutomationProperties.SetName(tb, "Resposta da IA"); tb.TextChanged += (o, e) => respostaFoto = tb.Text; cx.Children.Add(tb);
            var b = new WrapPanel(); b.Children.Add(Botao("Preencher setup", UsarResposta)); b.Children.Add(Botao("Fechar", () => { fotoAberta = false; Ir(n); })); cx.Children.Add(b);
        }
        public void UsarResposta()
        {
            var f = new List<string>(); int q = FotoIA.Aplicar(respostaFoto, p, f);
            if (q == 0) avisoFoto = "Não encontrei respostas nesse texto. Copie a resposta inteira da IA, com as linhas no formato chave=valor.";
            else { avisoFoto = "Preenchi " + q + (q == 1 ? " resposta" : " respostas") + " pela foto. A IA pode errar, então confira nos próximos passos." + (f.Count > 0 ? " Não apareceu na foto: " + string.Join(", ", f) + "." : ""); fotoAberta = false; respostaFoto = ""; }
            Ir(n);
        }
        // O app roda como administrador; abrir pelo Explorer faz o navegador iniciar com as permissões normais.
        static void Abrir(string url) { System.Diagnostics.Process.Start(System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), "\"" + url + "\""); }
        TextBlock Texto(string t) { return new TextBlock { Text = t, Foreground = Tinta.Suave, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0) }; }
        TextBlock Passo(string t) { return new TextBlock { Text = t, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 16, 0, 6) }; }
        Button Botao(string t, Action f) { var b = new Button { Content = t, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 10, 8, 0) }; if (f != null) b.Click += (o, e) => f(); return b; }
#if TESTE
        public void SimularFoto(string r) { respostaFoto = r; fotoAberta = true; }
#endif
    }
}
