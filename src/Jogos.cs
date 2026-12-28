using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PCTurbo
{
    class Opcao { public string Nome, Atual = "", Ideal = "", Chave, Valor; public bool Diferente { get { return Atual != "" && Ideal != "" && Atual != Ideal; } } }

    class Jogo
    {
        public string Nome, Loja, Pasta, Exe = "", Capa, AppId, Config, ConfigTipo; public double GB; public DateTime? Uso; public string Disco = ""; public bool EmHD, Baixando, AntiCheat, Competitivo;
        public string Id { get { return (Pasta + "|" + Nome).ToLowerInvariant(); } }

        // ---------- encontrar ----------
        static readonly Regex NaoJogo = new Regex(@"Redistributable|Dedicated Server|Steamworks|Wallpaper Engine|^DSX|Proton|Steam Linux|SteamVR|Soundtrack|Benchmark|Unreal Engine|Launcher|Quixel", RegexOptions.IgnoreCase);
        static readonly Regex Protegidos = new Regex(@"valorant|league of legends|EA SPORTS FC|^FC 2\d|fortnite|apex legends|counter-strike|call of duty|warzone|battlefield|rainbow six|roblox|pubg|rust$|genshin|destiny|faceit|overwatch|teamfight|marvel rivals|dead by daylight|escape from tarkov|the finals|deadlock|arc raiders|fall guys", RegexOptions.IgnoreCase);
        static readonly Regex Disputa = new Regex(@"valorant|league of legends|fortnite|apex legends|counter-strike|call of duty|warzone|battlefield|rainbow six|pubg|overwatch|teamfight|rivals|finals|EA SPORTS FC|^FC 2\d|rocket league|deadlock|roblox|left 4 dead", RegexOptions.IgnoreCase);

        public static List<Jogo> Listar(Diagnostico diag)
        {
            var l = new List<Jogo>();
            foreach (var f in new Action<List<Jogo>>[] { Steam, Riot, Epic, Registro, Avulsos }) try { f(l); } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (System.Security.SecurityException) { }
            foreach (var j in l)
            {
                j.Nome = Regex.Replace(j.Nome, "[™®©]", "").Trim(); j.AntiCheat = Protegidos.IsMatch(j.Nome); j.Competitivo = Disputa.IsMatch(j.Nome); j.Disco = Path.GetPathRoot(j.Pasta).TrimEnd('\\');
                if (diag != null) j.EmHD = diag.Discos.Any(d => (d.Letras ?? "").Contains(j.Disco) && d.Tipo == "HD");
                if (j.Exe == "") j.Exe = Principal(j.Pasta, j.Nome); j.AcharConfig();
            }
            return l.GroupBy(j => j.Nome.ToLowerInvariant()).Select(g => g.OrderByDescending(j => j.Uso ?? DateTime.MinValue).First()).OrderByDescending(j => j.Uso ?? DateTime.MinValue).ThenBy(j => j.Nome).ToList();
        }
        static string V(string t, string k) { var m = Regex.Match(t, "\"" + k + "\"\\s+\"([^\"]*)\"", RegexOptions.IgnoreCase); return m.Success ? m.Groups[1].Value : ""; }
        static void Steam(List<Jogo> l)
        {
            string sp; using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) sp = k == null ? null : k.GetValue("SteamPath") as string;
            if (sp == null) return; sp = sp.Replace('/', '\\'); string lib = Path.Combine(sp, @"steamapps\libraryfolders.vdf"); if (!File.Exists(lib)) return;
            foreach (Match m in Regex.Matches(File.ReadAllText(lib, Encoding.UTF8), "\"path\"\\s+\"([^\"]+)\""))
            {
                string p = Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), "steamapps"); if (!Directory.Exists(p)) continue;
                foreach (var a in Directory.GetFiles(p, "appmanifest_*.acf"))
                {
                    string t = File.ReadAllText(a, Encoding.UTF8), n = V(t, "name"), d = Path.Combine(p, "common", V(t, "installdir")); if (n == "" || NaoJogo.IsMatch(n) || !Directory.Exists(d)) continue;
                    long uso; double tam; long.TryParse(V(t, "LastPlayed"), out uso); double.TryParse(V(t, "SizeOnDisk"), out tam); string id = V(t, "appid"); int fl; int.TryParse(V(t, "StateFlags"), out fl);
                    var j = new Jogo { Nome = n, Loja = "Steam", Pasta = d, AppId = id, GB = tam / 1073741824, Baixando = (fl & 4) == 0 }; if (uso > 0) j.Uso = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(uso).ToLocalTime();
                    string c = Path.Combine(sp, @"appcache\librarycache", id);
                    if (Directory.Exists(c)) foreach (var arq in new[] { "library_hero.jpg", "library_header.jpg", "header.jpg" }) { var x = Directory.GetFiles(c, arq, SearchOption.AllDirectories).FirstOrDefault(); if (x != null) { j.Capa = x; break; } }
                    l.Add(j);
                }
            }
        }
        static void Riot(List<Jogo> l)
        {
            string r = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Riot Games\Metadata"); if (!Directory.Exists(r)) return;
            var nomes = new Dictionary<string, string> { { "valorant.live", "VALORANT" }, { "league_of_legends.live", "League of Legends" }, { "lion.live", "2XKO" }, { "bacon.live", "Legends of Runeterra" } };
            foreach (var n in nomes)
            {
                string y = Path.Combine(r, n.Key, n.Key + ".product_settings.yaml"); if (!File.Exists(y)) continue;
                var m = Regex.Match(File.ReadAllText(y), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)"); if (!m.Success) continue;
                string d = m.Groups[1].Value.Trim().Replace('/', '\\'); if (!Directory.Exists(d)) continue;
                var j = new Jogo { Nome = n.Value, Loja = "Riot", Pasta = d }; if (j.Nome == "VALORANT") { string e = Path.Combine(d, @"ShooterGame\Binaries\Win64\VALORANT-Win64-Shipping.exe"); if (!File.Exists(e)) continue; j.Exe = e; }
                l.Add(j);
            }
        }
        static void Epic(List<Jogo> l)
        {
            string r = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests"); if (!Directory.Exists(r)) return;
            foreach (var f in Directory.GetFiles(r, "*.item"))
            {
                string t = File.ReadAllText(f, Encoding.UTF8); Func<string, string> v = k => { var m = Regex.Match(t, "\"" + k + "\"\\s*:\\s*\"?([^\",\\r\\n]*)"); return m.Success ? m.Groups[1].Value.Replace(@"\\", @"\").Replace('/', '\\') : ""; };
                string n = v("DisplayName"), d = v("InstallLocation"), e = v("LaunchExecutable"); if (n == "" || NaoJogo.IsMatch(n) || !Directory.Exists(d)) continue;
                double b; double.TryParse(v("InstallSize"), out b); var j = new Jogo { Nome = n, Loja = "Epic", Pasta = d, GB = b / 1073741824 }; if (e != "" && File.Exists(Path.Combine(d, e))) j.Exe = Path.Combine(d, e); l.Add(j);
            }
        }
        static void Registro(List<Jogo> l)
        {
            using (var g = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games")) if (g != null) foreach (var n in g.GetSubKeyNames()) using (var k = g.OpenSubKey(n)) { string d = Convert.ToString(k.GetValue("path")), e = Convert.ToString(k.GetValue("exe")); if (Directory.Exists(d)) l.Add(new Jogo { Nome = Convert.ToString(k.GetValue("gameName")), Loja = "GOG", Pasta = d, Exe = File.Exists(e) ? e : "" }); }
            using (var u = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Ubisoft\Launcher\Installs")) if (u != null) foreach (var n in u.GetSubKeyNames()) using (var k = u.OpenSubKey(n)) { string d = Convert.ToString(k.GetValue("InstallDir")).Replace('/', '\\').TrimEnd('\\'); if (Directory.Exists(d)) l.Add(new Jogo { Nome = Path.GetFileName(d), Loja = "Ubisoft", Pasta = d }); }
            string mc = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft"); if (File.Exists(Path.Combine(mc, "options.txt"))) l.Add(new Jogo { Nome = "Minecraft", Loja = "Mojang", Pasta = mc, Config = Path.Combine(mc, "options.txt"), ConfigTipo = "minecraft", Uso = File.GetLastWriteTime(Path.Combine(mc, "options.txt")) });
            string rb = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Roblox\Versions");
            if (Directory.Exists(rb)) { var e = Directory.GetFiles(rb, "RobloxPlayerBeta.exe", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTime).FirstOrDefault(); if (e != null) l.Add(new Jogo { Nome = "Roblox", Loja = "Roblox", Pasta = Path.GetDirectoryName(e), Exe = e }); }
        }
        // Jogos que o próprio Windows reconheceu quando foram abertos.
        static void Avulsos(List<Jogo> l)
        {
            using (var c = Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children"))
                if (c != null) foreach (var n in c.GetSubKeyNames()) using (var k = c.OpenSubKey(n))
                        {
                            string e = Convert.ToString(k.GetValue("MatchedExeFullPath")); if (e == "" || !File.Exists(e) || Path.GetFileName(e).StartsWith("java", StringComparison.OrdinalIgnoreCase)) continue;
                            var dono = l.FirstOrDefault(j => e.StartsWith(j.Pasta + "\\", StringComparison.OrdinalIgnoreCase)); if (dono != null) { if (dono.Exe == "") dono.Exe = e; continue; }
                            var vi = FileVersionInfo.GetVersionInfo(e); string d = Path.GetDirectoryName(e), nome = (vi.ProductName ?? "").Trim();
                            var b = Regex.Match(e, @"^(.+?)\\(?:[^\\]+\\)?Binaries\\Win", RegexOptions.IgnoreCase); if (b.Success) d = b.Groups[1].Value; if (nome.Length < 3 || nome.StartsWith("BootstrapPackagedGame")) nome = Path.GetFileName(d);
                            if (d.Length > 3 && !NaoJogo.IsMatch(nome)) l.Add(new Jogo { Nome = nome, Loja = "Avulso", Pasta = d, Exe = e });
                        }
        }
        static string Principal(string d, string nome)
        {
            try
            {
                var ls = Directory.GetFiles(d, "*.exe").ToList(); foreach (var s in Directory.GetDirectories(d)) { foreach (var x in new[] { @"Binaries\Win64", "x64", "win64" }) { var b = Path.Combine(s, x); if (Directory.Exists(b)) ls.AddRange(Directory.GetFiles(b, "*.exe")); } if (Regex.IsMatch(Path.GetFileName(s), "^(bin|game|x64)$", RegexOptions.IgnoreCase)) ls.AddRange(Directory.GetFiles(s, "*.exe")); }
                return ls.Where(x => !Regex.IsMatch(Path.GetFileName(x), "crash|unins|setup|redist|launcher|install|report|helper|anticheat|EAC|cef", RegexOptions.IgnoreCase)).OrderByDescending(x => x.EndsWith("-Shipping.exe")).ThenByDescending(x => new FileInfo(x).Length).FirstOrDefault() ?? "";
            }
            catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; }
        }
        void AcharConfig()
        {
            if (Config != null) return; string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (Nome == "VALORANT") { string v = Path.Combine(la, @"VALORANT\Saved\Config"); if (Directory.Exists(v)) { Config = Directory.GetFiles(v, "RiotUserSettings.ini", SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTime).FirstOrDefault(); ConfigTipo = "valorant"; } return; }
            if (Regex.IsMatch(Nome, @"^(EA SPORTS )?FC \d\d")) { string f = Path.Combine(la, "EA SPORTS " + Regex.Match(Nome, @"FC \d\d").Value, "fcsetup.ini"); if (File.Exists(f)) { Config = f; ConfigTipo = "fc"; } return; }
            var cand = new List<string>(); var b = Regex.Match(Exe, @"\\([^\\]+)\\Binaries\\Win", RegexOptions.IgnoreCase); if (b.Success) cand.Add(b.Groups[1].Value);
            if (Exe != "") cand.Add(Regex.Replace(Path.GetFileNameWithoutExtension(Exe), "-Win64-Shipping|-WinGDK-Shipping", "", RegexOptions.IgnoreCase)); cand.Add(Path.GetFileName(Pasta));
            foreach (var c in cand.Distinct()) foreach (var w in new[] { "WindowsNoEditor", "Windows", "WindowsClient" }) { string f = Path.Combine(la, c, @"Saved\Config", w, "GameUserSettings.ini"); if (File.Exists(f)) { Config = f; ConfigTipo = "unreal"; return; } }
        }

        // ---------- recomendar ----------
        // Só grava em jogos sem anti-cheat e com formato de configuração conhecido.
        public bool PodeGravar { get { return Config != null && !Baixando && !semOpcoes && !AntiCheat && (ConfigTipo == "unreal" || ConfigTipo == "minecraft"); } }
        bool semOpcoes;
        static readonly string[] Nivel = { "Baixo", "Médio", "Alto", "Épico", "Cinematográfico" };
        // chave, nome, valores para Desempenho, Equilibrado e Qualidade
        static readonly string[][] Unreal = {
            new[] { "sg.ShadowQuality", "Sombras", "0", "1", "3" }, new[] { "sg.EffectsQuality", "Efeitos", "0", "2", "3" }, new[] { "sg.PostProcessQuality", "Pós-processamento", "0", "1", "3" }, new[] { "sg.GlobalIlluminationQuality", "Iluminação global", "0", "1", "3" }, new[] { "sg.ReflectionQuality", "Reflexos", "0", "1", "3" },
            new[] { "sg.FoliageQuality", "Vegetação", "0", "2", "3" }, new[] { "sg.ShadingQuality", "Sombreamento", "1", "2", "3" }, new[] { "sg.AntiAliasingQuality", "Antisserrilhado", "1", "2", "3" }, new[] { "sg.ViewDistanceQuality", "Distância de visão", "2", "2", "3" }, new[] { "sg.TextureQuality", "Texturas", "*", "*", "*" } };
        public List<Opcao> Opcoes(int perfil, Diagnostico d)
        {
            var l = new List<Opcao>(); double vram = d == null || d.VramGB <= 0 ? 6 : d.VramGB; string gpu = d == null ? "" : d.Gpu ?? ""; bool rtx = gpu.Contains("RTX"), rx = gpu.Contains("Radeon") || gpu.Contains("Arc"); bool gera = Regex.IsMatch(gpu, @"RTX [45]0\d\d");
            string t = ""; try { if (Config != null) t = File.ReadAllText(Config); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            Func<string, string> le = k => { var m = Regex.Match(t, "^" + Regex.Escape(k) + @"\s*[=:]\s*([^\r\n]*)", RegexOptions.Multiline); return m.Success ? m.Groups[1].Value.Trim() : null; };
            if (ConfigTipo == "unreal" && t != "")
            {
                foreach (var u in Unreal)
                {
                    string a = le(u[0]); int n; if (a == null || !int.TryParse(a, out n)) continue;
                    string alvo = u[2 + perfil]; if (alvo == "*") alvo = vram >= 8 ? "3" : vram >= 6 ? "2" : "1";
                    l.Add(new Opcao { Nome = u[1], Chave = u[0], Valor = alvo, Atual = n >= 0 && n < 5 ? Nivel[n] : a, Ideal = Nivel[int.Parse(alvo)] });
                }
                string v = le("bUseVSync"); if (v != null) l.Add(new Opcao { Nome = "V-Sync", Chave = "bUseVSync", Valor = "False", Atual = Lig(v), Ideal = "Desligado" });
                if (l.Count > 1) return l; l.Clear(); semOpcoes = true; // jogo que não usa as opções padrão: cai na tabela geral
            }
            if (ConfigTipo == "minecraft" && t != "")
            {
                Action<string, string, string[], Func<string, string>> m = (k, n, vs, f) => { var a = le(k); if (a != null) l.Add(new Opcao { Nome = n, Chave = k, Valor = vs[perfil], Atual = f(a), Ideal = f(vs[perfil]) }); };
                Func<string, string> pal = x => x + " blocos"; m("renderDistance", "Distância de renderização", new[] { "8", "12", "18" }, pal); m("simulationDistance", "Distância de simulação", new[] { "5", "8", "12" }, pal);
                m("enableVsync", "V-Sync", new[] { "false", "false", "false" }, Lig); m("entityShadows", "Sombras de criaturas", new[] { "false", "true", "true" }, Lig); m("biomeBlendRadius", "Mistura de biomas", new[] { "0", "2", "3" }, x => x == "0" ? "Desligada" : "Nível " + x); m("mipmapLevels", "Mipmaps", new[] { "2", "4", "4" }, x => "Nível " + x);
                return l;
            }
            if (ConfigTipo == "valorant" && t != "")
            {
                Action<string, string, string[], string> v = (k, n, ids, nomes) => { var a = le("EAresIntSettingName::" + k); int i; var ns = nomes.Split('|'); l.Add(new Opcao { Nome = n, Atual = a != null && int.TryParse(a, out i) && i >= 0 && i < ns.Length ? ns[i] : "", Ideal = ns[int.Parse(ids[perfil])] }); };
                Action<string, string, bool> b = (k, n, liga) => { var a = le("EAresBoolSettingName::" + k); l.Add(new Opcao { Nome = n, Atual = a == null ? "" : Lig(a), Ideal = liga ? "Ligado" : "Desligado" }); };
                string q = "Baixo|Médio|Alto"; v("MaterialQuality", "Qualidade do material", new[] { "0", "1", "2" }, q); v("TextureQuality", "Qualidade da textura", new[] { "0", "1", "2" }, q); v("DetailQuality", "Qualidade de detalhes", new[] { "0", "1", "2" }, q); v("UIQuality", "Qualidade da interface", new[] { "0", "0", "1" }, q);
                b("VignetteEnabled", "Vinheta", false); b("ShadowsEnabled", "Lançar sombras", perfil == 2); v("NvidiaReflexLowLatencySetting", "NVIDIA Reflex", new[] { "2", "2", "2" }, "Desligado|Ligado|Ligado + Boost"); if (!gpu.Contains("NVIDIA")) l.RemoveAt(l.Count - 1);
                l.Add(new Opcao { Nome = "V-Sync", Ideal = "Desligado" }); return l;
            }
            if (ConfigTipo == "fc" && t != "")
            {
                int hz = d == null ? 60 : Hz(d); string fps = le("MAX_FRAME_RATE"), vs = le("WAITFORVSYNC"); int n;
                l.Add(new Opcao { Nome = "Limite de FPS", Atual = fps == null ? "" : fps == "0" ? "Sem limite" : fps + " FPS", Ideal = perfil == 2 ? "60 FPS" : hz >= 120 ? "Sem limite" : hz + " FPS" });
                l.Add(new Opcao { Nome = "V-Sync", Atual = vs == null ? "" : vs == "0" ? "Desligado" : "Ligado", Ideal = "Desligado" }); string dr = le("DYNAMIC_RESOLUTION"); l.Add(new Opcao { Nome = "Resolução dinâmica", Atual = dr == null || !int.TryParse(dr, out n) || n < 0 ? "" : n == 0 ? "Desligada" : "Ligada", Ideal = "Desligada" });
                l.Add(new Opcao { Nome = "Cabelo com fios", Ideal = perfil == 2 ? "Ligado" : "Desligado" }); l.Add(new Opcao { Nome = "Qualidade da torcida", Ideal = new[] { "Baixa", "Média", "Alta" }[perfil] }); l.Add(new Opcao { Nome = "Desfoque de movimento", Ideal = "Desligado" }); return l;
            }
            Action<string, string, string, string> g = (n, a, b, c) => l.Add(new Opcao { Nome = n, Ideal = perfil == 0 ? a : perfil == 1 ? b : c });
            g("Sombras", "Baixo", "Médio", "Alto"); g("Efeitos volumétricos e neblina", "Baixo", "Médio", "Alto"); g("Reflexos", "Baixo", "Médio", "Alto"); g("Oclusão de ambiente", "Desligada", "Ligada", "Ligada");
            string tx = vram >= 12 ? "Alto" : vram >= 8 ? "Médio a alto" : vram >= 6 ? "Médio" : "Baixo"; g("Texturas (" + vram.ToString("0") + " GB de vídeo)", tx, tx, vram >= 8 ? "Alto" : tx);
            g("Desfoque de movimento", "Desligado", "Desligado", "Opcional"); if (!Competitivo) g("Ray tracing", "Desligado", "Desligado", rtx || rx ? "Só se sobrar FPS" : "Desligado");
            string up = rtx ? "DLSS" : "FSR ou XeSS"; g(up + " (se o jogo tiver)", Competitivo ? "Só se faltar FPS" : "Desempenho", "Qualidade", "Qualidade"); if (gera && !Competitivo) g("Geração de quadros", "Opcional, com 60 FPS ou mais", "Opcional, com 60 FPS ou mais", "Opcional, com 60 FPS ou mais");
            if (gpu.Contains("NVIDIA")) g("NVIDIA Reflex (se tiver)", "Ligado + Boost", "Ligado", "Ligado"); g("V-Sync", "Desligado", "Desligado", "Desligado"); return l;
        }
        static string Lig(string v) { return v.Equals("true", StringComparison.OrdinalIgnoreCase) || v == "1" ? "Ligado" : "Desligado"; }
        static int Hz(Diagnostico d) { var x = d.Linhas.FirstOrDefault(i => i.Nome == "Monitor principal"); var m = x == null ? null : Regex.Match(x.Valor, @"(\d+) Hz"); return m != null && m.Success ? int.Parse(m.Groups[1].Value) : 60; }
        public List<string> Dicas(Diagnostico d)
        {
            var l = new List<string>(); int hz = d == null ? 60 : Hz(d);
            if (EmHD) l.Add("Este jogo está no HD (" + Disco + "). Mover para um SSD reduz o carregamento e as travadinhas ao entrar em áreas novas." + (Loja == "Steam" ? " Na Steam: Propriedades > Arquivos instalados > Mover." : ""));
            if (Competitivo && hz >= 120) l.Add("Seu monitor é de " + hz + " Hz: priorize FPS estável perto disso e use tela cheia.");
            if (!Competitivo) l.Add("Em modo história, limitar a um FPS que o PC segura o tempo todo dá mais fluidez do que picos altos.");
            if (AntiCheat) l.Add("Este jogo tem anti-cheat. O app só mostra o ideal; mude as opções dentro do próprio jogo.");
            else if (!PodeGravar) l.Add("O app não consegue ler as opções deste jogo. Mude dentro do jogo usando a tabela como guia.");
            return l;
        }

        // ---------- gravar ----------
        public bool Rodando { get { if (Exe == "") return false; var q = Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)); foreach (var x in q) x.Dispose(); return q.Length > 0; } }
        public static string PastaCopias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"PCTurbo\jogos");
        string Copia_ { get { using (var h = System.Security.Cryptography.SHA256.Create()) return Path.Combine(PastaCopias, BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Config.ToLowerInvariant())), 0, 10).Replace("-", "") + ".bak"); } }
        public bool TemCopia { get { return Config != null && File.Exists(Copia_); } }
        void Conferir()
        {
            if (!PodeGravar) throw new InvalidOperationException("este jogo só pode ser ajustado por dentro dele");
            if (Rodando || ConfigTipo == "minecraft" && Process.GetProcessesByName("javaw").Length > 0) throw new InvalidOperationException("feche o jogo primeiro");
            var a = File.GetAttributes(Config); if ((a & (FileAttributes.ReparsePoint | FileAttributes.ReadOnly)) != 0) throw new InvalidOperationException("o arquivo de opções está protegido contra mudanças");
        }
        public int Otimizar(int perfil, Diagnostico d)
        {
            Conferir(); var ops = Opcoes(perfil, d).Where(o => o.Chave != null && o.Diferente).ToList(); if (ops.Count == 0) return 0;
            Directory.CreateDirectory(PastaCopias); if (!TemCopia) File.Copy(Config, Copia_);
            string t; Encoding enc; using (var r = new StreamReader(Config, new UTF8Encoding(false), true)) { t = r.ReadToEnd(); enc = r.CurrentEncoding; }
            foreach (var o in ops) t = Regex.Replace(t, "^(" + Regex.Escape(o.Chave) + @"\s*[=:]\s*)[^\r\n]*", "${1}" + o.Valor, RegexOptions.Multiline);
            File.WriteAllText(Config, t, enc); return ops.Count;
        }
        public void Restaurar() { Conferir(); File.Copy(Copia_, Config, true); File.Delete(Copia_); }
    }
}
