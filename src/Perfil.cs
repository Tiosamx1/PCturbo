using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PCTurbo
{
    // Guarda só o que o Windows não consegue informar (cooler, fans, fonte, cabos, gabinete)
    // e a última lista de peças lida, para perceber trocas.
    class Perfil
    {
        readonly Dictionary<string, string> d = new Dictionary<string, string>();
        readonly string arquivo;
        public Perfil(string arq)
        {
            arquivo = arq ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCTurbo", "perfil.txt");
            Recarregar();
        }
        public void Recarregar()
        {
            d.Clear();
            try
            {
                if (File.Exists(arquivo))
                    foreach (var l in File.ReadAllLines(arquivo, Encoding.UTF8))
                    { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        public void Salvar()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(arquivo)));
            File.WriteAllLines(arquivo, d.OrderBy(x => x.Key).Select(x => x.Key + "=" + x.Value), new UTF8Encoding(false));
        }
        public string this[string k]
        {
            get { string v; return d.TryGetValue(k, out v) ? v : ""; }
            set { v2(k, value); }
        }
        void v2(string k, string v) { d[k] = (v ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); }
        public int Num(string k, int max) { int n; return int.TryParse(this[k], out n) ? Math.Max(0, Math.Min(max, n)) : 0; }

        // Fotos que vestem o PC em 3D. A foto deixa de valer quando a peça lida pelo Windows muda.
        public Dictionary<string, string> Atual = new Dictionary<string, string>();
        public string PastaFotos { get { return Path.Combine(Path.GetDirectoryName(Path.GetFullPath(arquivo)), Path.GetFileNameWithoutExtension(arquivo) + "-pecas"); } }
        public string Foto(string face)
        {
            string a = this["foto." + face], para = this["foto." + face + ".para"], agora; if (a == "" || a != Path.GetFileName(a)) return null;
            if (para != "" && Atual.TryGetValue(face, out agora) && agora.Trim() != para) return null; a = Path.Combine(PastaFotos, a); return File.Exists(a) ? a : null;
        }
        // Apaga só fotos que o próprio app gravou e que nenhuma peça usa mais.
        public void LimparFotos()
        {
            try { if (!Directory.Exists(PastaFotos)) return; var uso = new HashSet<string>(d.Where(x => x.Key.StartsWith("foto.")).Select(x => x.Value)); foreach (var f in Directory.GetFiles(PastaFotos, "*.png")) if (System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"^[a-z0-9]+\.[a-z]+-[0-9a-f]{8}\.png$") && !uso.Contains(Path.GetFileName(f))) File.Delete(f); }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
        }

        public bool Completo { get { return this["completo"] == "1"; } set { this["completo"] = value ? "1" : "0"; } }
        public int FansFrente { get { return Num("fans.frente", 3); } }
        public int FansTopo { get { return Num("fans.topo", 3); } }
        public int FansTras { get { return Num("fans.tras", 1); } }
        public int FansBaixo { get { return Num("fans.baixo", 3); } }
        public int Fans { get { return FansFrente + FansTopo + FansTras + FansBaixo; } }
        public bool FansRgb { get { return this["fans.rgb"] != "nao"; } }
        public string Cooler { get { return this["cooler"]; } }
        public int Radiador { get { return Cooler == "wc120" ? 1 : Cooler == "wc240" ? 2 : Cooler == "wc360" ? 3 : 0; } }
        public int FonteW { get { return Num("fonte.w", 2000); } }
        public string Cabos { get { return this["cabos"]; } }
        public int CabosQtd { get { return Cabos == "sleeve" || Cabos == "rgb" ? Math.Max(1, Num("cabos.qtd", 4)) : 0; } }
        public bool GabineteBranco { get { return this["gab.cor"] == "branco"; } }
        public string Luz { get { return this["luz"] == "" ? "arco" : this["luz"]; } }

        public string TextoCooler
        {
            get
            {
                string t = Cooler == "padrao" ? "Cooler padrão (veio com o processador)" : Cooler == "torre" ? "Cooler a ar em torre" :
                    Radiador > 0 ? "Water cooler de " + Radiador * 120 + " mm" : "Não informado";
                return t + (this["cooler.marca"] != "" ? " · " + this["cooler.marca"] : "");
            }
        }
        public string TextoFans
        {
            get
            {
                if (Fans == 0) return "Nenhuma";
                var p = new List<string>();
                if (FansFrente > 0) p.Add(FansFrente + (this["gab.tipo"] == "aquario" ? " na lateral" : " na frente")); if (FansTopo > 0) p.Add(FansTopo + " no topo");
                if (FansTras > 0) p.Add(FansTras + " atrás"); if (FansBaixo > 0) p.Add(FansBaixo + " embaixo");
                return Fans + " (" + string.Join(", ", p) + ")" + (FansRgb ? ", RGB" : "") + (this["fans.marca"] != "" ? " · " + this["fans.marca"] : "");
            }
        }
        public string TextoFonte { get { return FonteW == 0 && this["fonte.marca"] == "" ? "Não informada" : (this["fonte.marca"] + (FonteW > 0 ? " " + FonteW + " W" : "")).Trim(); } }
        public string TextoCabos { get { return CabosQtd == 0 ? "Cabos comuns" : CabosQtd + (Cabos == "rgb" ? " com capa RGB" : " com capa (sleeve)"); } }
        public string TextoControladora { get { return this["ctrl"] != "sim" ? "Não tem" : this["ctrl.marca"] == "" ? "Tem" : this["ctrl.marca"]; } }
        public string TextoGabinete { get { return ((this["gab.marca"] == "" ? "Gabinete" : this["gab.marca"]) + (GabineteBranco ? " branco" : " preto")); } }

        // Compara as peças lidas agora com as da última vez.
        public List<string> Mudancas(Dictionary<string, string> agora)
        {
            var l = new List<string>();
            foreach (var k in agora)
            {
                string a = this["lido." + k.Key];
                if (a != "" && a != k.Value) l.Add(k.Key + ": " + a + "  →  " + k.Value);
            }
            return l;
        }
        public void Lembrar(Dictionary<string, string> agora) { foreach (var k in agora) this["lido." + k.Key] = k.Value; }
    }
}
