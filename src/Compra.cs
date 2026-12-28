using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace PCTurbo
{
    // A parte de cima da aba Upgrades: orçamento, objetivo e o que dá para comprar hoje.
    class Compra
    {
        readonly Tela t; readonly Window w; readonly StackPanel saida = new StackPanel(); readonly TextBox valor; readonly Button ver; int objetivo = 2; bool ocupado; bool pesquisou;
        public bool Ocupado { get { return ocupado; } }
        public Compra(Tela tela, StackPanel onde)
        {
            t = tela; w = t.W; var s = new StackPanel(); s.Children.Add(new TextBlock { Text = "Quanto você quer gastar?", Style = (Style)w.FindResource("Tit"), Margin = new Thickness(0, 0, 0, 10) });
            var l = new WrapPanel(); l.Children.Add(new TextBlock { Text = "R$", FontSize = 16, Foreground = Tinta.Suave, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            valor = new TextBox { Width = 120, FontSize = 16, MaxLength = 12, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) }; System.Windows.Automation.AutomationProperties.SetName(valor, "Orçamento em reais"); valor.KeyDown += (o, e) => { if (e.Key == Key.Enter) Ver(); }; l.Children.Add(valor);
            string[] ns = { "Competitivo", "Modo história", "Os dois" };
            for (int i = 0; i < 3; i++) { int k = i; var r = new RadioButton { Content = ns[i], GroupName = "OrcObj", Style = (Style)w.FindResource("Chip"), IsChecked = i == objetivo, Margin = new Thickness(0, 0, 6, 0) }; r.Checked += (o, e) => { objetivo = k; if (pesquisou) Ver(); }; l.Children.Add(r); } s.Children.Add(l);
            ver = new Button { Content = "Ver o que cabe", Style = (Style)w.FindResource("Principal"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) }; ver.Click += (o, e) => Ver(); s.Children.Add(ver);
            onde.Children.Add(new Border { Style = (Style)w.FindResource("Cartao"), Child = s }); onde.Children.Add(saida);
        }
        TextBlock Tx(string s, Brush c = null, double tam = 14, bool forte = false, double topo = 0) { return new TextBlock { Text = s, Foreground = c ?? Tinta.Texto, FontSize = tam, FontWeight = forte ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, topo, 0, 0) }; }
        void Aviso(string s) { saida.Children.Clear(); saida.Children.Add(new Border { Style = (Style)w.FindResource("Cartao"), Child = Tx(s, Tinta.Suave) }); }
        void Ir(string link) { try { Abrir.Normal(link, ""); } catch (Exception x) { t.Rodape("Não foi possível abrir o navegador: " + x.Message.Trim()); } }
        Button Link(string texto, string link, string dica) { var b = new Button { Content = texto, ToolTip = dica, FontSize = 13, Padding = new Thickness(10, 4, 10, 4), Margin = new Thickness(0, 0, 8, 6) }; b.Click += (o, e) => Ir(link); return b; }
#if TESTE
        public void Simular(string v, int o) { valor.Text = v; objetivo = o; Ver(); }
#endif
        void Ver()
        {
            if (ocupado) return; double v = Orcamento.Valor(valor.Text); var d = t.Diag;
            if (d == null) { Aviso("Espere a análise do PC terminar."); return; } if (v < 50) { Aviso("Digite um valor em reais, por exemplo 1.200."); valor.Focus(); return; }
            ocupado = true; ver.IsEnabled = false; ver.Content = "Consultando preços..."; int obj = objetivo; var orc = new Orcamento(d); var fora = new List<string>();
            t.EmFundo(() => { try { return Tuple.Create(Loja.Buscar(orc.Buscas(), fora), ""); } catch (Exception e) { return Tuple.Create((List<Produto>)null, e.Message.Trim()); } }, r =>
            {
                ocupado = false; ver.IsEnabled = true; ver.Content = "Ver o que cabe"; if (r.Item1 == null) { Aviso("Não consegui ver os preços agora: " + r.Item2 + ". Confira a internet e tente de novo."); return; }
                pesquisou = true; if (obj != objetivo) { Ver(); return; } Mostrar(orc, r.Item1, v, fora); t.PrecosHoje(r.Item1);
            });
        }
        void Mostrar(Orcamento orc, List<Produto> ps, double v, List<string> fora)
        {
            saida.Children.Clear(); var l = orc.Montar(ps, v, objetivo); string res = orc.Resumo(l, v); if (orc.NaoReconheci != "") res = (orc.NaoReconheci + " " + res).Trim();
            if (res != "") saida.Children.Add(new Border { Style = (Style)w.FindResource("Cartao"), BorderBrush = Tinta.Ambar, Child = Tx(res) });
            if (t.Diag.Instavel && l.Count > 0) saida.Children.Add(new Border { Style = (Style)w.FindResource("Cartao"), Child = Tx("O Windows registrou desligamentos inesperados ou erros de hardware no último mês. Se não foi queda de luz, descubra a causa antes de comprar uma peça nova.", Tinta.Ambar) });
            foreach (var p in l)
            {
                var s = new StackPanel(); var h = new DockPanel(); var tot = Tx(Orcamento.Reais(p.Total), Tinta.Ciano, 20); tot.FontFamily = new FontFamily("Bahnschrift, Segoe UI"); DockPanel.SetDock(tot, Dock.Right); h.Children.Add(tot); var ti = Tx(p.Titulo, null, 16, true); ti.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(ti); s.Children.Add(h); s.Children.Add(Tx(p.Porque.Trim(), Tinta.Suave, 14, false, 4));
                foreach (var i in p.Itens)
                {
                    var q = i; var d = new DockPanel { Margin = new Thickness(0, 12, 0, 0) }; var b = new Button { Content = "Ver na " + i.Loja, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; System.Windows.Automation.AutomationProperties.SetName(b, "Ver na " + i.Loja + ": " + Catalogo.Bonito(i));
                    b.Click += (o, e) => Ir(q.Link); DockPanel.SetDock(b, Dock.Right); d.Children.Add(b);
                    var pr = Tx(Orcamento.Reais(i.Preco), null, 15, true); pr.VerticalAlignment = VerticalAlignment.Center; pr.Margin = new Thickness(14, 0, 0, 0); DockPanel.SetDock(pr, Dock.Right); d.Children.Add(pr);
                    var c = new StackPanel(); c.Children.Add(Tx(Catalogo.Bonito(i), null, 14, true)); var nm = Tx(i.Nome, Tinta.Suave, 12, false, 2); nm.TextWrapping = TextWrapping.NoWrap; nm.TextTrimming = TextTrimming.CharacterEllipsis; nm.ToolTip = i.Nome; c.Children.Add(nm); c.Children.Add(Tx(i.DaLoja ? "Vendido pela " + i.Loja : "Vendido por " + i.Vendedor + ", parceira da " + i.Loja + ". Veja as avaliações.", i.DaLoja ? Tinta.Suave : Tinta.Ambar, 12, false, 2)); d.Children.Add(c); s.Children.Add(d);
                    var ou = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) }; if (i.Outras.Count > 0) ou.Children.Add(new TextBlock { Text = "Também em:", FontSize = 13, Foreground = Tinta.Suave, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) });
                    foreach (var x in i.Outras) ou.Children.Add(Link(x.Loja + (x.DaLoja ? " " : " (parceiro) ") + Orcamento.Reais(x.Preco), x.Link, x.Nome + (x.DaLoja ? "" : "\nVendido por " + x.Vendedor))); ou.Children.Add(Link("Comparar no Google", Loja.NoGoogle(i), "Abre no navegador os preços de outras lojas, como Pichau e Mercado Livre")); s.Children.Add(ou);
                }
                if (p.Notas.Count > 0) s.Children.Add(Tx(string.Join("\n", p.Notas), Tinta.Suave, 13, false, 12)); saida.Children.Add(new Border { Style = (Style)w.FindResource("Cartao"), Child = s });
            }
            var f = Tx((fora.Count > 0 ? "Sem resposta agora: " + string.Join(", ", fora) + ". " : "") + "Preços à vista em " + string.Join(", ", ps.Select(p => p.Loja).Distinct().OrderBy(x => x)) + ", consultados às " + DateTime.Now.ToString("HH:mm") + ", sem frete. Podem mudar. Entre lojas, a marca da peça pode ser outra; confira o anúncio e a reputação da loja. O ganho é uma estimativa e compara só a peça, não o FPS de cada jogo.", Tinta.Suave, 12); f.Margin = new Thickness(0, 2, 0, 18); saida.Children.Add(f);
        }
    }
}
