using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("PC Turbo")]
#if NOVA
[assembly: AssemblyVersion("9.1.0.0")]
#else
[assembly: AssemblyVersion("3.5.2.0")]
#endif

namespace PCTurbo
{
    static class Programa
    {
        [STAThread]
        static int Main(string[] args)
        {
#if TESTE
            if (args.Contains("--testecentral")) { TesteCentral.Rodar(Arg(args, "--testecentral"), Arg(args, "--pasta")); return 0; }
            if (args.Contains("--janelateste"))
            {
                string z = Arg(args, "--janelateste"); if (z == "pctfundo") { System.Threading.Thread.Sleep(40000); return 0; }
                var j = new System.Windows.Window { Width = 200, Height = 100, Title = z, ShowActivated = false }; j.Closing += (o, e) => e.Cancel = z == "pctteimosa"; new System.Threading.Timer(o => Environment.Exit(0), null, 40000, -1); j.ShowDialog(); return 0;
            }
            if (args.Contains("--testehelices")) { EscolhaReal.ProvarHelices(Arg(args, "--testehelices")); return 0; }
            if (args.Contains("--testereais")) { EscolhaReal.Provar(Arg(args, "--testereais")); return 0; }
            if (args.Contains("--testerede")) { Rede.Provar(Arg(args, "--testerede")); return 0; }
            if (args.Contains("--testeorcamento")) { TesteOrcamento.Rodar(Arg(args, "--testeorcamento")); return 0; }
            if (args.Contains("--testeatualizar"))
            {
                string res; try { var at = Atualizacao.Procurar(); res = at == null ? "nada novo" : "baixou " + Path.GetFileName(at.Baixar(p => { })); } catch (Exception e) { res = "recusou: " + e.Message; }
                File.WriteAllText(Arg(args, "--testeatualizar"), res); return 0;
            }
            if (args.Contains("--foto"))
            {
                var pf = new Perfil(Arg(args, "--perfil")); var fl = new List<string>(); int q = FotoIA.Aplicar(File.ReadAllText(Arg(args, "--foto")), pf, fl);
                pf["teste"] = q + " aceitas; faltou: " + string.Join(", ", fl); pf.Salvar(); return 0;
            }
#endif
            string rel = Arg(args, "--relatorio"), cap = Arg(args, "--capturar");
            if (rel != null)
            {
                try
                {
                    using (var s = new SensorAsus())
                    {
                        var t = s.Ler();
                        var txt = new StringBuilder(Diagnostico.Executar(t, new Perfil(Arg(args, "--perfil"))).Texto(t, s.Motivo));
                        txt.AppendLine("\r\nAJUSTES");
                        foreach (var a in Ajustes.Todos()) txt.AppendLine("  " + a.Titulo + ": " + a.Estado);
                        if (args.Contains("--autoteste")) txt.AppendLine("\r\nAUTOTESTE\r\n" + Autoteste.Rodar(s));
                        File.WriteAllText(rel, txt.ToString(), new UTF8Encoding(true));
                    }
                    return 0;
                }
                catch (Exception e) { File.WriteAllText(rel, "ERRO\r\n" + e, new UTF8Encoding(true)); return 1; }
            }
            if (cap == null) Atalho.Garantir();
            var app = new Application();
            app.DispatcherUnhandledException += (o, e) => { MessageBox.Show("Algo deu errado: " + e.Exception.Message, "PC Turbo"); e.Handled = true; };
            app.Run(new Tela(cap, Arg(args, "--perfil")).W);
            return 0;
        }
        static string Arg(string[] a, string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    }

    // Testa salvar/aplicar/desfazer em uma chave de rascunho, sem tocar nos ajustes reais.
    static class Autoteste
    {
        public static string Rodar(SensorAsus s)
        {
            var r = new StringBuilder();
            const string ch = @"Software\PCTurbo\Teste";
            string baseReal = Copia.Base;
            Copia.Base = @"SOFTWARE\PCTurbo\TesteCopia";
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(ch)) { k.SetValue("numero", 7, RegistryValueKind.DWord); k.SetValue("texto", "antes"); k.DeleteValue("ausente", false); }
                var a = new Ajuste { Id = "t", Valores = {
                    new ValorReg(Registry.CurrentUser, ch, "numero", 1, RegistryValueKind.DWord),
                    new ValorReg(Registry.CurrentUser, ch, "texto", "0", RegistryValueKind.String),
                    new ValorReg(Registry.CurrentUser, ch, "ausente", 1, RegistryValueKind.DWord) } };
                r.AppendLine(Ok("começa não aplicado", !a.Feito()));
                a.Aplicar(); a.Aplicar();
                r.AppendLine(Ok("aplica", a.Feito()));
                a.Desfazer();
                r.AppendLine(Ok("desfaz número", Equals(a.Valores[0].Atual(), 7)));
                r.AppendLine(Ok("desfaz texto", Equals(a.Valores[1].Atual(), "antes")));
                r.AppendLine(Ok("remove o que não existia", a.Valores[2].Atual() == null));
                r.AppendLine(Ok("apaga a cópia", !Copia.Existe("t")));
                var j = new AjusteJanela { Id = "j", Valores = { new ValorReg(Registry.CurrentUser, ch, "lista", "", RegistryValueKind.String) } };
                j.Valores[0].Gravar("VRROptimizeEnable=1;SwapEffectUpgradeEnable=0;", RegistryValueKind.String);
                j.Aplicar();
                r.AppendLine(Ok("preserva outras opções da lista", Equals(j.Valores[0].Atual(), "VRROptimizeEnable=1;SwapEffectUpgradeEnable=1;")));
                j.Desfazer();
                r.AppendLine(Ok("desfaz a lista", Equals(j.Valores[0].Atual(), "VRROptimizeEnable=1;SwapEffectUpgradeEnable=0;")));
                var i = new ItemInicio { Nome = "x", Raiz = Registry.CurrentUser, Aprovado = ch };
                i.Definir(false); bool off = !i.Ligado; i.Definir(true);
                r.AppendLine(Ok("liga e desliga inicialização", off && i.Ligado));
            }
            finally
            {
                Copia.Base = baseReal;
                Registry.CurrentUser.DeleteSubKeyTree(ch, false);
                Registry.LocalMachine.DeleteSubKeyTree(@"SOFTWARE\PCTurbo\TesteCopia", false);
            }
            var uso = new UsoCpu(); uso.Atualizar();
            for (int n = 0; n < 6; n++)
            {
                Thread.Sleep(1000); uso.Atualizar();
                var g = Nvidia.Ler();
                r.AppendLine(string.Format("  leitura {0}: processador {1} °C, uso {2:0}% (núcleo {3:0}%); placa de vídeo {4}", n + 1, s.Ler(), uso.Total, uso.MaiorNucleo, g == null ? "sem leitura" : g.Temp + " °C, " + g.Uso + "%"));
            }
            return r.ToString();
        }
        static string Ok(string n, bool b) { return "  " + (b ? "PASSOU" : "FALHOU") + ": " + n; }
    }

}
