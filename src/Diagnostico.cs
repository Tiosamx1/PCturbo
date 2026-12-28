using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Management;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace PCTurbo
{
    class Disco { public string Nome, Tipo, Barramento, Letras = "", Extra = ""; public double GB; public int Saude, Numero; public bool Sistema; }
    class Problema
    {
        public int Peso { get; set; }   // 20 crítico, 8 atenção, 2 dica, 0 informação
        public string Titulo { get; set; }
        public string Texto { get; set; }
        public string Nivel { get { return Peso >= 20 ? "CRÍTICO" : Peso >= 8 ? "ATENÇÃO" : Peso > 0 ? "DICA" : "INFORMAÇÃO"; } }
        public string Cor { get { return Peso >= 20 ? "#F0716A" : Peso >= 8 ? "#E9B44C" : Peso > 0 ? "#7FB4E6" : "#8B95A1"; } }
    }
    class Sugestao
    {
        public string Filtro, CustoBase; // qual peça mostrar com o preço de hoje
        public string Ordem { get; set; }
        public string Titulo { get; set; }
        public string Custo { get; set; }
        public string Texto { get; set; }
    }
    class Linha { public string Nome { get; set; } public string Valor { get; set; } }

    class Pente { public string Slot, Marca, Modelo; public int GB; }

    class Diagnostico
    {
        public Perfil P;
        public bool Notebook;
        public double VramGB;
        public string GpuMarca = "", PlacaMarca = "";
        public List<Pente> Pentes = new List<Pente>();
        public List<string> Monitores = new List<string>();
        public string CpuCurto { get { return Regex.Replace(Regex.Replace(Cpu, @"\((R|TM)\)|CPU|Processor|\d+th Gen|@.*|with Radeon.*|\d+-Core", "", RegexOptions.IgnoreCase), @"\s+", " ").Trim(); } }
        public string GpuCurta { get { return Regex.Replace(Gpu, @"NVIDIA |GeForce |AMD |Radeon |Intel\(R\) |\(TM\)| Graphics", "").Trim(); } }
        public string RamMarcas { get { return string.Join(" + ", Pentes.Select(x => x.Marca).Where(x => x != "").Distinct()); } }
        public int Conta(string barramento, string tipo) { return Discos.Count(k => k.Barramento != "USB" && (barramento == null || k.Barramento == barramento) && (tipo == null || k.Tipo == tipo)); }
        public int Nvmes { get { return Conta("NVMe", null); } }
        public int Hds { get { return Conta(null, "HD"); } }
        public int Ssds { get { return Discos.Count(k => k.Tipo == "SSD" && k.Barramento == "SATA"); } }

        // Peças que o programa acompanha para perceber trocas. Discos USB ficam de fora.
        public Dictionary<string, string> Assinatura()
        {
            return new Dictionary<string, string> {
                { "Processador", CpuCurto }, { "Placa de vídeo", Gpu }, { "Placa-mãe", Placa },
                { "Memória RAM", RamGB.ToString("0") + " GB: " + string.Join(", ", Pentes.Select(x => (x.Marca + " " + x.Modelo).Trim() + " " + x.GB + " GB").OrderBy(x => x)) },
                { "Discos", string.Join(", ", Discos.Where(k => k.Barramento != "USB").Select(k => k.Nome).OrderBy(x => x)) } };
        }

        static string MarcaRam(string fab, string pn)
        {
            string f = fab.ToUpperInvariant(), m = pn.ToUpperInvariant();
            string[,] porModelo = { { "KF", "Kingston Fury" }, { "HX", "HyperX" }, { "KVR", "Kingston" }, { "CM", "Corsair" }, { "F4-", "G.Skill" }, { "F5-", "G.Skill" }, { "BL", "Crucial Ballistix" },
                { "CT", "Crucial" }, { "CP", "Crucial" }, { "AX", "XPG" }, { "AD", "ADATA" }, { "TEAM", "TeamGroup" }, { "PV", "Patriot Viper" }, { "PSD", "Patriot" }, { "M378", "Samsung" }, { "M471", "Samsung" }, { "M425", "Samsung" }, { "HMA", "SK Hynix" }, { "HMC", "SK Hynix" }, { "RM-", "Rise Mode" }, { "JHD", "Juhor" } };
            for (int i = 0; i < porModelo.GetLength(0); i++) if (m.StartsWith(porModelo[i, 0])) return porModelo[i, 1];
            // Alguns pentes trazem só um código no lugar do fabricante; nesse caso o programa pergunta.
            if (f == "" || f.Contains("UNKNOWN") || f.Contains("UNDEFINED") || Regex.IsMatch(f, "^(0X)?[0-9A-F]{4,}$")) return "";
            return fab.Length > 3 ? char.ToUpper(fab[0]) + fab.Substring(1).ToLowerInvariant() : fab;
        }

        static string MarcaPlacaVideo(string pnp)
        {
            var m = Regex.Match(pnp, "SUBSYS_[0-9A-F]{4}([0-9A-F]{4})", RegexOptions.IgnoreCase);
            if (!m.Success) return "";
            switch (m.Groups[1].Value.ToUpperInvariant())
            {
                case "1043": return "ASUS"; case "1462": return "MSI"; case "1458": return "Gigabyte"; case "3842": return "EVGA"; case "196E": return "PNY"; case "19DA": return "Zotac";
                case "1569": return "Palit"; case "10B0": return "Gainward"; case "1B4C": return "Galax"; case "7377": return "Colorful"; case "1DA2": case "174B": return "Sapphire";
                case "148C": return "PowerColor"; case "1682": return "XFX"; case "1849": return "ASRock"; case "10DE": return "NVIDIA"; case "1002": return "AMD"; case "8086": return "Intel";
                case "1028": return "Dell"; case "103C": return "HP"; case "17AA": return "Lenovo"; case "1025": return "Acer";
                default: return "";
            }
        }

        static double VramDoRegistro(string nome)
        {
            try
            {
                using (var c = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                    if (c != null) foreach (var n in c.GetSubKeyNames().Where(x => x.Length == 4))
                        using (var k = c.OpenSubKey(n))
                        {
                            if (k == null || (k.GetValue("DriverDesc") as string) != nome) continue;
                            var v = k.GetValue("HardwareInformation.qwMemorySize");
                            if (v is long) return (long)v / 1073741824.0;
                            var b = v as byte[]; if (b != null && b.Length >= 8) return BitConverter.ToInt64(b, 0) / 1073741824.0;
                        }
            }
            catch (System.Security.SecurityException) { }
            catch (UnauthorizedAccessException) { }
            return 0;
        }

        public string Cpu = "", Soquete = "", Gpu = "", Placa = "", Bios = "", Windows = "", DriverGpu = "";
        public int Nucleos, Threads, Hz, HzMax, LarguraTela, AlturaTela, RamMhz, RamNominal, RamModulos;
        public double RamGB;
        public bool RamMista;
        public DateTime? DataDriver;
        public List<Disco> Discos = new List<Disco>();
        public List<Linha> Linhas = new List<Linha>();
        public List<Problema> Problemas = new List<Problema>();
        public List<Sugestao> Upgrades = new List<Sugestao>();
        public int Nota = 100;
        public LeituraGpu Nv;
        public int Quedas, TelasAzuis, Whea;
        public bool Instavel { get { return Quedas >= 3 || Whea > 0; } }

        static IEnumerable<ManagementObject> Q(string consulta, string ns = @"root\cimv2")
        {
            var lista = new List<ManagementObject>();
            try { using (var s = new ManagementObjectSearcher(ns, consulta)) foreach (ManagementObject o in s.Get()) lista.Add(o); }
            catch (ManagementException) { }
            catch (UnauthorizedAccessException) { }
            return lista;
        }
        static string T(ManagementBaseObject o, string p) { var v = o[p]; return v == null ? "" : v.ToString().Trim(); }
        static double N(ManagementBaseObject o, string p) { var v = o[p]; return v == null ? 0 : Convert.ToDouble(v); }
        void Add(int peso, string titulo, string texto) { Problemas.Add(new Problema { Peso = peso, Titulo = titulo, Texto = texto }); }
        void L(string n, string v) { Linhas.Add(new Linha { Nome = n, Valor = v }); }

        public static Diagnostico Executar(double? tempCpu, Perfil p)
        {
            var d = new Diagnostico(); d.P = p;
            d.LerPecas(); d.LerDiscos();
#if TESTE
            d.Simular(Environment.GetEnvironmentVariable("PCTURBO_SIMULAR"));
#endif
            d.MontarLinhas();
            d.LerEventos(); d.Avaliar(tempCpu); d.LerDispositivos(); d.LerJogos();
            d.Problemas = d.Problemas.OrderByDescending(x => x.Peso).ToList();
            d.Nota = Math.Max(0, 100 - d.Problemas.Sum(x => x.Peso));
            d.AvaliarUpgrades();
            return d;
        }

        void LerPecas()
        {
            foreach (var o in Q("SELECT * FROM Win32_Processor"))
            { Cpu = T(o, "Name"); Soquete = T(o, "SocketDesignation"); Nucleos = (int)N(o, "NumberOfCores"); Threads = (int)N(o, "NumberOfLogicalProcessors"); }
            foreach (var o in Q("SELECT ChassisTypes FROM Win32_SystemEnclosure"))
            { var c = o["ChassisTypes"] as ushort[]; Notebook = c != null && c.Any(x => x == 8 || x == 9 || x == 10 || x == 14 || x == 30 || x == 31 || x == 32); }
            double melhor = -1;
            foreach (var o in Q("SELECT * FROM Win32_VideoController"))
            {
                if (N(o, "CurrentRefreshRate") > Hz)
                {
                    Hz = (int)N(o, "CurrentRefreshRate"); HzMax = (int)N(o, "MaxRefreshRate");
                    LarguraTela = (int)N(o, "CurrentHorizontalResolution"); AlturaTela = (int)N(o, "CurrentVerticalResolution");
                }
                // Ignora placas virtuais (acesso remoto etc.) e fica com a que tem mais memória própria.
                if (!T(o, "PNPDeviceID").StartsWith("PCI", StringComparison.OrdinalIgnoreCase)) continue;
                double v = VramDoRegistro(T(o, "Name"));
                if (v <= melhor) continue;
                melhor = v; VramGB = v; Gpu = T(o, "Name"); DriverGpu = T(o, "DriverVersion"); GpuMarca = MarcaPlacaVideo(T(o, "PNPDeviceID")); DataDriver = null;
                if (T(o, "DriverDate") != "") DataDriver = ManagementDateTimeConverter.ToDateTime(T(o, "DriverDate"));
            }
            var partes = new HashSet<string>();
            foreach (var o in Q("SELECT * FROM Win32_PhysicalMemory"))
            {
                RamGB += N(o, "Capacity") / 1073741824.0; RamModulos++;
                RamMhz = (int)N(o, "ConfiguredClockSpeed");
                string pn = T(o, "PartNumber"); partes.Add(pn);
                Pentes.Add(new Pente { Slot = T(o, "DeviceLocator"), Modelo = pn, GB = (int)Math.Round(N(o, "Capacity") / 1073741824.0), Marca = MarcaRam(T(o, "Manufacturer"), pn) });
                var m = Regex.Match(pn, "(2400|2666|2933|3000|3200|3600|3733|4000|4800|5200|5600|6000|6400|7200)");
                if (m.Success) { int v = int.Parse(m.Value); RamNominal = RamNominal == 0 ? v : Math.Min(RamNominal, v); }
            }
            foreach (var o in Q("SELECT UserFriendlyName FROM WmiMonitorID", @"root\wmi"))
            {
                var c = o["UserFriendlyName"] as ushort[];
                if (c != null) Monitores.Add(new string(c.TakeWhile(x => x != 0).Select(x => (char)x).ToArray()).Trim());
            }
            RamMista = partes.Count > 1;
            foreach (var o in Q("SELECT * FROM Win32_BaseBoard")) { Placa = T(o, "Product"); PlacaMarca = NomePlaca(T(o, "Manufacturer")); }
            foreach (var o in Q("SELECT * FROM Win32_BIOS"))
                Bios = T(o, "SMBIOSBIOSVersion") + " (" + ManagementDateTimeConverter.ToDateTime(T(o, "ReleaseDate")).ToString("MM/yyyy") + ")";
            foreach (var o in Q("SELECT * FROM Win32_OperatingSystem")) Windows = T(o, "Caption") + ", versão " + T(o, "BuildNumber");
            Nv = Nvidia.Ler();
            if (Nv != null && Gpu.Contains("NVIDIA")) VramGB = Nv.MemTotalGB; else Nv = null;
        }

#if TESTE
        void Simular(string s)
        {
            if (s == "notebook") { Notebook = true; Cpu = "13th Gen Intel(R) Core(TM) i7-13650HX"; Soquete = "U3E1"; Gpu = "NVIDIA GeForce RTX 4060 Laptop GPU"; GpuMarca = "Lenovo"; PlacaMarca = "Lenovo"; Placa = "LNVNB161216"; }
            if (s == "radeon")
            {
                Cpu = "12th Gen Intel(R) Core(TM) i5-12400F"; Soquete = "LGA1700"; Gpu = "AMD Radeon RX 7800 XT"; GpuMarca = "Sapphire"; VramGB = 16; Nv = null; PlacaMarca = "MSI"; Placa = "PRO B660M-A DDR4";
                RamModulos = 2; RamGB = 32; RamMista = false; RamNominal = 0; Pentes = new List<Pente> { new Pente { Slot = "A2", Marca = MarcaRam("04CB", "0x1234"), Modelo = "0x1234", GB = 16 }, new Pente { Slot = "B2", Marca = "", Modelo = "0x1234", GB = 16 } };
                Discos = new List<Disco> { new Disco { Nome = "WD SN770", GB = 1000, Tipo = "SSD", Barramento = "NVMe", Letras = "C:", Sistema = true }, new Disco { Nome = "KINGSTON NV2", GB = 2000, Tipo = "SSD", Barramento = "NVMe", Letras = "D:", Numero = 1 }, new Disco { Nome = "SanDisk Ultra", GB = 64, Tipo = "Disco", Barramento = "USB", Letras = "E:", Numero = 2 } };
            }
        }
#endif
        static string NomePlaca(string f)
        {
            string u = f.ToUpperInvariant();
            return u.StartsWith("ASUS") ? "ASUS" : u.StartsWith("GIGABYTE") ? "Gigabyte" : u.StartsWith("MICRO-STAR") ? "MSI" : u.StartsWith("ASROCK") ? "ASRock" : u.StartsWith("BIOSTAR") ? "Biostar" : f;
        }

        void LerDiscos()
        {
            const string ns = @"root\Microsoft\Windows\Storage";
            var letras = new Dictionary<int, string>();
            foreach (var o in Q("SELECT DiskNumber, DriveLetter FROM MSFT_Partition", ns))
            {
                char c = o["DriveLetter"] == null ? '\0' : Convert.ToChar(o["DriveLetter"]);
                if (!char.IsLetter(c)) continue;
                int n = (int)N(o, "DiskNumber");
                letras[n] = (letras.ContainsKey(n) ? letras[n] + " " : "") + c + ":";
            }
            string sis = Path.GetPathRoot(Environment.SystemDirectory).Substring(0, 2);
            foreach (var o in Q("SELECT * FROM MSFT_PhysicalDisk", ns))
            {
                int num; int.TryParse(T(o, "DeviceId"), out num);
                int tipo = (int)N(o, "MediaType"), bus = (int)N(o, "BusType");
                var k = new Disco
                {
                    Nome = T(o, "FriendlyName"), GB = N(o, "Size") / 1e9, Saude = (int)N(o, "HealthStatus"), Numero = num,
                    Tipo = tipo == 4 ? "SSD" : tipo == 3 ? "HD" : "Disco",
                    Barramento = bus == 17 ? "NVMe" : bus == 11 ? "SATA" : bus == 7 ? "USB" : "outro",
                    Letras = letras.ContainsKey(num) ? letras[num] : ""
                };
                k.Sistema = k.Letras.Contains(sis);
                try
                {
                    foreach (ManagementObject r in o.GetRelated("MSFT_StorageReliabilityCounter"))
                    {
                        if (N(r, "Temperature") > 0) k.Extra += ", " + N(r, "Temperature") + " °C";
                        if (tipo == 4 && r["Wear"] != null) k.Extra += ", desgaste " + N(r, "Wear") + "%";
                        if (N(r, "PowerOnHours") > 0) k.Extra += ", " + N(r, "PowerOnHours").ToString("N0") + " h de uso";
                    }
                }
                catch (ManagementException) { }
                Discos.Add(k);
            }
            Discos = Discos.OrderBy(x => x.Letras).ToList();
        }

        void MontarLinhas()
        {
            L("Processador", CpuCurto + " · " + Nucleos + " núcleos, " + Threads + " threads");
            L("Placa de vídeo", (GpuMarca + " " + Gpu).Trim() + (VramGB >= 1 ? " · " + VramGB.ToString("0") + " GB" : ""));
            L("Driver de vídeo", DriverGpu + (DataDriver.HasValue ? " · " + DataDriver.Value.ToString("dd/MM/yyyy") : ""));
            if (Nv != null) L("Conexão da placa de vídeo", "PCIe até " + Nv.PcieMax + ".0, x" + Nv.LarguraAtual);
            L("Memória RAM", RamGB.ToString("0") + " GB em " + RamModulos + " pentes, " + RamMhz + " MHz");
            foreach (var x in Pentes) L("Pente " + x.Slot, (x.Marca + " " + x.Modelo).Trim() + " · " + x.GB + " GB");
            L("Placa-mãe", PlacaMarca + " " + Placa + " · BIOS " + Bios);
            L("Monitor principal", LarguraTela + " × " + AlturaTela + " a " + Hz + " Hz");
            if (Monitores.Count > 0) L("Monitores ligados", string.Join(", ", Monitores.Select(x => x == "" ? "sem nome" : x)));
            L("Windows", Windows);
            if (P != null && P.Completo && !Notebook)
            {
                L("Cooler", P.TextoCooler); L("Fans", P.TextoFans); L("Fonte", P.TextoFonte);
                L("Cabos", P.TextoCabos); L("Controladora RGB", P.TextoControladora); L("Gabinete", P.TextoGabinete);
            }
            foreach (var k in Discos)
                L("Disco " + (k.Letras == "" ? "sem letra" : k.Letras), k.Nome + " · " + k.Tipo + " " + k.Barramento + ", " + k.GB.ToString("0") + " GB, " +
                    (k.Saude == 0 ? "saudável" : k.Saude == 1 ? "com aviso" : k.Saude == 2 ? "com defeito" : "saúde desconhecida") + k.Extra);
        }

        void Avaliar(double? tc)
        {
            foreach (var k in Discos)
                if (k.Saude == 1 || k.Saude == 2) Add(20, "Disco " + k.Letras + " com problema de saúde", "O Windows avisa que o " + k.Nome + " pode falhar. Copie seus arquivos importantes para outro disco agora.");
            foreach (var v in DriveInfo.GetDrives())
            {
                if (v.DriveType != DriveType.Fixed || !v.IsReady) continue;
                double livre = 100.0 * v.TotalFreeSpace / v.TotalSize;
                if (livre < 10) Add(8, "Disco " + v.Name + " quase cheio", "Restam " + (v.TotalFreeSpace / 1e9).ToString("0") + " GB. SSD cheio fica mais lento, e o Windows precisa de espaço para atualizar.");
            }
            var sis = Discos.FirstOrDefault(k => k.Sistema);
            if (sis != null && sis.Tipo == "HD") Add(20, "Windows instalado em HD", "Este é o maior motivo de lentidão geral. Passe o Windows para um SSD.");
            else if (sis != null && sis.Barramento == "SATA" && Discos.Any(k => k.Barramento == "NVMe"))
                Add(2, "O Windows está no SSD mais lento", "Ele está no " + sis.Nome + " (SATA), e você tem um NVMe. Isso afeta a abertura de programas, mas quase não muda o FPS.");
            if (RamNominal > RamMhz && RamMhz > 0 && Instavel)
                Add(2, "Não acelere a memória RAM por enquanto", "Seus pentes parecem ser de " + RamNominal + " MHz e rodam a " + RamMhz + " MHz. Resolva primeiro a instabilidade do PC; acelerar a memória agora pode piorar.");
            else if (RamNominal > RamMhz && RamMhz > 0)
                Add(8, "Memória RAM abaixo da velocidade dela", "Seus pentes parecem ser de " + RamNominal + " MHz, mas rodam a " + RamMhz + " MHz. Ative o perfil DOCP/XMP na BIOS." +
                    (RamModulos >= 4 || RamMista ? " Com " + RamModulos + " pentes" + (RamMista ? " de kits diferentes" : "") + ", pode ficar instável; se travar, volte ao valor atual." : ""));
            if (RamMista) Add(2, "Kits de memória misturados", "Funciona, mas dificulta chegar à velocidade máxima. Se houver travamentos, teste com um kit por vez.");
            if (RamModulos == 1) Add(8, "Só um pente de memória", "Com dois pentes iguais (dual channel) o FPS costuma subir bastante, principalmente em Ryzen.");
            if (RamGB < 15) Add(8, "Pouca memória RAM", "Jogos atuais pedem 16 GB ou mais.");
            if (HzMax > Hz + 5) Add(8, "Monitor abaixo da taxa máxima", "Ele está em " + Hz + " Hz e aceita " + HzMax + " Hz. Mude em Configurações > Sistema > Tela > Tela avançada.");
            if (tc.HasValue && tc.Value >= 85) Add(20, "Processador muito quente", "Ele está em " + tc.Value.ToString("0") + " °C. Confira se o cooler gira, limpe a poeira e troque a pasta térmica.");
            if (Nv != null)
            {
                if (Nv.Temp >= 85) Add(20, "Placa de vídeo muito quente", "Ela está em " + Nv.Temp + " °C. Limpe a poeira e melhore a ventilação do gabinete.");
                if (Nv.LarguraMax > 0 && Nv.LarguraAtual < Nv.LarguraMax) Add(8, "Placa de vídeo com menos vias que o normal", "Usa x" + Nv.LarguraAtual + " de x" + Nv.LarguraMax + ". Confira se ela está bem encaixada no primeiro slot.");
                if (Nv.PcieMax == 3 && Nv.LarguraAtual <= 8 && VramGB < 9)
                    Add(2, "Placa de vídeo limitada a PCIe 3.0 x8", "A perda costuma ser pequena, mas cresce quando a memória de vídeo enche. Nos jogos pesados, use texturas no Alto em vez de Ultra.");
            }
            if (P != null && P.Completo && !Notebook)
            {
                int pede = FonteEstimada();
                if (P.FonteW > 0 && pede > P.FonteW) Add(8, "A fonte pode estar no limite", "Pela placa de vídeo e pelo processador, estimo que o ideal seja uma fonte de " + pede + " W ou mais. A sua é de " + P.FonteW + " W.");
                if (P.Fans == 0 && P.Radiador == 0) Add(2, "Gabinete sem fans", "Uma fan na frente e uma atrás já melhoram bastante as temperaturas.");
            }
            if (DataDriver.HasValue && (DateTime.Now - DataDriver.Value).TotalDays > 180) Add(8, "Driver de vídeo antigo", "Tem mais de 6 meses. Atualize pelo aplicativo do fabricante.");
            if (TimeSpan.FromMilliseconds(Tempo.GetTickCount64()).TotalDays > 7) Add(2, "PC ligado há mais de 7 dias", "Reinicie para limpar processos acumulados.");
        }

        static List<EventRecord> Eventos(string xpath)
        {
            var l = new List<EventRecord>();
            try
            {
                using (var r = new EventLogReader(new EventLogQuery("System", PathType.LogName, xpath)))
                    for (var e = r.ReadEvent(); e != null; e = r.ReadEvent()) l.Add(e);
            }
            catch (EventLogException) { }
            catch (UnauthorizedAccessException) { }
            return l;
        }

        string NomeDisco(EventRecord e)
        {
            string txt = "";
            try { txt = e.FormatDescription() ?? ""; } catch (EventLogException) { }
            var m = Regex.Match(txt + " " + e.ToXml(), @"(?:Harddisk|Disco |Disk )(\d+)");
            int n; if (!m.Success || !int.TryParse(m.Groups[1].Value, out n)) return "disco não identificado";
            var k = Discos.FirstOrDefault(x => x.Numero == n);
            return k == null ? "disco " + n : k.Nome + " (" + k.Letras + ")";
        }

        void LerEventos()
        {
            const string t = "TimeCreated[timediff(@SystemTime) <= 2592000000]"; // 30 dias
            var quedas = Eventos("*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and " + t + "]]");
            Quedas = quedas.Count;
            TelasAzuis = quedas.Count(e => { var m = Regex.Match(e.ToXml(), "Name=['\"]BugcheckCode['\"]>(\\d+)<"); return m.Success && m.Groups[1].Value != "0"; });
            Whea = Eventos("*[System[Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3) and " + t + "]]").Count;
            var disco = Eventos("*[System[Provider[@Name='disk'] and (EventID=7 or EventID=51 or EventID=153) and " + t + "]]");
            int video = Eventos("*[System[Provider[@Name='Display'] and EventID=4101 and " + t + "]]").Count;
            if (Whea > 0) Add(8, "Erros de hardware registrados", Whea + " em 30 dias. Costumam vir de memória, overclock ou undervolt instável. Volte a BIOS ao padrão e observe se param.");
            foreach (var g in disco.GroupBy(e => NomeDisco(e)))
            {
                bool grave = g.Any(e => e.Id != 153);
                Add(grave ? 20 : 8, grave ? "Erros de leitura ou gravação em disco" : "Um disco demorou a responder",
                    g.Key + ": " + g.Count() + " registro(s) em 30 dias, o último em " + g.Max(e => e.TimeCreated.Value).ToString("dd/MM") + ". Mantenha cópia dos arquivos importantes" + (grave ? " e teste o disco com o programa do fabricante." : ". Se repetir, confira o encaixe e a saúde do disco."));
            }
            if (video > 0) Add(8, "O driver de vídeo travou e reiniciou", video + " vez(es) em 30 dias. Reinstale o driver e remova overclock da placa de vídeo.");
            if (Quedas > 0)
                Add(Quedas >= 3 ? 20 : 2, "O PC desligou de forma inesperada", Quedas + " vez(es) em 30 dias, a última em " + quedas.Max(e => e.TimeCreated.Value).ToString("dd/MM 'às' HH:mm") + ", " +
                    (TelasAzuis == 0 ? "sem tela azul registrada. Isso aponta para corte de energia ou travamento total: falta de luz, tomada ou filtro de linha, fonte, memória ou superaquecimento. Também acontece ao desligar pelo botão ou pela tomada."
                                     : TelasAzuis + " com tela azul. Teste a memória e revise drivers e overclock."));
            foreach (var e in quedas.Concat(disco)) e.Dispose();
        }

        void LerDispositivos()
        {
            var ruins = Q("SELECT Name, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0")
                .Where(o => N(o, "ConfigManagerErrorCode") != 22 && N(o, "ConfigManagerErrorCode") != 45)
                .Select(o => T(o, "Name") == "" ? "Dispositivo desconhecido" : T(o, "Name")).Distinct().ToList();
            if (ruins.Count > 0) Add(8, "Dispositivos com erro de driver", string.Join(", ", ruins.Take(5)) + ". Veja no Gerenciador de Dispositivos.");
        }

        void LerJogos()
        {
            try
            {
                var steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
                if (steam == null) return;
                string arq = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
                if (!File.Exists(arq)) return;
                foreach (Match m in Regex.Matches(File.ReadAllText(arq), "\"path\"\\s+\"([^\"]+)\""))
                {
                    string p = m.Groups[1].Value.Replace(@"\\", @"\");
                    var k = Discos.FirstOrDefault(x => x.Letras.Contains(p.Substring(0, 2).ToUpper()));
                    string apps = Path.Combine(p, "steamapps");
                    if (k == null || k.Tipo != "HD" || !Directory.Exists(apps)) continue;
                    int n = Directory.GetFiles(apps, "appmanifest_*.acf").Length;
                    if (n > 0) Add(8, "Jogos da Steam instalados em HD", n + " jogo(s) em " + p + ". Mova os que você mais joga para um SSD: reduz carregamentos e travadinhas.");
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        // Estimativa com folga: limite de consumo da placa de vídeo + processador + resto do PC.
        int FonteEstimada()
        {
            if (Nv == null || Nv.LimiteWatts <= 0) return 0;
            bool forte = Regex.IsMatch(Cpu, "i[79]-1[234]|Ryzen 9|Ultra [79]");
            return (int)(Math.Ceiling((Nv.LimiteWatts + (forte ? 220 : 110) + 75) * 1.4 / 50) * 50);
        }

        void AvaliarUpgrades()
        {
            var u = Upgrades;
            string soq = Soquete.ToUpperInvariant().Replace(" ", "");
            bool x3d = Cpu.Contains("X3D"), am4 = soq.Contains("AM4"), am5 = soq.Contains("AM5"), coolerPadrao = P != null && P.Cooler == "padrao";
            string trocaCooler = coolerPadrao ? " Você usa o cooler padrão, então inclua um cooler melhor na conta." : "";
            if (Instavel)
                u.Add(new Sugestao { Titulo = "Primeiro, resolver os desligamentos", Custo = "Antes de comprar peças",
                    Texto = "O Windows registrou " + Quedas + " desligamentos inesperados em 30 dias. Se não foi falta de luz nem você desligando na tomada ou no botão:\n1. Ligue o PC direto na parede, sem filtro de linha, e confira os cabos da fonte.\n2. Veja as temperaturas durante o jogo com a medição do Painel.\n3. Teste a memória (mdsched no menu Iniciar) e depois use só um kit de RAM por alguns dias.\n4. Se continuar, teste com outra fonte. Uma peça nova pode exigir ainda mais dela." });
            if (RamNominal > RamMhz && RamMhz > 0 && !Instavel)
                u.Add(new Sugestao { Titulo = "Ativar o perfil da memória na BIOS", Custo = "Grátis", Texto = "Ligue o PC apertando Del e ative DOCP em " + RamNominal + " MHz. O ganho é pequeno, mas ajuda o processador. Se o PC ficar instável, volte para " + RamMhz + " MHz." });
            if (Notebook)
                u.Add(new Sugestao { Titulo = "Refrigeração do notebook", Custo = "Barato", Texto = "Processador e placa de vídeo de notebook não são trocáveis. Limpeza interna, pasta térmica nova e uma base que levante a traseira ajudam a manter o FPS estável." });
            else if (am4 && !x3d)
                u.Add(new Sugestao { Filtro = "cpu:r5[78]00x3d", Titulo = "Processador: Ryzen 7 5700X3D ou 5800X3D", Custo = "Maior impacto em competitivo",
                    Texto = "Usa o mesmo soquete AM4 e a sua memória DDR4. O cache maior ajuda muito em jogos limitados pelo processador, comum em " + AlturaTela + "p a " + Hz + " Hz" +
                    (Regex.IsMatch(Cpu, @"5500\b|\dG\b") && Regex.IsMatch(Placa, "[BX]5[57]0") ? ", e ainda libera PCIe 4.0 para a placa de vídeo" : "") + ".\nAntes de comprar: confirme o modelo na lista de processadores da sua placa-mãe no site do fabricante e atualize a BIOS. O 5800X3D pede um cooler para 105 W." + trocaCooler + " Compare os preços dos dois, pois rendem quase o mesmo." });
            else if (am5 && !x3d)
                u.Add(new Sugestao { Filtro = "cpu:r[79]800x3d", Titulo = "Processador: Ryzen 7 7800X3D ou 9800X3D", Custo = "Maior impacto em competitivo", Texto = "Usa o mesmo soquete AM5 e a sua memória DDR5. Só vale se a medição durante o jogo apontar o processador como limite." + trocaCooler });
            else if (x3d)
                u.Add(new Sugestao { Titulo = "Processador", Custo = "Não gaste aqui", Texto = "O " + CpuCurto + " já é um dos melhores para jogos no seu soquete." });
            else if (soq.Contains("1700") && Regex.IsMatch(Cpu, "i[35]-"))
                u.Add(new Sugestao { Filtro = "cpu:i14[67]00k", Titulo = "Processador: Core i5-14600K ou i7-14700K", Custo = "Meça antes", Texto = "Servem no seu soquete LGA1700. Atualize a BIOS antes da troca, pois as versões novas corrigem um problema de tensão desses modelos. Eles também esquentam mais." + trocaCooler });
            else
                u.Add(new Sugestao { Titulo = "Processador", Custo = "Meça antes", Texto = "Use a medição durante o jogo, na aba Painel. Se a placa de vídeo ficar abaixo de 85% sem limite de FPS, o processador é o limite. Em plataformas mais antigas, a troca costuma incluir placa-mãe e memória." });
            var sis = Discos.FirstOrDefault(k => k.Sistema);
            if (sis != null && (sis.GB < 250 || sis.Barramento != "NVMe"))
                u.Add(new Sugestao { Filtro = "ssd:ssd1000", Titulo = "SSD NVMe de 1 TB para Windows e jogos", Custo = "Conforto, não FPS",
                    Texto = "Seu Windows está num disco de " + sis.GB.ToString("0") + " GB. Um NVMe maior acelera abertura e carregamentos e acaba com o aperto de espaço. Antes, confira se há um slot M.2 livre na placa-mãe." });
            if (!Notebook && VramGB < 2)
                u.Add(new Sugestao { Filtro = "gpu:.*:(8|1[0-9]|2[0-9])$", Titulo = "Placa de vídeo dedicada", Custo = "Maior impacto em jogos", Texto = "O PC usa o vídeo integrado do processador. Uma placa dedicada de 8 GB ou mais muda completamente o desempenho. Confira a fonte e o espaço no gabinete." });
            else if (!Notebook && VramGB < 9)
                u.Add(new Sugestao { Filtro = "gpu:.*:(1[2-9]|2[0-9]|3[0-9])$", Titulo = "Placa de vídeo com 12 GB ou mais", Custo = "Só depois do processador",
                    Texto = "Os " + VramGB.ToString("0") + " GB da sua placa podem limitar texturas nos jogos de história mais pesados. Em " + AlturaTela + "p costuma dar para contornar baixando texturas ou usando DLSS/FSR. " + (P != null && P.FonteW > 0 ? "Sua fonte é de " + P.FonteW + " W: compare com o que o fabricante da placa nova pede." : "Confira a potência da fonte antes de trocar.") });
            if (coolerPadrao && !Notebook)
                u.Add(new Sugestao { Filtro = "cooler:", Titulo = "Cooler em torre", Custo = "Barato", Texto = "Deixa o PC mais frio e silencioso que o cooler padrão e prepara para um processador melhor." });
            u.Add(new Sugestao { Titulo = "Memória RAM", Custo = RamGB >= 31 ? "Não gaste aqui" : "Vale considerar",
                Texto = RamGB >= 31 ? "Você tem " + RamGB.ToString("0") + " GB, mais do que os jogos usam. Comprar mais não aumenta o FPS." : "Chegar a 32 GB em dois pentes iguais dá folga nos jogos novos." });
            if (Hz >= 144)
                u.Add(new Sugestao { Titulo = "Monitor", Custo = "Não gaste aqui", Texto = "Seu monitor de " + Hz + " Hz já é ótimo para competitivo." });
            for (int i = 0; i < u.Count; i++) u[i].Ordem = (i + 1).ToString();
        }

        public string Texto(double? tc, string motivo)
        {
            var s = new StringBuilder();
            s.AppendLine("RELATÓRIO PC TURBO - " + DateTime.Now.ToString("dd/MM/yyyy HH:mm"));
            s.AppendLine("Nota: " + Nota + "/100");
            s.AppendLine("Temperatura do processador: " + (tc.HasValue ? tc.Value.ToString("0.0") + " °C" : "sem leitura (" + motivo + ")"));
            if (Nv != null) s.AppendLine("Temperatura da placa de vídeo: " + Nv.Temp + " °C");
            s.AppendLine(); s.AppendLine("PEÇAS");
            foreach (var l in Linhas) s.AppendLine("  " + l.Nome + ": " + l.Valor);
            s.AppendLine(); s.AppendLine("PROBLEMAS E DICAS");
            foreach (var p in Problemas) s.AppendLine("  [" + p.Nivel + "] " + p.Titulo + ": " + p.Texto);
            s.AppendLine(); s.AppendLine("UPGRADES");
            foreach (var g in Upgrades) s.AppendLine("  " + g.Ordem + ". " + g.Titulo + " (" + g.Custo + "): " + g.Texto);
            return s.ToString();
        }
    }

    static class Tempo { [System.Runtime.InteropServices.DllImport("kernel32.dll")] public static extern ulong GetTickCount64(); }
}
