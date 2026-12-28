using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;

namespace PCTurbo
{
    // Temperatura do processador pela interface WMI da ASUS (a mesma família usada pelo Armoury Crate).
    // Somente leitura: RSIO (identifica o chip) e RHWM (lê o sensor). Nenhum método de escrita é chamado.
    class SensorAsus : IDisposable
    {
        ManagementObject hw;
        public string Motivo = "";
        public bool Disponivel { get { return hw != null; } }

        public SensorAsus()
        {
            try
            {
                // O registrador usado aqui só vale para processadores AMD.
                if ((Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "").IndexOf("AuthenticAMD", StringComparison.OrdinalIgnoreCase) < 0)
                { Motivo = "este processador não informa"; return; }
                var escopo = new ManagementScope(@"\\.\root\wmi");
                escopo.Connect();
                using (var c = new ManagementClass(escopo, new ManagementPath("ASUSHW"), null))
                    foreach (ManagementObject o in c.GetInstances()) { hw = o; break; }
                if (hw == null) { Motivo = "a placa-mãe não oferece a interface da ASUS"; return; }
                int id = (LerId(0x20) << 8) | LerId(0x21);
                int familia = id & 0xFFF8;
                // Família NCT6796/6798/6799: temperatura AMD (TSI0) no registrador 0x409.
                if (familia != 0xD420 && familia != 0xD428 && familia != 0xD800)
                {
                    Motivo = "chip de sensores não reconhecido (0x" + id.ToString("X4") + ")";
                    hw.Dispose(); hw = null;
                }
            }
            catch (Exception e)
            {
                Motivo = e is ManagementException ? "a placa-mãe não informa" : e.Message.Trim();
                if (hw != null) { hw.Dispose(); hw = null; }
            }
        }

        int LerId(byte indice)
        {
            using (var p = hw.GetMethodParameters("asio_hw_fun19"))
            {
                p["LDN"] = (byte)0x0B; p["Index"] = indice;
                using (var r = hw.InvokeMethod("asio_hw_fun19", p, null)) return Convert.ToInt32(r["Data"]);
            }
        }

        int LerSensor(byte banco, byte indice)
        {
            using (var p = hw.GetMethodParameters("asio_hw_fun21"))
            {
                p["Bank"] = banco; p["Index"] = indice;
                using (var r = hw.InvokeMethod("asio_hw_fun21", p, null)) return Convert.ToInt32(r["Data"]);
            }
        }

        public double? Ler()
        {
            if (hw == null) return null;
            try
            {
                int bruto = (LerSensor(4, 0x09) << 8) | LerSensor(4, 0x0A);
                double t = (bruto >> 5) * 0.125;
                if (t < 5 || t > 120) { Motivo = "valor fora do esperado"; return null; }
                return t;
            }
            catch (Exception e) { Motivo = e.Message.Trim(); return null; }
        }

        public void Dispose() { if (hw != null) { hw.Dispose(); hw = null; } }
    }

    class LeituraGpu
    {
        public int Uso, Temp, PcieAtual, PcieMax, LarguraAtual, LarguraMax;
        public double MemUsadaGB, MemTotalGB, Watts, LimiteWatts;
    }

    static class Nvidia
    {
        [StructLayout(LayoutKind.Sequential)] struct Util { public uint gpu, mem; }
        [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong total, livre, usada; }
        const DllImportSearchPath S = DllImportSearchPath.System32;
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlInit_v2();
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out Util u);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetTemperature(IntPtr d, int tipo, out uint t);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out Mem m);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetCurrPcieLinkGeneration(IntPtr d, out uint v);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetMaxPcieLinkGeneration(IntPtr d, out uint v);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetCurrPcieLinkWidth(IntPtr d, out uint v);
        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetMaxPcieLinkWidth(IntPtr d, out uint v);

        [DllImport("nvml.dll"), DefaultDllImportSearchPaths(S)] static extern int nvmlDeviceGetEnforcedPowerLimit(IntPtr d, out uint mw);
        static IntPtr disp;
        static bool tentou;
        static readonly object trava = new object();

        public static LeituraGpu Ler()
        {
            lock (trava)
            {
                try
                {
                    if (!tentou)
                    {
                        tentou = true;
                        if (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out disp) != 0) disp = IntPtr.Zero;
                    }
                    if (disp == IntPtr.Zero) return null;
                    var l = new LeituraGpu();
                    Util u; Mem m; uint v;
                    if (nvmlDeviceGetUtilizationRates(disp, out u) != 0) return null;
                    l.Uso = (int)u.gpu;
                    if (nvmlDeviceGetTemperature(disp, 0, out v) == 0) l.Temp = (int)v;
                    if (nvmlDeviceGetMemoryInfo(disp, out m) == 0) { l.MemUsadaGB = m.usada / 1073741824.0; l.MemTotalGB = m.total / 1073741824.0; }
                    if (nvmlDeviceGetPowerUsage(disp, out v) == 0) l.Watts = v / 1000.0;
                    if (nvmlDeviceGetEnforcedPowerLimit(disp, out v) == 0) l.LimiteWatts = v / 1000.0;
                    if (nvmlDeviceGetCurrPcieLinkGeneration(disp, out v) == 0) l.PcieAtual = (int)v;
                    if (nvmlDeviceGetMaxPcieLinkGeneration(disp, out v) == 0) l.PcieMax = (int)v;
                    if (nvmlDeviceGetCurrPcieLinkWidth(disp, out v) == 0) l.LarguraAtual = (int)v;
                    if (nvmlDeviceGetMaxPcieLinkWidth(disp, out v) == 0) l.LarguraMax = (int)v;
                    return l;
                }
                catch (DllNotFoundException) { return null; }
                catch (EntryPointNotFoundException) { return null; }
            }
        }
    }

    // Para placas AMD e Intel: uso e memória pelos contadores do Windows. A temperatura não é informada por eles.
    class GpuGenerica
    {
        readonly double total;
        public GpuGenerica(double totalGB) { total = totalGB; }
        public LeituraGpu Ler()
        {
            try
            {
                double uso = 0, mem = 0;
                using (var s = new ManagementObjectSearcher("SELECT UtilizationPercentage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUEngine WHERE Name LIKE '%engtype_3D'"))
                    foreach (ManagementObject o in s.Get()) uso += Convert.ToDouble(o["UtilizationPercentage"]);
                using (var s = new ManagementObjectSearcher("SELECT DedicatedUsage FROM Win32_PerfFormattedData_GPUPerformanceCounters_GPUAdapterMemory"))
                    foreach (ManagementObject o in s.Get()) mem = Math.Max(mem, Convert.ToDouble(o["DedicatedUsage"]) / 1073741824.0);
                return new LeituraGpu { Uso = (int)Math.Min(100, uso), MemUsadaGB = mem, MemTotalGB = Math.Max(total, mem) };
            }
            catch (ManagementException) { return null; }
            catch (COMException) { return null; }
        }
    }

    // Uso total e do núcleo mais ocupado, sem depender do idioma do Windows.
    class UsoCpu
    {
        [StructLayout(LayoutKind.Sequential)] struct Nucleo { public long ocioso, kernel, usuario, dpc, interrup; public uint n; }
        [DllImport("ntdll.dll")] static extern int NtQuerySystemInformation(int classe, [Out] Nucleo[] b, int tam, out int ret);
        Nucleo[] antes;
        public double Total, MaiorNucleo;

        public void Atualizar()
        {
            var agora = new Nucleo[Environment.ProcessorCount];
            int ret;
            if (NtQuerySystemInformation(8, agora, Marshal.SizeOf(typeof(Nucleo)) * agora.Length, out ret) != 0) return;
            if (antes != null)
            {
                double soma = 0, maior = 0;
                for (int i = 0; i < agora.Length; i++)
                {
                    double tempo = (agora[i].kernel - antes[i].kernel) + (agora[i].usuario - antes[i].usuario); // kernel já inclui ocioso
                    double uso = tempo <= 0 ? 0 : 100.0 * (1 - (agora[i].ocioso - antes[i].ocioso) / tempo);
                    uso = Math.Max(0, Math.Min(100, uso));
                    soma += uso; maior = Math.Max(maior, uso);
                }
                Total = soma / agora.Length; MaiorNucleo = maior;
            }
            antes = agora;
        }
    }

    static class Memoria
    {
        [StructLayout(LayoutKind.Sequential)] class Estado
        {
            public uint tam = 64, carga; public ulong total, livre, a, b, c, d, e;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] Estado e);
        public static void Ler(out double usada, out double total)
        {
            var e = new Estado(); GlobalMemoryStatusEx(e);
            total = e.total / 1073741824.0; usada = (e.total - e.livre) / 1073741824.0;
        }
    }

    class Amostra
    {
        public double Cpu, Nucleo, RamUsada, RamTotal;
        public double? CpuTemp;
        public LeituraGpu Gpu;
    }

    // Resume uma sessão de jogo e diz qual peça parece limitar o FPS.
    class Medicao
    {
        readonly List<Amostra> am = new List<Amostra>();
        public int Quantidade { get { return am.Count; } }
        public void Add(Amostra a) { am.Add(a); }

        public string Resumo()
        {
            var jogo = am.FindAll(a => a.Gpu != null && a.Gpu.Uso >= 30);
            if (jogo.Count < 30)
                return "Medição curta demais. Deixe o jogo rodando por pelo menos 2 minutos, de preferência 10, antes de parar.";
            double gpu = 0, nuc = 0, cpu = 0, tc = 0, tg = 0, vram = 0, vramTotal = 0, ram = 0;
            foreach (var a in jogo)
            {
                gpu += a.Gpu.Uso; nuc += a.Nucleo; cpu += a.Cpu;
                if (a.CpuTemp.HasValue) tc = Math.Max(tc, a.CpuTemp.Value);
                tg = Math.Max(tg, a.Gpu.Temp); vram = Math.Max(vram, a.Gpu.MemUsadaGB);
                vramTotal = a.Gpu.MemTotalGB; ram = Math.Max(ram, a.RamUsada);
            }
            gpu /= jogo.Count; nuc /= jogo.Count; cpu /= jogo.Count;
            string v;
            if (gpu >= 93) v = "A PLACA DE VÍDEO é o limite neste jogo. Baixar sombras, resolução ou usar DLSS aumenta o FPS.";
            else if (gpu < 85) v = "A placa de vídeo está sobrando, o que aponta para o PROCESSADOR como limite. Se o jogo estiver com FPS travado (V-Sync ou limite de FPS), essa folga é normal: solte o limite e meça de novo.";
            else v = "Processador e placa de vídeo estão equilibrados neste jogo.";
            if (vramTotal > 0 && vram / vramTotal > 0.93) v += "\nA memória da placa de vídeo quase encheu: baixe a qualidade das texturas para evitar travadinhas.";
            if (tc >= 90) v += "\nO processador passou de 90 °C: confira o cooler e a pasta térmica.";
            if (tg >= 84) v += "\nA placa de vídeo esquentou bastante: melhore a ventilação do gabinete.";
            return v + string.Format("\n\nMédias em jogo: placa de vídeo {0:0}%, processador {1:0}%, núcleo mais ocupado {2:0}%.\nMáximos: processador {3}, placa de vídeo {4}, memória de vídeo {5:0.0} de {6:0.0} GB, RAM {7:0.0} GB.",
                gpu, cpu, nuc, tc > 0 ? tc.ToString("0") + " °C" : "sem leitura", tg > 0 ? tg.ToString("0") + " °C" : "sem leitura", vram, vramTotal, ram);
        }
    }
}
