#if TESTE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace PCTurbo
{
    // Tudo acontece dentro de uma pasta criada aqui. O único item apagado da Lixeira é o que o próprio teste mandou.
    static class TesteCentral
    {
        public static void Rodar(string saida, string raiz)
        {
            var r = new StringBuilder(); Action<string, bool> ok = (n, b) => r.AppendLine((b ? "PASSOU: " : "FALHOU: ") + n);
            Func<string, int, string> cria = (n, dias) => { string p = Path.Combine(raiz, n); Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, "teste"); var d = DateTime.Now.AddDays(-dias); File.SetCreationTime(p, d); File.SetLastWriteTime(p, d); return p; };
            try
            {
                string velho = cria(@"cache\sub\velho.tmp", 30), novo = cria(@"cache\novo.tmp", 1), fora = cria(@"fora\importante.txt", 90), junc = Path.Combine(raiz, @"cache\atalho");
                using (var p = Process.Start(new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + junc + "\" \"" + Path.Combine(raiz, "fora") + "\"") { UseShellExecute = false, CreateNoWindow = true })) p.WaitForExit();
                var f = new Faxina { Dias = 7, Pastas = new[] { Path.Combine(raiz, "cache") } }; f.Medir(); ok("limpeza conta só o antigo", f.N == 1 && Directory.Exists(junc)); int n1 = 0; double mb = 0; f.Limpar(ref n1, ref mb);
                ok("limpeza apaga o antigo", !File.Exists(velho)); ok("limpeza mantém o recente", File.Exists(novo)); ok("limpeza não segue atalho de pasta", File.Exists(fora));
                var g = new Faxina { Pastas = new[] { Path.Combine(raiz, "cache") }, Programas = new[] { "explorer" } }; g.Limpar(ref n1, ref mb); ok("não limpa com o programa aberto", File.Exists(novo));

                string lx = cria("PCTurbo-teste-" + Guid.NewGuid().ToString("N") + ".zip", 1); ok("manda para a Lixeira", Lixeira.Mandar(lx) && !File.Exists(lx)); var it = Lixeira.Listar().FirstOrDefault(x => x.Nome == Path.GetFileName(lx));
                ok("aparece na lista da Lixeira com a pasta certa", it != null && it.Origem == raiz && it.Bytes == 5); if (it != null) { Lixeira.Apagar(it); ok("apaga só o item escolhido", !File.Exists(it.Real) && !File.Exists(it.Info)); }

                string a, b; Abrir.Separar("\"C:\\a b\\un.exe\" /x 1", out a, out b); bool s1 = a == @"C:\a b\un.exe" && b == "/x 1"; Abrir.Separar(@"C:\Program Files\X Y\un.exe --u", out a, out b); bool s2 = a == @"C:\Program Files\X Y\un.exe" && b == "--u"; Abrir.Separar("MsiExec.exe /I{ABC}", out a, out b); ok("entende os comandos de desinstalar", s1 && s2 && b == "/X{ABC}");
                string prova = Path.Combine(raiz, "abriu.txt"); Abrir.Normal(Abrir.Sistema("cmd.exe"), "/c whoami /groups > \"" + prova + "\""); for (int i = 0; i < 40 && !File.Exists(prova); i++) Thread.Sleep(100); Thread.Sleep(1500); bool adm = new System.Security.Principal.WindowsPrincipal(System.Security.Principal.WindowsIdentity.GetCurrent()).IsInRole(System.Security.Principal.WindowsBuiltInRole.Administrator); string gr = File.Exists(prova) ? File.ReadAllText(prova) : ""; r.AppendLine("teste rodando como administrador: " + adm); ok("abre programa com permissão normal", gr.Contains("S-1-16-8192") && !gr.Contains("S-1-16-12288"));

                string e1 = Path.Combine(raiz, "a", "PCTurbo.exe"), e2 = Path.Combine(raiz, "b ç", "PCTurbo.exe"); string lk = Atalho.Criar(raiz, e1); bool l1 = Atalho.Alvo(lk) == e1; Atalho.Criar(raiz, e2); ok("cria o atalho e corrige quando o app muda de pasta", l1 && Atalho.Alvo(lk) == e2);
                var v = new Varredura(new[] { @"E:\Meu Programa" }); string u = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                ok("sugere vídeo e instalador em Downloads", v.PodeSugerir(u + @"\Downloads\v.mp4") && v.PodeSugerir(u + @"\Downloads\setup.exe"));
                ok("nunca sugere sistema, jogo, programa, documento ou foto", !new[] { @"C:\Windows\x.zip", @"C:\Program Files\a\x.zip", @"E:\SteamLibrary\steamapps\common\j\intro.mp4", @"E:\Meu Programa\x.zip", @"D:\Riot Games\x.zip", u + @"\AppData\Local\x.zip", u + @"\Documents\tcc.docx", u + @"\Pictures\foto.jpg", @"E:\jogo\jogo.exe" }.Any(v.PodeSugerir));

                Jogo.PastaCopias = Path.Combine(raiz, "copias"); string cfg = Path.Combine(raiz, "GameUserSettings.ini"); string orig = "[ScalabilityGroups]\r\nsg.ShadowQuality=3\r\nsg.TextureQuality=0\r\n[/Script/X]\r\nbUseVSync=True\r\nOutraCoisa=(X=1,Y=2)\r\n"; File.WriteAllText(cfg, orig, Encoding.Unicode); var antes = File.ReadAllBytes(cfg);
                var dg = new Diagnostico { VramGB = 8, Gpu = "NVIDIA GeForce RTX 5060" }; var j = new Jogo { Nome = "Jogo X", Pasta = raiz, Config = cfg, ConfigTipo = "unreal" }; int m = j.Otimizar(0, dg); string t = File.ReadAllText(cfg);
                ok("otimiza as opções do jogo", m == 3 && t.Contains("sg.ShadowQuality=0\r\n") && t.Contains("bUseVSync=False\r\n") && t.Contains("OutraCoisa=(X=1,Y=2)")); ok("não muda de novo o que já está ideal", j.Otimizar(0, dg) == 0); j.Otimizar(2, dg); j.Restaurar(); ok("restaura o arquivo original byte a byte", File.ReadAllBytes(cfg).SequenceEqual(antes) && !j.TemCopia);
                j.AntiCheat = true; bool barrou = false; try { j.Otimizar(0, dg); } catch (InvalidOperationException) { barrou = true; } ok("não grava em jogo com anti-cheat", barrou && File.ReadAllBytes(cfg).SequenceEqual(antes));

                var d0 = Diagnostico.Executar(null, new Perfil(Path.Combine(raiz, "p.txt"))); r.AppendLine("\nJOGOS"); foreach (var x in Jogo.Listar(d0)) r.AppendLine(string.Format("{0} | {1} | {2} | exe {3} | config {4} | HD {5} | anticheat {6} | grava {7} | {8}", x.Nome, x.Loja, x.Pasta, Path.GetFileName(x.Exe), x.ConfigTipo, x.EmHD, x.AntiCheat, x.PodeGravar, string.Join("; ", x.Opcoes(0, d0).Select(o => o.Nome + " " + o.Atual + ">" + o.Ideal))));
                r.AppendLine("\nPROGRAMAS"); foreach (var x in Programa_.Listar().Where(x => !x.Peca)) r.AppendLine(x.Nome + ": " + x.Uso + (x.Aberto ? " aberto" : "") + (x.Parado ? " PARADO" : "")); r.AppendLine("\nLIMPEZA"); foreach (var x in Faxina.Todas()) { x.Medir(); r.AppendLine(string.Format("{0}: {1} arquivos, {2:0} MB, aberto: {3}", x.Titulo, x.N, x.MB, x.Aberto())); }
                r.AppendLine("\nAJUSTES"); foreach (var x in Ajustes.Todos()) r.AppendLine(x.Titulo + ": " + x.Estado);
            }
            catch (Exception e) { r.AppendLine("ERRO " + e); }
            File.WriteAllText(saida, r.ToString(), new UTF8Encoding(true));
        }
    }
}
#endif
