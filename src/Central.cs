using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace PCTurbo
{
    // Nada é apagado sem passar por aqui. Quando é definitivo, o botão só libera depois de marcar a caixa.
    static class Confirmar
    {
        public static bool Perguntar(Window dono, string titulo, string texto, IEnumerable<string> itens, string botao, string aviso)
        {
            var w = new Window { Owner = dono, Title = titulo, Width = 540, SizeToContent = SizeToContent.Height, MaxHeight = 640, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Background = Tinta.P("#0E151D"), Foreground = Tinta.Texto, FontFamily = dono.FontFamily, FontSize = 14 };
            w.Content = Montar(w, dono, titulo, texto, itens, botao, aviso); return w.ShowDialog() == true;
        }
        internal static FrameworkElement Montar(Window w, Window dono, string titulo, string texto, IEnumerable<string> itens, string botao, string aviso)
        {
            var s = new StackPanel { Margin = new Thickness(24) }; s.Resources.MergedDictionaries.Add(dono.Resources);
            s.Children.Add(new TextBlock { Text = titulo, FontSize = 20, FontFamily = new FontFamily("Bahnschrift, Segoe UI"), Margin = new Thickness(0, 0, 0, 8) }); s.Children.Add(new TextBlock { Text = texto, TextWrapping = TextWrapping.Wrap, Foreground = Tinta.Suave });
            var l = new StackPanel(); foreach (var i in itens.Take(200)) l.Children.Add(new TextBlock { Text = i, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = i, Margin = new Thickness(0, 3, 0, 3) });
            s.Children.Add(new Border { Background = Tinta.P("#080B10"), Padding = new Thickness(14, 8, 6, 8), Margin = new Thickness(0, 14, 0, 0), Child = new ScrollViewer { MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = l } });
            var ok = new Button { Content = botao, Style = (Style)dono.FindResource("Principal") }; var nao = new Button { Content = "Cancelar", IsCancel = true, Margin = new Thickness(0) };
            if (aviso != null)
            {
                ok.Background = ok.BorderBrush = Tinta.Vermelho; ok.IsEnabled = false; var c = new CheckBox { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) }; System.Windows.Automation.AutomationProperties.SetName(c, aviso);
                c.Click += (o, e) => ok.IsEnabled = c.IsChecked == true; var d = new DockPanel { Margin = new Thickness(0, 16, 0, 0) }; DockPanel.SetDock(c, Dock.Left); d.Children.Add(c);
                var t = new TextBlock { Text = aviso, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Cursor = System.Windows.Input.Cursors.Hand }; t.MouseLeftButtonUp += (o, e) => { c.IsChecked = c.IsChecked != true; ok.IsEnabled = c.IsChecked == true; }; d.Children.Add(t); s.Children.Add(d);
            }
            ok.Click += (o, e) => w.DialogResult = true;
            var b = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) }; b.Children.Add(ok); b.Children.Add(nao); s.Children.Add(b); return s;
        }
    }

    class Central
    {
        readonly Tela t; readonly Window w; readonly Grid corpo; readonly DockPanel windows; readonly List<RadioButton> nav = new List<RadioButton>(); readonly DockPanel pag = new DockPanel();
        static readonly string[] Nomes = { "Jogos", "Limpeza", "Lixeira", "Programas", "Arquivos", "Windows", "Comandos" };
        int atual = -1, ocupado; List<Jogo> jogos; Jogo jogo; int perfilJogo = -1; List<Faxina> faxinas; List<ItemLixo> lixo; List<Programa_> programas; Varredura varre; bool varrendo; int filtro; bool verRecentes;
        public int Secoes { get { return Nomes.Length; } }
        public bool Ocupado { get { return ocupado > 0; } }

        public Central(Tela tela, WrapPanel n, Grid c, DockPanel win)
        {
            t = tela; w = tela.W; corpo = c; windows = win; corpo.Children.Add(pag); windows.Visibility = Visibility.Collapsed;
            for (int i = 0; i < Nomes.Length; i++) { int k = i; var r = new RadioButton { Content = Nomes[i], GroupName = "OtNav", Style = (Style)w.FindResource("Chip"), Margin = new Thickness(0, 0, 6, 6) }; r.Checked += (o, e) => Mostrar(k); nav.Add(r); n.Children.Add(r); }
        }
        public void Entrar() { if (atual < 0 && t.Diag != null) Ir(0); }
        public void Ir(int i) { nav[i].IsChecked = true; }
        void Fundo<T>(Func<T> f, Action<T> depois) { ocupado++; t.EmFundo(() => { Exception x = null; T r = default(T); try { r = f(); } catch (Exception e) { x = e; } return Tuple.Create(r, x); }, r => { ocupado--; if (r.Item2 != null) { varrendo = false; Espera("Não foi possível concluir. Escolha a seção de novo para tentar."); t.Rodape("Não foi possível concluir: " + r.Item2.Message); } else depois(r.Item1); }); }
        void Mostrar(int i)
        {
            atual = i; windows.Visibility = i == 5 ? Visibility.Visible : Visibility.Collapsed; pag.Visibility = i == 5 ? Visibility.Collapsed : Visibility.Visible; pag.Children.Clear();
            switch (i) { case 0: Jogos(); break; case 1: Limpeza(); break; case 2: Lixo(); break; case 3: Programas(); break; case 4: Arquivos(); break; case 6: Comandos(); break; }
        }

#if TESTE
        public void Cena(int n)
        {
            if (n < 2) { Ir(0); var j = jogos == null ? null : jogos.FirstOrDefault(x => x.Nome.StartsWith(n == 0 ? "ASTRONEER" : "EA SPORTS")); if (j != null) { jogo = j; perfilJogo = -1; Mostrar(0); } }
            else if (n == 2) { atual = 1; pag.Children.Clear(); pag.Children.Add(new Border { Width = 540, VerticalAlignment = VerticalAlignment.Center, Background = Tinta.P("#0E151D"), BorderBrush = Tinta.P("#2C3B49"), BorderThickness = new Thickness(1), Child = Confirmar.Montar(new Window(), w, "Confirmar limpeza", "Serão apagados 4.812 arquivos, liberando até 1,2 GB.", new[] { "Temporários dos programas  ·  412 MB", "Cache do Discord  ·  246 MB" }, "Apagar", "Entendi que estes arquivos não vão para a Lixeira.") }); }
            else if (n == 3) { if (varre == null) Ir(4); else pag.Children.OfType<ScrollViewer>().First().ScrollToVerticalOffset(720); }
            else pag.Children.OfType<ScrollViewer>().First().ScrollToVerticalOffset(720);
        }
#endif
        // ---------- peças de tela ----------
        TextBlock Tx(string s, Brush c = null, double tam = 14, bool forte = false) { return new TextBlock { Text = s, Foreground = c ?? Tinta.Texto, FontSize = tam, FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap }; }
        Button Bt(string s, Action f, bool principal = false) { var b = new Button { Content = s }; if (principal) b.Style = (Style)w.FindResource("Principal"); b.Click += (o, e) => f(); return b; }
        Border Cartao(UIElement c) { return new Border { Style = (Style)w.FindResource("Cartao"), Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 0, 0, 6), Child = c }; }
        void Topo(string s) { var x = Tx(s, Tinta.Suave); x.Margin = new Thickness(0, 0, 0, 12); DockPanel.SetDock(x, Dock.Top); pag.Children.Add(x); }
        void Base(params UIElement[] bs) { var s = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) }; foreach (var b in bs) s.Children.Add(b); DockPanel.SetDock(s, Dock.Bottom); pag.Children.Add(s); }
        StackPanel Rolagem() { var s = new StackPanel { Margin = new Thickness(0, 0, 8, 0) }; pag.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = s }); return s; }
        CheckBox Chave_(bool on, string nome, Action<bool> f) { var c = new CheckBox { IsChecked = on, Margin = new Thickness(0, 1, 14, 0) }; System.Windows.Automation.AutomationProperties.SetName(c, nome); c.Click += (o, e) => f(c.IsChecked == true); return c; }
        Border Linha(UIElement esq, string tit, string txt, UIElement dir, string dica = null)
        {
            var d = new DockPanel(); if (esq != null) { DockPanel.SetDock(esq, Dock.Left); d.Children.Add(esq); } if (dir != null) { DockPanel.SetDock(dir, Dock.Right); d.Children.Add(dir); }
            var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var a = Tx(tit, null, 14, true); a.TextWrapping = TextWrapping.NoWrap; a.TextTrimming = TextTrimming.CharacterEllipsis; a.ToolTip = dica ?? tit; s.Children.Add(a); if (txt != "") { var b = Tx(txt, Tinta.Suave, 13); b.Margin = new Thickness(0, 3, 0, 0); s.Children.Add(b); }
            d.Children.Add(s); return Cartao(d);
        }
        static string Tam(double mb) { return mb >= 1024 ? (mb / 1024).ToString("0.0") + " GB" : mb >= 1 ? mb.ToString("0") + " MB" : mb > 0 ? "menos de 1 MB" : "0 MB"; }
        static string Faz(DateTime d) { int n = (int)(DateTime.Now.Date - d.Date).TotalDays; return n <= 0 ? "hoje" : n == 1 ? "ontem" : n < 60 ? "há " + n + " dias" : "há " + n / 30 + " meses"; }
        void Espera(string s) { pag.Children.Clear(); var x = Tx(s, Tinta.Suave, 15); x.HorizontalAlignment = HorizontalAlignment.Center; x.VerticalAlignment = VerticalAlignment.Center; pag.Children.Add(x); }

        // ---------- jogos ----------
        void Jogos()
        {
            if (jogos == null) { Espera("Procurando os jogos do seu PC..."); var dg = t.Diag; Fundo(() => Jogo.Listar(dg), l => { jogos = l; jogo = l.FirstOrDefault(); if (atual == 0) Mostrar(0); }); return; }
            if (jogos.Count == 0) { Espera("Não encontrei jogos instalados."); Base(Bt("Procurar de novo", () => { jogos = null; Mostrar(0); })); return; }
            var le = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
            foreach (var j in jogos)
            {
                var q = j; bool on = j == jogo; var im = Imagem(j, 88); var li = new DockPanel { Width = 184 }; var cx = new Border { Width = 54, Height = 34, Background = Tinta.P("#16202A"), Margin = new Thickness(0, 0, 10, 0), CornerRadius = new CornerRadius(2) };
                if (im != null) cx.Background = new ImageBrush(im) { Stretch = j.Capa == null ? Stretch.Uniform : Stretch.UniformToFill }; else cx.Child = new TextBlock { Text = "\uE7FC", FontFamily = new FontFamily("Segoe MDL2 Assets"), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = Tinta.Suave };
                DockPanel.SetDock(cx, Dock.Left); li.Children.Add(cx); li.Children.Add(new TextBlock { Text = j.Nome, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, FontSize = 13, ToolTip = j.Nome });
                var b = new Button { Content = li, Padding = new Thickness(8, 7, 8, 7), Margin = new Thickness(0, 0, 0, 4), Background = Tinta.P(on ? "#0F3339" : "#0E151D"), BorderBrush = on ? Tinta.Ciano : Tinta.P("#1A2530") }; System.Windows.Automation.AutomationProperties.SetName(b, j.Nome);
                b.Click += (o, e) => { jogo = q; perfilJogo = -1; Mostrar(0); }; le.Children.Add(b);
            }
            var esq = new DockPanel { Width = 224, Margin = new Thickness(0, 0, 16, 0) }; DockPanel.SetDock(esq, Dock.Left); var ct = Tx(jogos.Count + " jogos encontrados", Tinta.Suave, 13); ct.Margin = new Thickness(0, 0, 0, 8); DockPanel.SetDock(ct, Dock.Top); esq.Children.Add(ct);
            var re = Bt("Procurar de novo", () => { jogos = null; Mostrar(0); }); re.Margin = new Thickness(0, 10, 0, 0); DockPanel.SetDock(re, Dock.Bottom); esq.Children.Add(re); esq.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = le }); pag.Children.Add(esq);
            Detalhe();
        }
        static ImageSource Imagem(Jogo j, int larg)
        {
            try
            {
                if (j.Capa != null) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = larg; b.UriSource = new Uri(j.Capa); b.EndInit(); b.Freeze(); return b; }
                if (j.Exe != "") using (var i = System.Drawing.Icon.ExtractAssociatedIcon(j.Exe)) { var s = Imaging.CreateBitmapSourceFromHIcon(i.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; }
            }
            catch (Exception) { }
            return null;
        }
        void Detalhe()
        {
            var j = jogo; if (perfilJogo < 0) perfilJogo = j.Competitivo ? 0 : 1; var ops = j.Opcoes(perfilJogo, t.Diag); int dif = ops.Count(o => o.Diferente);
            // Os botões ficam sempre visíveis embaixo, como no app da NVIDIA.
            var bs = new List<UIElement>();
            if (j.PodeGravar && dif > 0) bs.Add(Bt("Otimizar", Otimizar, true)); if (j.PodeGravar && j.TemCopia) bs.Add(Bt("Voltar ao que era", Voltar));
            if (j.Loja == "Steam") bs.Add(Bt("Abrir jogo", () => Tentar(() => Abrir.Normal("steam://rungameid/" + j.AppId, "")), !(j.PodeGravar && dif > 0))); bs.Add(Bt("Abrir pasta", () => Tentar(() => Abrir.Normal(j.Pasta, "")))); Base(bs.ToArray());
            var s = Rolagem(); var im = j.Capa == null ? null : Imagem(j, 700);
            var capa = new Grid { Height = im == null ? 74 : 128, Margin = new Thickness(0, 0, 0, 14) }; if (im != null) { capa.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = new ImageBrush(im) { Stretch = Stretch.UniformToFill } }); capa.Children.Add(new Border { CornerRadius = new CornerRadius(4), Background = new LinearGradientBrush(Color.FromArgb(40, 8, 11, 16), Color.FromArgb(240, 8, 11, 16), 90) }); }
            var tt = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(im == null ? 0 : 14, 0, 14, 10) }; tt.Children.Add(new TextBlock { Text = j.Nome, FontSize = 22, FontFamily = new FontFamily("Bahnschrift, Segoe UI"), TextTrimming = TextTrimming.CharacterEllipsis });
            tt.Children.Add(Tx(j.Loja + "  ·  " + (j.EmHD ? "HD " : "disco ") + j.Disco + (j.GB > .1 ? "  ·  " + j.GB.ToString("0.0") + " GB" : "") + (j.Uso.HasValue ? "  ·  jogado " + Faz(j.Uso.Value) : "") + (j.Baixando ? "  ·  baixando ou atualizando" : ""), Tinta.P("#C4D0DA"), 13)); capa.Children.Add(tt); s.Children.Add(capa);
            var pf = new WrapPanel { Margin = new Thickness(0, 0, 0, 12) }; string[] ps = { "Desempenho", "Equilibrado", "Qualidade" };
            for (int i = 0; i < 3; i++) { int k = i; var r = new RadioButton { Content = ps[i], GroupName = "PfJogo", Style = (Style)w.FindResource("Chip"), IsChecked = i == perfilJogo, Margin = new Thickness(0, 0, 6, 0) }; r.Checked += (o, e) => { perfilJogo = k; Mostrar(0); }; pf.Children.Add(r); } s.Children.Add(pf);
            bool le = ops.Any(o => o.Atual != ""); s.Children.Add(Tx(!le ? "Use esta tabela como guia nas opções do jogo." : dif == 0 ? "As opções lidas já estão no ideal para este perfil." : dif + (dif == 1 ? " opção diferente" : " opções diferentes") + " do ideal para este perfil.", le && dif == 0 ? Tinta.P("#6CC08B") : Tinta.Texto, 14, true));
            var g = new Grid { Margin = new Thickness(0, 8, 0, 12) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.5, GridUnitType.Star) }); if (le) g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition()); int li = 0;
            Action<string, string, string, bool, bool> por = (a, b, c, cab, d) =>
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var bd = new Border { BorderBrush = Tinta.P("#1A2530"), BorderThickness = new Thickness(0, 0, 0, 1) }; Grid.SetRow(bd, li); Grid.SetColumnSpan(bd, 3); g.Children.Add(bd);
                var cs = le ? new[] { a, b, c } : new[] { a, c }; for (int i = 0; i < cs.Length; i++) { bool ideal = i == cs.Length - 1; var x = Tx(cs[i], cab ? Tinta.Suave : ideal ? (d ? Tinta.Ciano : Tinta.Texto) : i == 1 && d ? Tinta.Ambar : i == 1 ? Tinta.Suave : Tinta.Texto, 13); x.Margin = new Thickness(0, 7, 10, 7); Grid.SetRow(x, li); Grid.SetColumn(x, i); g.Children.Add(x); }
                li++;
            };
            por("Opção", "Atual", "Ideal", true, false); foreach (var o in ops) por(o.Nome, o.Atual == "" ? "ver no jogo" : o.Atual, o.Ideal, false, o.Diferente); s.Children.Add(g);
            foreach (var d in j.Dicas(t.Diag)) { var x = Tx(d, Tinta.Suave, 13); x.Margin = new Thickness(0, 0, 0, 8); s.Children.Add(x); }
        }
        void Tentar(Action f) { try { f(); } catch (Exception e) { t.Rodape("Não foi possível: " + e.Message.Trim()); } }
        void Otimizar()
        {
            var j = jogo; var ops = j.Opcoes(perfilJogo, t.Diag).Where(o => o.Diferente);
            if (!Confirmar.Perguntar(w, "Otimizar " + j.Nome, "O app guarda uma cópia das opções atuais e muda só estas:", ops.Select(o => o.Nome + ": " + o.Atual + " → " + o.Ideal), "Otimizar", null)) return;
            Tentar(() => { int n = j.Otimizar(perfilJogo, t.Diag); t.Rodape(j.Nome + ": " + n + " opções mudadas."); }); Mostrar(0);
        }
        void Voltar() { if (Confirmar.Perguntar(w, "Voltar ao que era", "As opções gráficas voltam para como estavam antes do PC Turbo.", new[] { jogo.Nome }, "Voltar", null)) { Tentar(() => { jogo.Restaurar(); t.Rodape("Opções restauradas."); }); Mostrar(0); } }

        // ---------- limpeza ----------
        void Limpeza()
        {
            if (faxinas == null) { Espera("Calculando o que dá para limpar..."); Fundo(() => { var l = Faxina.Todas(); foreach (var f in l) f.Medir(); return l; }, l => { faxinas = l; if (atual == 1) Mostrar(1); }); return; }
            Topo("Marque o que quer limpar. Nada é apagado sem você confirmar, e seus documentos, fotos, saves e senhas não entram aqui.");
            var total = Tx("", Tinta.Texto, 14, true); total.VerticalAlignment = VerticalAlignment.Center; Action soma = () => total.Text = "Selecionado: " + Tam(faxinas.Where(f => f.Marcado).Sum(f => f.MB)); soma();
            Base(Bt("Limpar marcados", Limpar, true), Bt("Calcular de novo", () => { faxinas = null; Mostrar(1); }), total); var s = Rolagem();
            bool sep = false; foreach (var f in faxinas)
            {
                if (f.Nave && !sep) { sep = true; var h = Tx("Navegadores", null, 16, true); h.Margin = new Thickness(0, 12, 0, 8); s.Children.Add(h); }
                var q = f; if (f.N == 0) f.Marcado = false; string ab = f.Aberto(); var c = Chave_(f.Marcado, f.Titulo, v => { q.Marcado = v; soma(); }); c.IsEnabled = f.N > 0;
                var d = new StackPanel { Margin = new Thickness(14, 0, 0, 0), Width = 110 }; var a = Tx(Tam(f.MB), f.MB > 500 ? Tinta.Ambar : Tinta.Texto, 15, true); a.TextAlignment = TextAlignment.Right; d.Children.Add(a); var b = Tx(f.Comando, Tinta.Suave, 12); b.TextAlignment = TextAlignment.Right; b.TextWrapping = TextWrapping.NoWrap; b.TextTrimming = TextTrimming.CharacterEllipsis; d.Children.Add(b);
                s.Children.Add(Linha(c, f.Titulo, f.Texto + (ab != null && f.N > 0 && !f.Nave ? " Feche o programa antes de limpar." : ""), d));
            }
        }
        void Limpar() { Limpar(true); }
        void Limpar(bool perguntar)
        {
            var l = faxinas.Where(f => f.Marcado && f.N > 0).ToList(); if (l.Count == 0) { t.Rodape("Marque ao menos um item."); return; }
            var ab = l.Where(f => f.Aberto() != null).ToList();
            var nv = ab.Where(f => f.Nave).ToList(); var nomes = nv.Select(f => f.Titulo.Substring(f.Titulo.IndexOf(" do ") + 4)).Distinct().ToList();
            if (nv.Count > 0 && perguntar && Confirmar.Perguntar(w, "Fechar o navegador", "Para limpar, o PC Turbo precisa fechar o navegador. Termine antes o que estiver digitando ou baixando nele.", nomes, "Fechar e continuar", null))
            { var ps = nv.SelectMany(f => f.Programas).Distinct().ToList(); Espera("Fechando o navegador..."); Fundo(() => { foreach (var p in ps) Faxina.Fechar(p); return true; }, r => { if (atual == 1) Mostrar(1); Limpar(false); }); return; }
            l = l.Except(ab).ToList();
            if (l.Count == 0) { t.Rodape("Feche antes: " + string.Join(", ", ab.Select(f => f.Titulo.Replace("Cache do ", "").Replace("Cache da loja ", "")).Distinct()) + "."); return; }
            if (!Confirmar.Perguntar(w, "Confirmar limpeza", "Serão apagados " + l.Sum(f => f.N).ToString("N0") + " arquivos, liberando até " + Tam(l.Sum(f => f.MB)) + "." + (ab.Count > 0 ? " Ficam de fora, porque o programa está aberto: " + string.Join(", ", ab.Select(f => f.Titulo)) + "." : "") + (l.Any(f => f.Comando == "cookies") ? " Sem os cookies, você sai da conta em todos os sites." : ""), l.Select(f => f.Titulo + "  ·  " + Tam(f.MB)), "Apagar", "Entendi que estes arquivos não vão para a Lixeira.")) { t.Rodape("Limpeza cancelada."); return; }
            Espera("Limpando..."); Fundo(() => { int n = 0; double mb = 0; foreach (var f in l) f.Limpar(ref n, ref mb); return Tuple.Create(n, mb); }, r => { t.Rodape(r.Item1.ToString("N0") + " arquivos apagados, " + Tam(r.Item2) + " liberados. O que estava em uso ficou."); faxinas = null; if (atual == 1) Mostrar(1); });
        }

        // ---------- lixeira ----------
        void Lixo()
        {
            if (lixo == null) { Espera("Abrindo a Lixeira..."); Fundo(() => Lixeira.Listar(), l => { lixo = l; if (atual == 2) Mostrar(2); }); return; }
            var ls = lixo; Topo(ls.Count == 0 ? "A Lixeira está vazia." : ls.Count + (ls.Count == 1 ? " item, " : " itens, ") + Tam(ls.Sum(x => x.Bytes) / 1048576.0) + ". Para recuperar algo, abra a Lixeira do Windows e escolha Restaurar.");
            var ab = Bt("Abrir a Lixeira", () => Tentar(() => Abrir.Normal("shell:RecycleBinFolder", ""))); var at = Bt("Atualizar", () => { lixo = null; Mostrar(2); });
            if (ls.Count == 0) { Base(ab, at); return; }
            Base(Bt("Apagar marcados", () => ApagarLixo(lixo.Where(x => x.Marcado).ToList(), false), true), Bt("Esvaziar tudo", () => ApagarLixo(lixo, true)), ab, at); var s = Rolagem();
            foreach (var x in ls.Take(300)) { var q = x; var m = Tx(Tam(x.Bytes / 1048576.0), null, 14, true); m.Margin = new Thickness(14, 0, 0, 0); s.Children.Add(Linha(Chave_(x.Marcado, x.Nome, v => q.Marcado = v), x.Nome, "Estava em " + x.Origem + "  ·  excluído " + Faz(x.Quando), m)); }
            if (ls.Count > 300) s.Children.Add(Tx("Mostrando os 300 mais recentes de " + ls.Count + ".", Tinta.Suave, 13));
        }
        void ApagarLixo(List<ItemLixo> l, bool tudo)
        {
            if (l.Count == 0) { t.Rodape("Marque ao menos um item."); return; }
            if (!Confirmar.Perguntar(w, tudo ? "Esvaziar a Lixeira" : "Apagar da Lixeira", "Estes itens somem de vez. Confira a lista:", l.Select(x => x.Nome + "  ·  " + x.Origem), "Apagar de vez", "Entendi que não dá para recuperar depois.")) return;
            Espera("Apagando..."); Fundo(() => { if (tudo) { Lixeira.Esvaziar(); return 0; } int er = 0; foreach (var x in l) try { Lixeira.Apagar(x); } catch (IOException) { er++; } catch (UnauthorizedAccessException) { er++; } return er; }, er => { t.Rodape(er == 0 ? "Itens apagados da Lixeira." : er + " itens não puderam ser apagados."); lixo = null; if (atual == 2) Mostrar(2); });
        }

        // ---------- programas ----------
        void Programas()
        {
            if (programas == null) { Espera("Lendo os programas instalados e quando foram usados..."); var dg = t.Diag; var jg = jogos; Fundo(() => { var ps = Programa_.Listar(); foreach (var g in (jg ?? Jogo.Listar(dg)).Where(x => x.Uso.HasValue)) foreach (var p in ps.Where(x => x.Pasta.Equals(g.Pasta, StringComparison.OrdinalIgnoreCase))) if (!p.Uso.HasValue || g.Uso > p.Uso) p.Uso = g.Uso; return ps; }, l => { programas = l; if (atual == 3) Mostrar(3); }); return; }
            int par = programas.Count(x => x.Parado); Topo(programas.Count + " programas. " + (par > 0 ? par + " parados há mais de 2 meses. " : "") + "A data de uso vem dos registros do Windows, que nem sempre existem.");
            Base(Bt("Atualizar", () => { programas = null; Mostrar(3); }), Bt("Abrir Apps do Windows", () => Tentar(() => Abrir.Normal("ms-settings:appsfeatures", "")))); var f = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) }; string[] ns = { "Maiores", "Parados", "Instalados há pouco" };
            for (int i = 0; i < 3; i++) { int k = i; var r = new RadioButton { Content = ns[i], GroupName = "FProg", Style = (Style)w.FindResource("Chip"), IsChecked = i == filtro, Margin = new Thickness(0, 0, 6, 0) }; r.Checked += (o, e) => { filtro = k; Mostrar(3); }; f.Children.Add(r); } DockPanel.SetDock(f, Dock.Top); pag.Children.Add(f);
            var s = Rolagem(); var l2 = filtro == 0 ? programas.OrderByDescending(x => x.MB) : filtro == 1 ? programas.Where(x => x.Parado).OrderBy(x => x.Uso) : programas.Where(x => x.Instalado > DateTime.Now.AddDays(-30)).OrderByDescending(x => x.Instalado);
            foreach (var p in l2)
            {
                var q = p; UIElement dir; if (p.Peca) { var x = Tx("Peça do sistema", Tinta.Suave, 13); x.Margin = new Thickness(14, 0, 0, 0); x.VerticalAlignment = VerticalAlignment.Center; x.ToolTip = "Driver ou componente que o Windows, os jogos ou as peças usam."; dir = x; } else { var b = Bt("Desinstalar", () => Remover(q)); b.Margin = new Thickness(14, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center; dir = b; }
                s.Children.Add(Linha(null, p.Nome, (p.MB >= 1 ? Tam(p.MB) + "  ·  " : "") + (p.Aberto ? "aberto agora" : p.Uso.HasValue ? "usado " + Faz(p.Uso.Value) : "sem registro de uso") + (p.Instalado.HasValue ? "  ·  instalado " + Faz(p.Instalado.Value) : ""), dir));
            }
            if (!l2.Any()) s.Children.Add(Tx("Nenhum programa nesta lista.", Tinta.Suave));
        }
        void Remover(Programa_ p)
        {
            if (!Confirmar.Perguntar(w, "Desinstalar programa", "O desinstalador do próprio programa vai abrir e pode pedir mais uma confirmação.", new[] { p.Nome + (p.MB >= 1 ? "  ·  " + Tam(p.MB) : "") }, "Desinstalar", "Entendi e quero remover " + p.Nome + ".")) return;
            Tentar(() => { p.Desinstalar(); t.Rodape("Desinstalador de " + p.Nome + " aberto. Quando terminar, clique em Atualizar."); });
        }

        // ---------- arquivos ----------
        void Arquivos()
        {
            if (varre == null || varrendo)
            {
                Topo("O app percorre todos os discos e mostra o que ocupa espaço. Ele lê só nome, tamanho e datas, nunca o conteúdo.");
                var s0 = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center }; var x = Tx(varrendo ? "Lendo os discos..." : "A leitura pode levar alguns minutos em PCs com HD.", Tinta.Suave, 15); s0.Children.Add(x);
                var b = Bt(varrendo ? "Parar" : "Ler todos os discos", () => { if (varrendo) varre.Cancelar = true; else Varrer(); }, !varrendo); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0, 14, 0, 0); s0.Children.Add(b); pag.Children.Add(s0);
                if (varrendo) { var v = varre; var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) }; tm.Tick += (o, e) => { x.Text = "Lendo os discos... " + Interlocked.Read(ref v.Lidos).ToString("N0") + " arquivos"; if (!varrendo || atual != 4) tm.Stop(); }; tm.Start(); }
#if TESTE
                else if (Environment.GetEnvironmentVariable("PCTURBO_CENTRAL") != null) Varrer();
#endif
                return;
            }
            Topo(varre.Lidos.ToString("N0") + " arquivos lidos" + (varre.Cancelar ? " (leitura interrompida)" : "") + ". Os marcados vão para a Lixeira, então dá para voltar atrás.");
            Base(Bt("Mandar marcados para a Lixeira", MandarLixo, true), Bt("Ler de novo", Varrer)); var s = Rolagem();
            foreach (var d in varre.Discos.OrderBy(x => x.Letra))
            {
                var c = new StackPanel(); var h = new DockPanel(); var li = Tx(Tam(d.Livre / 1048576.0) + " livres de " + Tam(d.Total / 1048576.0), Tinta.Suave, 13); DockPanel.SetDock(li, Dock.Right); h.Children.Add(li); h.Children.Add(Tx("Disco " + d.Letra, null, 15, true)); c.Children.Add(h);
                double u = 1 - (double)d.Livre / d.Total; var bar = new Grid { Height = 6, Margin = new Thickness(0, 8, 0, 8), Background = Tinta.Trilha }; bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(u, GridUnitType.Star) }); bar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1 - u, GridUnitType.Star) }); bar.Children.Add(new Border { Background = u > .9 ? Tinta.Vermelho : u > .75 ? Tinta.Ambar : Tinta.Ciano }); c.Children.Add(bar);
                foreach (var p in d.Pastas.Where(p => p.Bytes > 100L << 20).Take(5)) { var pn = p; var r = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; var v = Tx(Tam(p.Bytes / 1048576.0), null, 13); DockPanel.SetDock(v, Dock.Right); r.Children.Add(v); var nm = Tx(p.Nome, Tinta.Suave, 13); nm.TextWrapping = TextWrapping.NoWrap; nm.TextTrimming = TextTrimming.CharacterEllipsis; r.Children.Add(nm); c.Children.Add(r); }
                s.Children.Add(Cartao(c));
            }
            var f = new WrapPanel { Margin = new Thickness(0, 12, 0, 10) }; for (int i = 0; i < 2; i++) { bool rec = i == 1; var r = new RadioButton { Content = rec ? "Chegaram há pouco (" + varre.Recentes.Count + ")" : "Parados há mais de 2 meses (" + varre.Parados.Count + ")", GroupName = "FArq", Style = (Style)w.FindResource("Chip"), IsChecked = verRecentes == rec, Margin = new Thickness(0, 0, 6, 0) }; r.Checked += (o, e) => { verRecentes = rec; Mostrar(4); }; f.Children.Add(r); } s.Children.Add(f);
            var l = verRecentes ? varre.Recentes : varre.Parados; s.Children.Add(Tx("Só vídeos, compactados, imagens de disco e instaladores com mais de 20 MB, fora do Windows, dos programas e dos jogos." + (verRecentes ? "" : " Parado não quer dizer inútil: confira antes."), Tinta.Suave, 13)); s.Children.Add(new Border { Height = 10 });
            foreach (var a in l) { var q = a; var m = Tx(Tam(a.Bytes / 1048576.0), null, 14, true); m.Margin = new Thickness(14, 0, 0, 0); s.Children.Add(Linha(Chave_(a.Marcado, Path.GetFileName(a.Caminho), v => q.Marcado = v), Path.GetFileName(a.Caminho), Path.GetDirectoryName(a.Caminho) + "  ·  " + (verRecentes ? "chegou " : "mexido ") + Faz(a.Mexido), m, a.Caminho)); }
            if (l.Count == 0) s.Children.Add(Tx("Nenhum arquivo nesta lista.", Tinta.Suave));
        }
        void Varrer()
        {
            var pr = programas; var jg = jogos; var dg = t.Diag; varrendo = true; var prov = new Varredura(new string[0]); varre = prov; // substituída antes de começar
            var ps = (jg ?? new List<Jogo>()).Select(x => x.Pasta).ToList(); if (pr != null) ps.AddRange(pr.Select(x => x.Pasta));
            Fundo(() => { if (pr == null) ps.AddRange(Programa_.Listar().Select(x => x.Pasta)); if (jg == null) ps.AddRange(Jogo.Listar(dg).Select(x => x.Pasta)); return new Varredura(ps); }, v => { v.Cancelar = prov.Cancelar; varre = v; Fundo(() => { v.Rodar(); return 0; }, _ => { varrendo = false; if (atual == 4) Mostrar(4); }); if (atual == 4) Mostrar(4); }); if (atual == 4) { pag.Children.Clear(); Arquivos(); }
        }
        void MandarLixo()
        {
            var l = varre.Parados.Concat(varre.Recentes).Where(x => x.Marcado).ToList(); if (l.Count == 0) { t.Rodape("Marque ao menos um arquivo."); return; }
            if (!Confirmar.Perguntar(w, "Mandar para a Lixeira", l.Count + (l.Count == 1 ? " arquivo, " : " arquivos, ") + Tam(l.Sum(x => x.Bytes) / 1048576.0) + ". O espaço só é liberado quando a Lixeira for esvaziada.", l.Select(x => x.Caminho), "Mandar para a Lixeira", "Conferi a lista e não preciso destes arquivos.")) return;
            var v = varre; Espera("Movendo para a Lixeira..."); Fundo(() => l.Where(x => v.PodeSugerir(x.Caminho) && Lixeira.Mandar(x.Caminho)).ToList(), ok => { v.Parados.RemoveAll(ok.Contains); v.Recentes.RemoveAll(ok.Contains); lixo = null; t.Rodape(ok.Count + " de " + l.Count + " arquivos foram para a Lixeira."); if (atual == 4) Mostrar(4); });
        }

        // ---------- comandos ----------
        void Comandos()
        {
            Topo("Os comandos do Executar (Win + R) em um clique. Os de reparo pedem confirmação e abrem uma janela mostrando o andamento."); var s = Rolagem(); string g = "";
            foreach (var c in Comando.Todos())
            {
                if (c.Grupo != g) { g = c.Grupo; s.Children.Add(new TextBlock { Text = g, Style = (Style)w.FindResource("Tit"), Margin = new Thickness(0, s.Children.Count == 0 ? 0 : 14, 0, 8) }); } var q = c;
                var b = Bt(c.Confirma ? "Executar" : "Abrir", () => { if (!q.Confirma || Confirmar.Perguntar(w, q.Titulo, q.Texto, new[] { q.Nome }, "Executar", null)) Tentar(() => { q.Rodar(); t.Rodape(q.Titulo + ": aberto."); }); }); b.Margin = new Thickness(14, 0, 0, 0); b.VerticalAlignment = VerticalAlignment.Center;
                var n = new TextBlock { Text = c.Nome, FontFamily = new FontFamily("Consolas"), FontSize = 13, Foreground = Tinta.Ciano, Width = 150, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }; s.Children.Add(Linha(n, c.Titulo, c.Texto, b));
            }
        }
    }
}
