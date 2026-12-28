using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace PCTurbo
{
    // Cada item aponta para pastas fixas de cache ou temporários. Nenhum caminho vem do que a pessoa digita.
    class Faxina
    {
        public string Titulo, Comando, Texto; public bool Marcado; public int Dias; public bool Nave; public string[] Pastas = { }, Soltos = { }, Programas = { };
        public int N; public double MB; public bool Lido;

        static string Loc(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), s); }
        static string Roa(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), s); }
        static string Win(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), s); }
        static string Dat(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), s); }

        public static List<Faxina> Todas()
        {
            var nav = new List<Faxina>();
            Navegador(nav, "Google Chrome", "chrome", Loc(@"Google\Chrome\User Data"), Loc(@"Google\Chrome\User Data")); Navegador(nav, "Microsoft Edge", "msedge", Loc(@"Microsoft\Edge\User Data"), Loc(@"Microsoft\Edge\User Data"));
            Navegador(nav, "Brave", "brave", Loc(@"BraveSoftware\Brave-Browser\User Data"), Loc(@"BraveSoftware\Brave-Browser\User Data")); Navegador(nav, "Opera GX", "opera", Loc(@"Opera Software\Opera GX Stable"), Roa(@"Opera Software\Opera GX Stable")); Navegador(nav, "Opera", "opera", Loc(@"Opera Software\Opera Stable"), Roa(@"Opera Software\Opera Stable"));
            Firefox(nav, Loc(@"Mozilla\Firefox\Profiles"), Roa(@"Mozilla\Firefox\Profiles"));
            var l = new List<Faxina> {
                new Faxina { Titulo = "Temporários dos programas", Comando = "%temp%", Marcado = true, Dias = 7, Texto = "Restos que os programas deixaram para trás. Só arquivos parados há mais de 7 dias.", Pastas = new[] { Loc("Temp") } },
                new Faxina { Titulo = "Temporários do Windows", Comando = "temp", Marcado = true, Dias = 7, Texto = "Restos de instalações e do próprio Windows, parados há mais de 7 dias.", Pastas = new[] { Win("Temp") } },
                new Faxina { Titulo = "Relatórios de erro antigos", Comando = "wer", Marcado = true, Dias = 30, Texto = "Registros de travamentos com mais de 30 dias. Os recentes ficam, porque ajudam a descobrir defeitos.", Pastas = new[] { Loc("CrashDumps"), Loc(@"Microsoft\Windows\WER\ReportArchive"), Loc(@"Microsoft\Windows\WER\ReportQueue"), Dat(@"Microsoft\Windows\WER\ReportArchive"), Dat(@"Microsoft\Windows\WER\ReportQueue"), Win("Minidump") } } };
            l.Add(new Faxina { Titulo = "Cache do Discord", Comando = "discord", Marcado = true, Texto = "Imagens e vídeos que o Discord baixa de novo quando precisar. Não sai da conta.", Programas = new[] { "Discord" }, Pastas = new[] { Roa(@"discord\Cache"), Roa(@"discord\Code Cache"), Roa(@"discord\GPUCache") } });
            l.Add(new Faxina { Titulo = "Cache da loja Steam", Comando = "htmlcache", Marcado = true, Texto = "Páginas da loja guardadas. Não mexe nos jogos nem nos saves.", Programas = new[] { "steam", "steamwebhelper" }, Pastas = new[] { Loc(@"Steam\htmlcache\Default\Cache"), Loc(@"Steam\htmlcache\Default\Code Cache"), Loc(@"Steam\htmlcache\Cache"), Loc(@"Steam\htmlcache\Code Cache") } });
            l.Add(new Faxina { Titulo = "Downloads antigos do Windows Update", Comando = "softwaredistribution", Dias = 10, Texto = "Pacotes de atualização com mais de 10 dias. Se faltar algum, o Windows baixa de novo.", Pastas = new[] { Win(@"SoftwareDistribution\Download") } });
            l.Add(new Faxina { Titulo = "Cache de shaders", Comando = "dxcache", Texto = "Use só se um jogo estiver com defeito gráfico ou faltar espaço. Os jogos podem engasgar nas primeiras partidas até refazer.", Pastas = new[] { Loc("D3DSCache"), Loc(@"NVIDIA\DXCache"), Loc(@"NVIDIA\GLCache"), Loc(@"AMD\DxCache"), Loc(@"AMD\DxcCache") } });
            l.Add(new Faxina { Titulo = "Prefetch", Comando = "prefetch", Dias = 30, Texto = "O Windows usa para abrir programas mais rápido. Limpar libera pouco e não aumenta o FPS.", Pastas = new[] { Win("Prefetch") } });
            l.Add(new Faxina { Titulo = "Lista de arquivos recentes", Comando = "recent", Texto = "Apaga só os atalhos do histórico. Os arquivos continuam no lugar.", Pastas = new[] { Roa(@"Microsoft\Windows\Recent") } });
            l.AddRange(nav); return l.Where(f => f.Nave || f.Pastas.Any(Directory.Exists)).ToList();
        }
        // Senhas, favoritos e preenchimento automático ficam em outros arquivos, que nunca entram nestas listas.
        internal static void Navegador(List<Faxina> l, string nome, string proc, string raizCache, string raiz)
        {
            Func<string, string[], string[]> pastas = (r, ns) => Perfis(r).SelectMany(d => ns.Select(n => Path.Combine(d, n))).Where(Directory.Exists).ToArray();
            Func<string[], string[]> arqs = ns => Perfis(raiz).SelectMany(d => ns.SelectMany(n => new[] { "", "-journal", "-wal", "-shm" }.Select(x => Path.Combine(d, n + x)))).Where(File.Exists).ToArray();
            Nav(l, "Cache do " + nome, "cache", proc, true, "Cópias de sites. Senhas, histórico, favoritos e logins ficam.", pastas(raizCache, new[] { "Cache", "Code Cache", "GPUCache" }), new string[0]);
            Nav(l, "Histórico do " + nome, "histórico", proc, false, "Sites visitados, lista de downloads e endereços sugeridos neste PC. Favoritos, senhas e os arquivos baixados ficam. Com a sincronização ligada, apague também na sua conta.", new string[0], arqs(new[] { "History", "Visited Links", "Top Sites", "Shortcuts", "Network Action Predictor" }));
            Nav(l, "Cookies do " + nome, "cookies", proc, false, "Você sai da conta em todos os sites e precisa entrar de novo. As senhas salvas ficam.", new string[0], arqs(new[] { @"Network\Cookies", "Cookies" }));
            Nav(l, "Abas salvas do " + nome, "sessão", proc, false, "O navegador esquece as abas da última vez e não consegue reabri-las.", pastas(raiz, new[] { "Sessions", "Sessions_Encrypted" }), new string[0]);
        }
        internal static void Firefox(List<Faxina> l, string raizCache, string raiz)
        {
            Func<string, string[]> ps = r => { try { return Directory.Exists(r) ? Directory.GetDirectories(r) : new string[0]; } catch (IOException) { return new string[0]; } catch (UnauthorizedAccessException) { return new string[0]; } };
            Nav(l, "Cache do Firefox", "cache", "firefox", true, "Cópias de sites. Senhas, histórico, favoritos e logins ficam.", ps(raizCache).Select(d => Path.Combine(d, "cache2")).Where(Directory.Exists).ToArray(), new string[0]);
            Nav(l, "Cookies do Firefox", "cookies", "firefox", false, "Você sai da conta em todos os sites e precisa entrar de novo. O histórico fica, porque o Firefox guarda os favoritos no mesmo arquivo.", new string[0], ps(raiz).SelectMany(d => new[] { "", "-wal", "-shm" }.Select(x => Path.Combine(d, "cookies.sqlite" + x))).Where(File.Exists).ToArray());
        }
        static void Nav(List<Faxina> l, string tit, string cmd, string proc, bool marca, string txt, string[] pastas, string[] soltos) { if (pastas.Length + soltos.Length > 0) l.Add(new Faxina { Titulo = tit, Comando = cmd, Marcado = marca, Texto = txt, Nave = true, Programas = new[] { proc }, Pastas = pastas, Soltos = soltos }); }
        static List<string> Perfis(string raiz)
        {
            var p = new List<string>();
            try { if (Directory.Exists(raiz)) { p.Add(raiz); p.AddRange(Directory.GetDirectories(raiz).Where(x => Path.GetFileName(x) == "Default" || Path.GetFileName(x).StartsWith("Profile "))); } } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return p;
        }
        // Pede para as janelas fecharem, como no X. Só encerra o que sobrou em segundo plano, sem janela nenhuma. Se uma janela ficar (ex.: download em andamento), não força.
        public static bool Fechar(string proc)
        {
            var pedidas = new HashSet<IntPtr>(); int eu; using (var p = Process.GetCurrentProcess()) eu = p.SessionId; int semJanela = 0;
            for (int i = 0; i < 40; i++)
            {
                var ps = Process.GetProcessesByName(proc).Where(p => p.SessionId == eu).ToList();
                try
                {
                    if (ps.Count == 0) return true; var js = ps.Where(p => { try { return p.MainWindowHandle != IntPtr.Zero; } catch (InvalidOperationException) { return false; } }).ToList(); semJanela = js.Count == 0 ? semJanela + 1 : 0;
                    foreach (var p in js) if (pedidas.Add(p.MainWindowHandle)) p.CloseMainWindow();
                    if (semJanela >= 8) foreach (var p in ps) try { p.Kill(); } catch (InvalidOperationException) { } catch (System.ComponentModel.Win32Exception) { }
                }
                catch (InvalidOperationException) { }
                finally { foreach (var p in ps) p.Dispose(); }
                System.Threading.Thread.Sleep(250);
            }
            return false;
        }
        public string Aberto() { return Programas.FirstOrDefault(n => { var q = Process.GetProcessesByName(n); foreach (var x in q) x.Dispose(); return q.Length > 0; }); }

        // Nunca entra em atalhos de pasta (junções), que poderiam levar para fora do cache.
        static IEnumerable<FileInfo> Arquivos(DirectoryInfo d, DateTime limite)
        {
            FileSystemInfo[] itens;
            try { if (!d.Exists || (d.Attributes & FileAttributes.ReparsePoint) != 0) yield break; itens = d.GetFileSystemInfos(); }
            catch (IOException) { yield break; }
            catch (UnauthorizedAccessException) { yield break; }
            foreach (var i in itens)
            {
                if ((i.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                var sub = i as DirectoryInfo;
                if (sub != null) { foreach (var f in Arquivos(sub, limite)) yield return f; }
                else if (i.LastWriteTime < limite && i.CreationTime < limite && i.Name != "desktop.ini") yield return (FileInfo)i;
            }
        }
        IEnumerable<FileInfo> Alcance() { return Pastas.SelectMany(p => Arquivos(new DirectoryInfo(p), Limite)).Concat(Soltos.Select(s => new FileInfo(s)).Where(f => f.Exists && (f.Attributes & FileAttributes.ReparsePoint) == 0)); }
        DateTime Limite { get { return Dias == 0 ? DateTime.MaxValue : DateTime.Now.AddDays(-Dias); } }
        public void Medir()
        {
            N = 0; MB = 0;
            foreach (var f in Alcance()) try { MB += f.Length / 1048576.0; N++; } catch (IOException) { }
            Lido = true;
        }
        public void Limpar(ref int n, ref double mb)
        {
            if (Aberto() != null) return;
            foreach (var f in Alcance().ToList())
                try { double t = f.Length / 1048576.0; f.Delete(); n++; mb += t; } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    class ItemLixo { public string Nome, Origem, Info, Real; public DateTime Quando; public long Bytes; public bool Marcado; }
    static class Lixeira
    {
        [StructLayout(LayoutKind.Sequential)] struct INFO { public int cb; public long tam, n; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string r, ref INFO i);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr h, string r, uint f);
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct OP { public IntPtr h; public uint f; public string de, para; public ushort fl; [MarshalAs(UnmanagedType.Bool)] public bool abort; public IntPtr m; public string t; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHFileOperation(ref OP o);

        public static void Resumo(out long n, out double mb) { var i = new INFO { cb = Marshal.SizeOf(typeof(INFO)) }; SHQueryRecycleBin(null, ref i); n = i.n; mb = i.tam / 1048576.0; }
        public static void Esvaziar() { int r = SHEmptyRecycleBin(IntPtr.Zero, null, 7); if (r != 0 && r != unchecked((int)0x8000FFFF)) throw new IOException("a Lixeira não pôde ser esvaziada (código " + r + ")"); }

        // Manda para a Lixeira. Se o arquivo não couber nela, o Windows pergunta antes de apagar de vez.
        public static bool Mandar(string arq)
        {
            var o = new OP { f = 3, de = arq + "\0\0", fl = 0x40 | 0x10 | 0x4 | 0x4000 };
            return SHFileOperation(ref o) == 0 && !o.abort && !File.Exists(arq);
        }
        public static List<ItemLixo> Listar()
        {
            var l = new List<ItemLixo>(); string sid = System.Security.Principal.WindowsIdentity.GetCurrent().User.Value;
            foreach (var u in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
            {
                string d = Path.Combine(u.Name, "$Recycle.Bin", sid);
                try { if (Directory.Exists(d)) foreach (var i in Directory.GetFiles(d, "$I*")) { var x = Ler(i); if (x != null) l.Add(x); } }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
            return l.OrderByDescending(x => x.Quando).ToList();
        }
        public static ItemLixo Ler(string info)
        {
            try
            {
                var b = File.ReadAllBytes(info); if (b.Length < 28) return null;
                string orig = BitConverter.ToInt64(b, 0) == 2 ? Encoding.Unicode.GetString(b, 28, Math.Min(b.Length - 28, BitConverter.ToInt32(b, 24) * 2)) : Encoding.Unicode.GetString(b, 24, b.Length - 24);
                orig = orig.Split('\0')[0]; string real = Path.Combine(Path.GetDirectoryName(info), "$R" + Path.GetFileName(info).Substring(2));
                if (orig == "" || !(File.Exists(real) || Directory.Exists(real))) return null;
                return new ItemLixo { Nome = Path.GetFileName(orig), Origem = Path.GetDirectoryName(orig), Info = info, Real = real, Bytes = BitConverter.ToInt64(b, 8), Quando = DateTime.FromFileTime(BitConverter.ToInt64(b, 16)) };
            }
            catch (IOException) { return null; } catch (UnauthorizedAccessException) { return null; } catch (ArgumentException) { return null; }
        }
        public static void Apagar(ItemLixo x)
        {
            if (Directory.Exists(x.Real)) { if ((File.GetAttributes(x.Real) & FileAttributes.ReparsePoint) != 0) Directory.Delete(x.Real); else Directory.Delete(x.Real, true); }
            else { File.SetAttributes(x.Real, FileAttributes.Normal); File.Delete(x.Real); }
            File.Delete(x.Info);
        }
    }

    static class Abrir
    {
        // O app roda como administrador. Pedir para o Explorer abrir faz o programa iniciar com as permissões normais da pessoa.
        public static void Normal(string arq, string args)
        {
            dynamic janelas = ((dynamic)Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"))).Windows();
            int h = 0; dynamic mesa = janelas.FindWindowSW(0, 0, 8, ref h, 1);
            if (mesa == null) throw new InvalidOperationException("o Explorer não respondeu");
            mesa.Document.Application.ShellExecute(arq, args ?? "", "", "open", 1);
        }
        public static void Separar(string cmd, out string arq, out string args)
        {
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim()); Match m;
            if ((m = Regex.Match(cmd, "^\"([^\"]+)\"\\s*(.*)$")).Success || (m = Regex.Match(cmd, @"^(.+?\.exe)(?:\s+(.*))?$", RegexOptions.IgnoreCase)).Success || (m = Regex.Match(cmd, @"^(\S+)\s*(.*)$")).Success) { arq = m.Groups[1].Value; args = m.Groups[2].Value; }
            else { arq = cmd; args = ""; }
            if (Path.GetFileNameWithoutExtension(arq).Equals("msiexec", StringComparison.OrdinalIgnoreCase)) args = Regex.Replace(args, @"/I\s*\{", "/X{", RegexOptions.IgnoreCase);
        }
        public static string Sistema(string s) { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), s); }
    }

    class Comando
    {
        public string Titulo, Nome, Texto, Grupo, Arq, Args; public bool Confirma;
        static Comando C(string g, string nome, string tit, string txt, string arq, string args, bool conf) { return new Comando { Grupo = g, Nome = nome, Titulo = tit, Texto = txt, Arq = arq, Args = args, Confirma = conf }; }
        public static List<Comando> Todos()
        {
            string s = "Ferramentas do Windows", c = "Pastas do Executar", r = "Reparo", cmd = Abrir.Sistema("cmd.exe"), exp = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"), mmc = Abrir.Sistema("mmc.exe");
            return new List<Comando> {
                C(c, "%temp%", "Temporários dos programas", "Abre a pasta para você ver o que tem.", exp, "\"" + Path.GetTempPath() + "\"", false),
                C(c, "temp", "Temporários do Windows", "Abre a pasta Temp do Windows.", exp, "\"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Temp") + "\"", false),
                C(c, "prefetch", "Prefetch", "Dados que aceleram a abertura dos programas.", exp, "\"" + Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch") + "\"", false),
                C(c, "recent", "Arquivos recentes", "Atalhos dos últimos arquivos abertos.", exp, "\"" + Environment.GetFolderPath(Environment.SpecialFolder.Recent) + "\"", false),
                C(s, "cleanmgr", "Limpeza de Disco", "Limpeza oficial, com opção para instalações antigas do Windows.", Abrir.Sistema("cleanmgr.exe"), "", false),
                C(s, "dfrgui", "Otimizar unidades", "Desfragmenta HD e faz a manutenção certa (TRIM) no SSD.", Abrir.Sistema("dfrgui.exe"), "", false),
                C(s, "resmon", "Monitor de Recursos", "Mostra o que usa processador, disco, rede e memória agora.", Abrir.Sistema("resmon.exe"), "", false),
                C(s, "taskmgr", "Gerenciador de Tarefas", "Feche o que está pesando antes de jogar.", Abrir.Sistema("taskmgr.exe"), "", false),
                C(s, "perfmon /rel", "Histórico de confiabilidade", "Linha do tempo com travamentos e desligamentos do PC.", Abrir.Sistema("perfmon.exe"), "/rel", false),
                C(s, "dxdiag", "Diagnóstico do DirectX", "Informações de vídeo, som e DirectX.", Abrir.Sistema("dxdiag.exe"), "", false),
                C(s, "mdsched", "Teste de memória", "Testa a RAM. O Windows pergunta quando reiniciar.", Abrir.Sistema("mdsched.exe"), "", false),
                C(s, "msconfig", "Configuração do Sistema", "Opções de inicialização. Não mude o que você não conhece.", Abrir.Sistema("msconfig.exe"), "", false),
                C(r, "ipconfig /flushdns", "Limpar DNS", "Ajuda quando um site ou jogo não conecta. Não muda o ping.", cmd, "/k ipconfig /flushdns", true),
                C(r, "sfc /scannow", "Reparar arquivos do Windows", "Procura e conserta arquivos do sistema. Leva alguns minutos.", cmd, "/k sfc /scannow", true),
                C(r, "dism /restorehealth", "Reparar a imagem do Windows", "Use antes do sfc se ele não resolver. Precisa de internet.", cmd, "/k dism /Online /Cleanup-Image /RestoreHealth", true),
                C(r, "dism /componentcleanup", "Limpar versões antigas de componentes", "Libera espaço deixado por atualizações já instaladas.", cmd, "/k dism /Online /Cleanup-Image /StartComponentCleanup", true),
                C(r, "chkdsk /scan", "Verificar o disco do Windows", "Procura erros no disco sem reiniciar.", cmd, "/k chkdsk " + Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\') + " /scan", true)
            };
        }
        public void Rodar() { Process.Start(new ProcessStartInfo(Arq, Args) { UseShellExecute = false }); }
    }
}
