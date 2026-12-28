using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace PCTurbo
{
    class Programa_
    {
        public string Nome, Editor, Pasta, Icone, Remover, Chave; public double MB; public DateTime? Instalado, Uso; public bool Aberto, Peca;
        public bool Parado { get { return !Peca && !Aberto && Uso.HasValue && Uso.Value < DateTime.Now.AddDays(-60); } }
        const string Un = @"Microsoft\Windows\CurrentVersion\Uninstall";
        static readonly Regex Essencial = new Regex(@"Visual C\+\+|\.NET|driver|chipset|physx|vanguard|realtek|webview2|microsoft edge|gameinput|runtime|\baura\b|\basus\b|\bhal\b|armoury|\brog\b|xbox service|frameview|DRAM|redistributable|windows", RegexOptions.IgnoreCase);

        public static List<Programa_> Listar()
        {
            var l = new List<Programa_>();
            Ler(l, Registry.LocalMachine, @"SOFTWARE\" + Un); Ler(l, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\" + Un); Ler(l, Registry.CurrentUser, @"SOFTWARE\" + Un);
            l = l.GroupBy(x => x.Nome.ToLowerInvariant()).Select(g => g.OrderByDescending(x => x.MB).First()).ToList();
            var usos = Usos(); var abertos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses()) { try { abertos.Add(p.MainModule.FileName); } catch (Exception) { } finally { p.Dispose(); } }
            foreach (var p in l)
            {
                string pasta = p.Pasta != "" ? p.Pasta : PastaDoIcone(p.Icone);
                foreach (var u in usos) if ((pasta != "" && u.Key.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase)) || (p.Icone != "" && Path.GetFileName(p.Icone).Equals(u.Key, StringComparison.OrdinalIgnoreCase)) || u.Key.Equals(p.Nome + ".lnk", StringComparison.OrdinalIgnoreCase))
                        if (!p.Uso.HasValue || u.Value > p.Uso) p.Uso = u.Value;
                p.Aberto = pasta != "" && abertos.Any(a => a.StartsWith(pasta + "\\", StringComparison.OrdinalIgnoreCase));
                if (p.MB < 1 && p.Pasta != "" && p.Pasta.Length > 6) p.MB = Tamanho(new DirectoryInfo(p.Pasta), DateTime.Now.AddSeconds(6)) / 1048576.0;
                if (!p.Instalado.HasValue && p.Pasta != "") try { p.Instalado = Directory.GetCreationTime(p.Pasta); } catch (IOException) { }
            }
            return l;
        }
        static string PastaDoIcone(string i)
        {
            if (i == "" || !i.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "";
            string d = Path.GetDirectoryName(i), t = d.ToLowerInvariant();
            return d.Length < 7 || t.Contains("package cache") || t.Contains(@"\windows") || t.Contains("installshield") ? "" : d;
        }
        static void Ler(List<Programa_> l, RegistryKey r, string ch)
        {
            using (var k = r.OpenSubKey(ch))
            {
                if (k == null) return;
                foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n))
                    {
                        if (s == null) continue; string nome = T(s, "DisplayName").Trim(), rem = T(s, "UninstallString");
                        if (nome == "" || rem == "" || Convert.ToString(s.GetValue("SystemComponent")) == "1" || s.GetValue("ParentKeyName") != null) continue;
                        var p = new Programa_ { Nome = nome, Editor = T(s, "Publisher"), Remover = rem, Chave = n, Icone = Regex.Replace(T(s, "DisplayIcon"), @",-?\d+$", "").Trim('"', ' ').Replace('/', '\\').Replace(@"\\", @"\"), Pasta = T(s, "InstallLocation").Trim('"', ' ').Replace('/', '\\').TrimEnd('\\') };
                        try { if (p.Pasta != "" && (!Path.IsPathRooted(p.Pasta) || !Directory.Exists(p.Pasta))) p.Pasta = ""; if (p.Icone != "" && !File.Exists(p.Icone)) p.Icone = ""; } catch (ArgumentException) { p.Pasta = p.Icone = ""; }
                        double kb; if (double.TryParse(Convert.ToString(s.GetValue("EstimatedSize")), out kb)) p.MB = kb / 1024;
                        DateTime d; if (DateTime.TryParseExact(T(s, "InstallDate"), "yyyyMMdd", null, System.Globalization.DateTimeStyles.None, out d) && d <= DateTime.Now) p.Instalado = d;
                        p.Peca = Essencial.IsMatch(nome) || (p.Editor.StartsWith("NVIDIA", StringComparison.OrdinalIgnoreCase) && !nome.StartsWith("NVIDIA App"));
                        l.Add(p);
                    }
            }
        }
        static string T(RegistryKey k, string n) { return Convert.ToString(k.GetValue(n)); }
        public static long Tamanho(DirectoryInfo d, DateTime ate)
        {
            long t = 0; if (DateTime.Now > ate) return t;
            try { foreach (var i in d.EnumerateFileSystemInfos()) { if ((i.Attributes & FileAttributes.ReparsePoint) != 0) continue; var f = i as FileInfo; t += f != null ? f.Length : Tamanho((DirectoryInfo)i, ate); } }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return t;
        }

        // Junta os registros de uso do próprio Windows. Quando não há registro, o app diz isso em vez de adivinhar.
        static Dictionary<string, DateTime> Usos()
        {
            var r = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase); var piso = new DateTime(2015, 1, 1);
            Action<string, long> por = (n, ft) => { if (ft <= 0) return; DateTime d; try { d = DateTime.FromFileTime(ft); } catch (ArgumentOutOfRangeException) { return; } DateTime v; if (d > piso && d <= DateTime.Now.AddDays(1) && (!r.TryGetValue(n, out v) || d > v)) r[n] = d; };
            using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist"))
                if (k != null) foreach (var g in k.GetSubKeyNames()) using (var c = k.OpenSubKey(g + @"\Count"))
                        if (c != null) foreach (var n in c.GetValueNames())
                            {
                                var b = c.GetValue(n) as byte[]; if (b == null || b.Length < 68) continue;
                                string s = new string(n.Select(x => x >= 'a' && x <= 'z' ? (char)('a' + (x - 'a' + 13) % 26) : x >= 'A' && x <= 'Z' ? (char)('A' + (x - 'A' + 13) % 26) : x).ToArray());
                                s = s.Replace("{6D809377-6AF0-444B-8957-A3773F02200E}", Environment.GetEnvironmentVariable("ProgramW6432") ?? "").Replace("{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86));
                                long ft = BitConverter.ToInt64(b, 60); por(s, ft); if (s.EndsWith(".lnk")) por(s.Substring(s.LastIndexOf('\\') + 1), ft);
                            }
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\bam\State\UserSettings\" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value))
                    if (k != null) foreach (var n in k.GetValueNames()) { var b = k.GetValue(n) as byte[]; if (b != null && b.Length >= 8 && n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) por(n.Substring(n.LastIndexOf('\\') + 1), BitConverter.ToInt64(b, 0)); }
            }
            catch (System.Security.SecurityException) { }
            try { foreach (var f in new DirectoryInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Prefetch")).GetFiles("*.pf")) { int i = f.Name.LastIndexOf('-'); if (i > 0) por(f.Name.Substring(0, i), f.LastWriteTime.ToFileTime()); } }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return r;
        }
        public void Desinstalar() { string a, g; Abrir.Separar(Remover, out a, out g); Abrir.Normal(a, g); }
    }

    class ArquivoGrande { public string Caminho; public long Bytes; public DateTime Mexido; public bool Marcado; }
    class PastaUso { public string Nome; public long Bytes; }
    class DiscoUso { public string Letra; public long Total, Livre, Arquivos; public List<PastaUso> Pastas = new List<PastaUso>(); }

    // Percorre todos os discos internos lendo só nome, tamanho e datas. O conteúdo dos arquivos nunca é aberto.
    class Varredura
    {
        public List<DiscoUso> Discos = new List<DiscoUso>(); public List<ArquivoGrande> Parados = new List<ArquivoGrande>(), Recentes = new List<ArquivoGrande>();
        public long Lidos; public volatile bool Cancelar;
        readonly List<string> proibidas = new List<string>(), pessoais = new List<string>();
        static readonly HashSet<string> Soltos = new HashSet<string>(".zip .rar .7z .iso .img .mp4 .mkv .mov .avi .wmv .webm .psd .wav .torrent .apk".Split(' '), StringComparer.OrdinalIgnoreCase);
        static readonly HashSet<string> Instaladores = new HashSet<string>(".exe .msi .msix".Split(' '), StringComparer.OrdinalIgnoreCase);
        readonly string perfil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), sys = Path.GetPathRoot(Environment.SystemDirectory);

        public Varredura(IEnumerable<string> deProgramas)
        {
            proibidas.AddRange(deProgramas.Where(x => !string.IsNullOrEmpty(x) && x.Length > 3).Select(x => x.TrimEnd('\\') + "\\"));
            foreach (var n in new[] { "Downloads", "Desktop", "Documents", "Videos", "Pictures", "Music" }) pessoais.Add(Path.Combine(perfil, n) + "\\");
            foreach (var f in new[] { Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyVideos }) { var p = Environment.GetFolderPath(f); if (p.Length > 3) pessoais.Add(p + "\\"); }
        }
        public void Rodar()
        {
            var ts = new List<Thread>();
            foreach (var u in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
            {
                var d = new DiscoUso { Letra = u.Name.Substring(0, 2), Total = u.TotalSize, Livre = u.TotalFreeSpace }; Discos.Add(d); string raiz = u.Name;
                var t = new Thread(() => { try { Disco(raiz, d); } catch (Exception) { } }, 4 * 1024 * 1024) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; ts.Add(t); t.Start();
            }
            foreach (var t in ts) t.Join();
            Parados = Parados.OrderByDescending(x => x.Bytes).Take(150).ToList(); Recentes = Recentes.OrderByDescending(x => x.Mexido).Take(40).ToList();
        }
        void Disco(string raiz, DiscoUso d)
        {
            long solto = 0;
            foreach (var i in new DirectoryInfo(raiz).GetFileSystemInfos())
            {
                if ((i.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                var f = i as FileInfo; if (f != null) { solto += f.Length; Ver(f, d); continue; }
                bool user = raiz.Equals(sys, StringComparison.OrdinalIgnoreCase) && i.Name.Equals("Users", StringComparison.OrdinalIgnoreCase);
                if (!user) { d.Pastas.Add(new PastaUso { Nome = i.FullName, Bytes = Andar((DirectoryInfo)i, d) }); continue; }
                foreach (var a in Subs((DirectoryInfo)i))
                    if (a.FullName.Equals(perfil, StringComparison.OrdinalIgnoreCase)) foreach (var b in Subs(a)) d.Pastas.Add(new PastaUso { Nome = b.FullName, Bytes = Andar(b, d) });
                    else d.Pastas.Add(new PastaUso { Nome = a.FullName, Bytes = Andar(a, d) });
            }
            d.Pastas.Add(new PastaUso { Nome = "Arquivos soltos em " + raiz, Bytes = solto });
            d.Pastas = d.Pastas.OrderByDescending(x => x.Bytes).ToList();
        }
        static IEnumerable<DirectoryInfo> Subs(DirectoryInfo d) { try { return d.GetDirectories().Where(x => (x.Attributes & FileAttributes.ReparsePoint) == 0).ToList(); } catch (IOException) { } catch (UnauthorizedAccessException) { } return new DirectoryInfo[0]; }
        long Andar(DirectoryInfo d, DiscoUso u)
        {
            long t = 0; if (Cancelar) return 0;
            try
            {
                foreach (var i in d.EnumerateFileSystemInfos())
                {
                    if ((i.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                    var f = i as FileInfo; if (f != null) { t += f.Length; Ver(f, u); } else t += Andar((DirectoryInfo)i, u);
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return t;
        }
        void Ver(FileInfo f, DiscoUso u)
        {
            u.Arquivos++; Interlocked.Increment(ref Lidos);
            if (f.Length < 20L * 1048576 || !PodeSugerir(f.FullName)) return;
            var m = new[] { f.LastWriteTime, f.CreationTime, f.LastAccessTime }.Max(); var a = new ArquivoGrande { Caminho = f.FullName, Bytes = f.Length, Mexido = m };
            if (m < DateTime.Now.AddDays(-60)) lock (Parados) Parados.Add(a);
            else if (f.CreationTime > DateTime.Now.AddDays(-30)) { a.Mexido = f.CreationTime; lock (Recentes) Recentes.Add(a); }
        }
        // Só sugere arquivos avulsos (vídeos, compactados, imagens de disco, instaladores), fora do Windows, de programas e de jogos.
        public bool PodeSugerir(string c)
        {
            string e = Path.GetExtension(c); bool inst = Instaladores.Contains(e); if (!inst && !Soltos.Contains(e)) return false;
            if (proibidas.Any(x => c.StartsWith(x, StringComparison.OrdinalIgnoreCase))) return false;
            if (Regex.IsMatch(c, @"\\(steamapps|SteamLibrary|Riot Games|Epic Games|XboxGames|WindowsApps|Program Files( \(x86\))?|ProgramData|Windows|AppData|\$Recycle\.Bin|System Volume Information|node_modules|\.git)\\", RegexOptions.IgnoreCase)) return false;
            bool pessoal = pessoais.Any(x => c.StartsWith(x, StringComparison.OrdinalIgnoreCase));
            if (!pessoal && c.StartsWith(sys, StringComparison.OrdinalIgnoreCase)) return false;
            if (inst) return c.IndexOf(@"\Downloads\", StringComparison.OrdinalIgnoreCase) > 0 && Regex.IsMatch(Path.GetFileName(c), "setup|install|driver|_app_|msi$", RegexOptions.IgnoreCase) || Path.GetDirectoryName(c).Length == 3 && Regex.IsMatch(Path.GetFileName(c), "setup|install|_app_", RegexOptions.IgnoreCase);
            return true;
        }
    }
}
