using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Web.Script.Serialization;

namespace PCTurbo
{
    // Procura versões novas nos Releases do GitHub. Só baixa quando a pessoa clica em Atualizar.
    class Atualizacao
    {
        const string Repositorio = "Tiosamx1/PCturbo", Arquivo = "PCTurbo.exe";
        public Version Versao; public string Notas = "", Endereco, Resumo; public long Bytes;

        public static Version Atual { get { return Assembly.GetExecutingAssembly().GetName().Version; } }
        public static string Curta(Version v) { return v.Build > 0 ? v.ToString(3) : v.ToString(2); }
        static string Exe { get { return Assembly.GetExecutingAssembly().Location; } }

        static string Api { get {
#if TESTE
            string t = Environment.GetEnvironmentVariable("PCTURBO_API"); if (t != null) return t;
#endif
            return "https://api.github.com/repos/" + Repositorio + "/releases/latest"; } }
        // O arquivo só é aceito se vier do próprio repositório.
        static bool Confiavel(string u)
        {
#if TESTE
            if (Environment.GetEnvironmentVariable("PCTURBO_API") != null) return u.StartsWith("http://127.0.0.1:");
#endif
            return u.StartsWith("https://github.com/" + Repositorio + "/releases/download/", StringComparison.OrdinalIgnoreCase);
        }
        static HttpWebRequest Pedir(string u) { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var r = (HttpWebRequest)WebRequest.Create(u); r.UserAgent = "PCTurbo"; r.Timeout = 15000; r.ReadWriteTimeout = 30000; return r; }

        // Devolve null quando não há nada mais novo.
        public static Atualizacao Procurar()
        {
            // O arquivo versao.json acompanha cada versão e não tem limite de consultas. A API do GitHub aceita só 60 por hora por internet, então fica de reserva.
#if TESTE
            if (Environment.GetEnvironmentVariable("PCTURBO_API") != null) return Ler(Texto(Api));
#endif
            string t; try { t = Texto("https://github.com/" + Repositorio + "/releases/latest/download/versao.json"); } catch (WebException) { t = Texto(Api); }
            return Ler(t);
        }
        static string Texto(string u)
        {
            using (var r = Pedir(u).GetResponse()) using (var s = new StreamReader(r.GetResponseStream())) return s.ReadToEnd();
        }
        public static Atualizacao Ler(string json)
        {
            var d = new JavaScriptSerializer { MaxJsonLength = 20000000 }.Deserialize<Dictionary<string, object>>(json); Func<IDictionary<string, object>, string, string> v = (x, k) => x.ContainsKey(k) ? Convert.ToString(x[k]) : "";
            Version nova; if (!Version.TryParse(v(d, "tag_name").TrimStart('v', 'V'), out nova)) return null;
            nova = new Version(nova.Major, nova.Minor, Math.Max(0, nova.Build), 0); if (nova <= Atual || !d.ContainsKey("assets")) return null;
            foreach (Dictionary<string, object> a in (IEnumerable)d["assets"])
            {
                if (!v(a, "name").Equals(Arquivo, StringComparison.OrdinalIgnoreCase)) continue; string u = v(a, "browser_download_url"), h = v(a, "digest"); long n; long.TryParse(v(a, "size"), out n);
                if (Confiavel(u) && h.StartsWith("sha256:")) return new Atualizacao { Versao = nova, Notas = v(d, "body").Trim(), Endereco = u, Resumo = h.Substring(7), Bytes = n };
            }
            return null;
        }

        // Baixa ao lado do app e confere tudo antes de mexer na versão instalada.
        public string Baixar(Action<int> andamento)
        {
            string novo = Exe + ".novo"; long lidos = 0; bool ok = false;
            try
            {
                using (var r = Pedir(Endereco).GetResponse()) using (var e = r.GetResponseStream()) using (var s = File.Create(novo))
                {
                    var b = new byte[81920]; int n; while ((n = e.Read(b, 0, b.Length)) > 0) { s.Write(b, 0, n); lidos += n; if (lidos > 200L << 20) throw new InvalidDataException("arquivo grande demais"); if (Bytes > 0) andamento((int)Math.Min(100, lidos * 100 / Bytes)); }
                }
                string h; using (var c = SHA256.Create()) using (var s = File.OpenRead(novo)) h = BitConverter.ToString(c.ComputeHash(s)).Replace("-", "");
                if (!h.Equals(Resumo, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("o arquivo chegou incompleto ou alterado");
                var nome = AssemblyName.GetAssemblyName(novo); if (new Version(nome.Version.Major, nome.Version.Minor, nome.Version.Build, 0) != Versao) throw new InvalidDataException("o arquivo não é da versão anunciada");
                ok = true; return novo;
            }
            finally { if (!ok) try { File.Delete(novo); } catch (IOException) { } }
        }

        // O Windows deixa renomear um programa aberto. Se algo falhar, a versão anterior volta para o lugar.
        public static void Trocar(string novo, string argumentos)
        {
            string exe = Exe, antigo = exe + ".antigo"; if (File.Exists(antigo)) File.Delete(antigo);
            File.Move(exe, antigo);
            try { File.Move(novo, exe); using (Process.Start(new ProcessStartInfo(exe, argumentos) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) })) { } }
            catch { if (File.Exists(exe)) File.Delete(exe); File.Move(antigo, exe); throw; }
        }
        public static void ApagarAntigo()
        {
            string a = Exe + ".antigo"; for (int i = 0; i < 20 && File.Exists(a); i++) { try { File.Delete(a); } catch (IOException) { Thread.Sleep(500); } catch (UnauthorizedAccessException) { Thread.Sleep(500); } }
        }
    }
}
