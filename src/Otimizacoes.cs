using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace PCTurbo
{
    class ValorReg
    {
        public RegistryKey Raiz; public string Chave, Nome; public object Alvo; public RegistryValueKind Tipo;
        public ValorReg(RegistryKey r, string c, string n, object a, RegistryValueKind t) { Raiz = r; Chave = c; Nome = n; Alvo = a; Tipo = t; }
        public object Atual() { using (var k = Raiz.OpenSubKey(Chave)) return k == null ? null : k.GetValue(Nome); }
        public void Gravar(object v, RegistryValueKind t) { using (var k = Raiz.CreateSubKey(Chave)) k.SetValue(Nome, v, t); }
        public void Remover() { using (var k = Raiz.OpenSubKey(Chave, true)) if (k != null) k.DeleteValue(Nome, false); }
    }

    // Guarda os valores antigos em HKLM, onde só administradores gravam.
    // O caminho a restaurar vem sempre do código, nunca do que foi salvo.
    static class Copia
    {
        public static string Base = @"SOFTWARE\PCTurbo\Copia";
        public static bool Existe(string id) { using (var k = Registry.LocalMachine.OpenSubKey(Base + "\\" + id)) return k != null; }
        public static void Salvar(string id, IList<ValorReg> vs)
        {
            if (Existe(id)) return; // preserva sempre o primeiro valor original
            using (var k = Registry.LocalMachine.CreateSubKey(Base + "\\" + id))
                for (int i = 0; i < vs.Count; i++)
                {
                    var v = vs[i].Atual();
                    if (v == null) { k.SetValue("ausente" + i, 1); continue; }
                    using (var o = vs[i].Raiz.OpenSubKey(vs[i].Chave)) k.SetValue("valor" + i, v, o.GetValueKind(vs[i].Nome));
                }
        }
        public static void Restaurar(string id, IList<ValorReg> vs)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(Base + "\\" + id))
            {
                if (k == null) return;
                for (int i = 0; i < vs.Count; i++)
                {
                    if (k.GetValue("ausente" + i) != null) vs[i].Remover();
                    else if (k.GetValue("valor" + i) != null) vs[i].Gravar(k.GetValue("valor" + i), k.GetValueKind("valor" + i));
                }
            }
            Apagar(id);
        }
        public static void Apagar(string id) { Registry.LocalMachine.DeleteSubKeyTree(Base + "\\" + id, false); }
        public static void SalvarTexto(string id, string v) { if (!Existe(id)) using (var k = Registry.LocalMachine.CreateSubKey(Base + "\\" + id)) k.SetValue("texto", v); }
        public static string LerTexto(string id) { using (var k = Registry.LocalMachine.OpenSubKey(Base + "\\" + id)) return k == null ? null : k.GetValue("texto") as string; }
    }

    class Ajuste
    {
        public string Id;
        public string Titulo { get; set; }
        public string Texto { get; set; }
        public bool Marcado { get; set; }
        public bool Recomendado = true, Reinicia;
        public List<ValorReg> Valores = new List<ValorReg>();

        public virtual bool Feito() { return Valores.All(v => { var a = v.Atual(); return a != null && a.ToString() == v.Alvo.ToString(); }); }
        public virtual void Aplicar() { Copia.Salvar(Id, Valores); foreach (var v in Valores) v.Gravar(v.Alvo, v.Tipo); }
        public virtual void Desfazer() { Copia.Restaurar(Id, Valores); }
        public bool PodeMarcar { get { return !Feito(); } }
        public string Estado { get { return Feito() ? (Copia.Existe(Id) ? "Aplicado pelo PC Turbo" : "Já estava ativo") : Recomendado ? "Recomendado" : "Opcional"; } }
        public string CorEstado { get { return Feito() ? "#6CC08B" : Recomendado ? "#E9B44C" : "#8B95A1"; } }
    }

    class AjusteMouse : Ajuste
    {
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, int[] c, uint d);
        void Ativar()
        {
            var v = Valores.Select(x => { int n; int.TryParse(Convert.ToString(x.Atual()), out n); return n; }).ToArray();
            SystemParametersInfo(4, 0, new[] { v[1], v[2], v[0] }, 2); // limites 1 e 2, velocidade
        }
        public override void Aplicar() { base.Aplicar(); Ativar(); }
        public override void Desfazer() { base.Desfazer(); Ativar(); }
    }

    // Esse valor é uma lista "nome=valor;", então só o item necessário é alterado.
    class AjusteJanela : Ajuste
    {
        const string Item = "SwapEffectUpgradeEnable=";
        public override bool Feito() { return Convert.ToString(Valores[0].Atual()).Contains(Item + "1"); }
        public override void Aplicar()
        {
            Copia.Salvar(Id, Valores);
            var p = Convert.ToString(Valores[0].Atual()).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries).Where(x => !x.StartsWith(Item)).ToList();
            p.Add(Item + "1");
            Valores[0].Gravar(string.Join(";", p) + ";", RegistryValueKind.String);
        }
    }

    class AjusteEnergia : Ajuste
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr r, out IntPtr g);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr r, ref Guid g);
        [DllImport("powrprof.dll", CharSet = CharSet.Unicode)] static extern uint PowerReadFriendlyName(IntPtr r, ref Guid g, IntPtr s, IntPtr c, StringBuilder b, ref uint t);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        static readonly Guid Alto = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        public static Guid Ativo() { IntPtr p; if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return Guid.Empty; var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g; }
        public static string Nome(Guid g) { var b = new StringBuilder(512); uint t = 1024; return PowerReadFriendlyName(IntPtr.Zero, ref g, IntPtr.Zero, IntPtr.Zero, b, ref t) == 0 ? b.ToString() : "desconhecido"; }
        static void Definir(Guid g) { uint r = PowerSetActiveScheme(IntPtr.Zero, ref g); if (r != 0) throw new InvalidOperationException("O Windows não aceitou o plano de energia (código " + r + ")."); }
        public AjusteEnergia()
        {
            var a = Ativo();
            // Um plano personalizado pode já ser agressivo; só recomenda trocar os planos econômicos do Windows.
            Recomendado = a == new Guid("381b4222-f694-41f0-9685-ff5bb260df2e") || a == new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
        }
        public override bool Feito() { return Ativo() == Alto; }
        public override void Aplicar() { Copia.SalvarTexto(Id, Ativo().ToString()); Definir(Alto); }
        public override void Desfazer() { Guid g; if (Guid.TryParse(Copia.LerTexto(Id), out g)) Definir(g); Copia.Apagar(Id); }
    }

    class AjusteHiber : Ajuste
    {
        static void Rodar(string a) { using (var p = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Abrir.Sistema("powercfg.exe"), "/hibernate " + a) { UseShellExecute = false, CreateNoWindow = true })) { p.WaitForExit(15000); if (!p.HasExited || p.ExitCode != 0) throw new InvalidOperationException("o Windows não aceitou a mudança"); } }
        public static string Tamanho() { try { var f = new FileInfo(Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), "hiberfil.sys")); return f.Exists ? " (" + (f.Length / 1073741824.0).ToString("0.0") + " GB)" : ""; } catch (IOException) { return ""; } catch (UnauthorizedAccessException) { return ""; } }
        public override bool Feito() { using (var k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Power")) return k != null && Convert.ToString(k.GetValue("HibernateEnabled")) == "0"; }
        public override void Aplicar() { Copia.SalvarTexto(Id, "ligada"); Rodar("off"); }
        public override void Desfazer() { Rodar("on"); Copia.Apagar(Id); }
    }

    static class Ajustes
    {
        public static List<Ajuste> Todos()
        {
            var cu = Registry.CurrentUser; var lm = Registry.LocalMachine; var dw = RegistryValueKind.DWord; var sz = RegistryValueKind.String;
            const string Cdm = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
            var l = new List<Ajuste> {
                new Ajuste { Id = "ModoJogo", Titulo = "Modo de Jogo do Windows", Texto = "Dá prioridade ao jogo e segura tarefas do Windows enquanto você joga.",
                    Valores = { new ValorReg(cu, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, dw) } },
                new Ajuste { Id = "Gravacao", Titulo = "Desligar a gravação em segundo plano", Texto = "O Windows deixa de gravar o jogo sozinho. Você perde os clipes da Xbox Game Bar; o app da NVIDIA e o OBS continuam funcionando.",
                    Valores = { new ValorReg(cu, @"System\GameConfigStore", "GameDVR_Enabled", 0, dw), new ValorReg(cu, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, dw) } },
                new Ajuste { Id = "Hags", Reinicia = true, Titulo = "Agendamento da GPU por hardware", Texto = "Alivia um pouco o processador e é exigido pela geração de quadros do DLSS. Precisa reiniciar o PC.",
                    Valores = { new ValorReg(lm, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, dw) } },
                new AjusteJanela { Id = "Janela", Titulo = "Otimizar jogos em janela", Texto = "Reduz o atraso em jogos DirectX 10 e 11 no modo janela ou janela sem borda.",
                    Valores = { new ValorReg(cu, @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings", "", sz) } },
                new AjusteMouse { Id = "Mouse", Titulo = "Desligar a aceleração do mouse", Texto = "A mira passa a responder só à distância do movimento, melhor para competitivo. Não muda o FPS.",
                    Valores = { new ValorReg(cu, @"Control Panel\Mouse", "MouseSpeed", "0", sz), new ValorReg(cu, @"Control Panel\Mouse", "MouseThreshold1", "0", sz), new ValorReg(cu, @"Control Panel\Mouse", "MouseThreshold2", "0", sz) } },
                new Ajuste { Id = "Aderencia", Titulo = "Desligar o atalho das teclas de aderência", Texto = "Apertar Shift várias vezes não minimiza mais o jogo. Quem precisa do recurso continua podendo ligar nas Configurações.",
                    Valores = { new ValorReg(cu, @"Control Panel\Accessibility\StickyKeys", "Flags", "506", sz) } },
                new Ajuste { Id = "Entrega", Titulo = "Não enviar atualizações para outros PCs", Texto = "O Windows deixa de usar sua internet para distribuir atualizações. As suas continuam chegando normalmente.",
                    Valores = { new ValorReg(lm, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, dw) } },
                new Ajuste { Id = "Sugestoes", Titulo = "Desligar sugestões e apps instalados sozinhos", Texto = "O Windows para de instalar apps patrocinados e de mostrar dicas.",
                    Valores = { new ValorReg(cu, Cdm, "SilentInstalledAppsEnabled", 0, dw), new ValorReg(cu, Cdm, "SoftLandingEnabled", 0, dw), new ValorReg(cu, Cdm, "SubscribedContent-338389Enabled", 0, dw), new ValorReg(cu, Cdm, "SubscribedContent-338388Enabled", 0, dw) } },
                new Ajuste { Id = "Edge", Titulo = "Impedir o Edge de ficar aberto escondido", Texto = "Libera um pouco de memória. O Edge continua funcionando, mas mostra o aviso \"gerenciado pela organização\".", Recomendado = false,
                    Valores = { new ValorReg(lm, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, dw), new ValorReg(lm, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, dw) } },
                new Ajuste { Id = "Widgets", Titulo = "Desligar os widgets da barra de tarefas", Texto = "O painel de notícias e clima deixa de rodar em segundo plano. Precisa reiniciar o PC.", Recomendado = false, Reinicia = true,
                    Valores = { new ValorReg(lm, @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0, dw) } },
                new Ajuste { Id = "Animacoes", Titulo = "Reduzir animações das janelas", Texto = "O Windows parece mais rápido em PCs simples. Não muda o FPS. Vale depois de sair e entrar na conta.", Recomendado = false,
                    Valores = { new ValorReg(cu, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", sz), new ValorReg(cu, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0, dw) } },
                new Ajuste { Id = "BotaoXbox", Titulo = "Botão Xbox do controle não abre a Game Bar", Texto = "Evita abrir a barra sem querer durante a partida.", Recomendado = false,
                    Valores = { new ValorReg(cu, @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0, dw) } },
                new AjusteHiber { Id = "Hibernacao", Titulo = "Desligar a hibernação", Recomendado = false, Texto = "Libera espaço no disco do Windows" + AjusteHiber.Tamanho() + ". O PC perde a inicialização rápida. Não use em notebook." },
                new Ajuste { Id = "Transparencia", Recomendado = false, Titulo = "Desligar a transparência do Windows", Texto = "Economiza um pouco da placa de vídeo na área de trabalho. O ganho em jogo é mínimo.",
                    Valores = { new ValorReg(cu, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0, dw) } },
                new AjusteEnergia { Id = "Energia", Titulo = "Plano de energia Alto desempenho", Texto = "Plano ativo agora: " + AjusteEnergia.Nome(AjusteEnergia.Ativo()) + ". O plano oficial evita que o processador desacelere, com maior consumo." }
            };
            foreach (var a in l) a.Marcado = a.Recomendado && !a.Feito();
            return l;
        }
    }

    // Usa o mesmo registro do Gerenciador de Tarefas; nada é apagado.
    class ItemInicio
    {
        public string Nome { get; set; }
        public string Comando { get; set; }
        public RegistryKey Raiz; public string Aprovado;
        public bool Protegido;
        public bool Ligado
        {
            get { using (var k = Raiz.OpenSubKey(Aprovado)) { var b = k == null ? null : k.GetValue(Nome) as byte[]; return b == null || b.Length == 0 || (b[0] & 1) == 0; } }
        }
        public bool PodeMudar { get { return !Protegido; } }
        public void Definir(bool ligar)
        {
            var b = new byte[12]; b[0] = (byte)(ligar ? 2 : 3);
            if (!ligar) BitConverter.GetBytes(DateTime.Now.ToFileTime()).CopyTo(b, 4);
            using (var k = Raiz.CreateSubKey(Aprovado)) k.SetValue(Nome, b, RegistryValueKind.Binary);
        }

        const string Ap = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
        public static List<ItemInicio> Listar()
        {
            var l = new List<ItemInicio>();
            DoRegistro(l, Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", "Run");
            DoRegistro(l, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", "Run");
            DoRegistro(l, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", "Run32");
            DaPasta(l, Registry.CurrentUser, Environment.SpecialFolder.Startup);
            DaPasta(l, Registry.LocalMachine, Environment.SpecialFolder.CommonStartup);
            foreach (var i in l)
            {
                string t = (i.Nome + " " + i.Comando).ToLowerInvariant();
                i.Protegido = t.Contains("vanguard") || t.Contains("rtkaud") || t.Contains("securityhealth");
                if (i.Protegido) i.Comando = "Mantido ligado por segurança (anti-cheat, áudio ou proteção). " + i.Comando;
            }
            return l.OrderByDescending(i => i.Ligado).ThenBy(i => i.Nome).ToList();
        }
        static void DoRegistro(List<ItemInicio> l, RegistryKey r, string chave, string ap)
        {
            using (var k = r.OpenSubKey(chave))
                if (k != null) foreach (var n in k.GetValueNames()) if (n != "") l.Add(new ItemInicio { Nome = n, Comando = Convert.ToString(k.GetValue(n)), Raiz = r, Aprovado = Ap + ap });
        }
        static void DaPasta(List<ItemInicio> l, RegistryKey r, Environment.SpecialFolder p)
        {
            string dir = Environment.GetFolderPath(p);
            if (!Directory.Exists(dir)) return;
            foreach (var f in Directory.GetFiles(dir))
                if (!f.EndsWith("desktop.ini", StringComparison.OrdinalIgnoreCase)) l.Add(new ItemInicio { Nome = Path.GetFileName(f), Comando = f, Raiz = r, Aprovado = Ap + "StartupFolder" });
        }
    }
}
