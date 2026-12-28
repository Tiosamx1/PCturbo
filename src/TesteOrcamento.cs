#if TESTE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PCTurbo
{
    static class TesteOrcamento
    {
        public static void Rodar(string saida)
        {
            var r = new StringBuilder(); Action<string, bool> ok = (n, b) => r.AppendLine((b ? "PASSOU: " : "FALHOU: ") + n);
            Func<string, double, string, Produto> p = (n, v, vend) => { var x = new Produto { Link = n + v, Nome = n, Preco = v, Vendedor = vend }; return Catalogo.Reconhecer(x) ? x : null; };
            ok("lê valores", Orcamento.Valor("1.200") == 1200 && Orcamento.Valor("R$ 1.200,50") == 1200 && Orcamento.Valor("abc") == 0 && Orcamento.Valor("99999999999") == 0);
            ok("reconhece processadores", Catalogo.Cpu("AMD Ryzen 5 5500") == "r5500" && Catalogo.Cpu("Processador Amd Ryzen 7 7800x3d, 4.2") == "r7800x3d" && Catalogo.Cpu("12th Gen Intel(R) Core(TM) i5-12400F") == "i12400" && Catalogo.Cpu("Core I5 14600kf 14 Geração") == "i14600k");
            ok("reconhece placas", Catalogo.Gpu("NVIDIA GeForce RTX 5060") == "rtx5060" && Catalogo.Gpu("Zotac RTX 5060TI 16GB") == "rtx5060ti" && Catalogo.Gpu("AMD Radeon RX 6600 XT") == "rx6600xt" && Catalogo.Gpu("RTX 4070 Ti SUPER") == "rtx4070tisuper" && Catalogo.Gpu("MSI Geforce Rtx5060 8gb") == "rtx5060");
            ok("recusa kit, PC pronto, usado e notebook", p("Processador AMD Ryzen 7 5700X + Water Cooler", 1500, "x") == null && p("PC Gamer Ryzen 5 5500, RX 7600", 5000, "x") == null && p("Placa de Vídeo RTX 3060 12GB usada", 900, "x") == null && p("Memória Notebook DDR4 16GB", 500, "x") == null && p("Notebook Lenovo RTX 3050", 5000, "x") == null);
            ok("16 GB e 8 GB da mesma placa não se misturam", p("Placa de Vídeo MSI RTX 5060 Ti 16GB", 7000, "x").GB == 16 && p("Placa de Vídeo RTX 5060 Ti WINDFORCE OC 8G Gigabyte", 5000, "x").GB == 8);
            var perf = new Perfil(Path.GetTempFileName()); perf["cooler"] = "padrao"; perf["fonte.w"] = "450"; Func<Diagnostico> pc = () => new Diagnostico { Cpu = "AMD Ryzen 5 5500", Gpu = "NVIDIA GeForce RTX 3050", VramGB = 8, RamGB = 16, RamMhz = 3200, P = perf, Discos = { new Disco { Sistema = true, GB = 500, Tipo = "SSD", Barramento = "NVMe" } } };
            var fake = new List<Produto> { p("Processador AMD Ryzen 7 5700X, AM4, Sem Cooler", 1400, "Parceira"), p("Processador AMD Ryzen 7 5700X, AM4", 1450, "KaBuM!"), p("Processador AMD Ryzen 7 5800X3D, AM4", 200.5, "Golpe"), p("Processador AMD Ryzen 7 5800X3D, AM4", 2900, "KaBuM!"), p("Processador AMD Ryzen 7 9800X3D, AM5", 1000, "KaBuM!"), p("Placa de Vídeo RTX 5060 8GB", 4000, "KaBuM!"), p("Fonte X 650W 80 Plus Bronze ATX", 300, "KaBuM!"), p("Air Cooler Y AMD e Intel 120mm", 100, "KaBuM!") };
            var o = new Orcamento(pc()); var a = o.Montar(fake, 1600, 0); var m = a.FirstOrDefault(x => x.Titulo.StartsWith("Melhor"));
            ok("respeita o orçamento", m != null && m.Total <= 1600 && m.Itens[0].Modelo == "r5700x"); ok("prefere a loja quando o preço é parecido", m != null && m.Itens[0].DaLoja); ok("inclui cooler para quem usa o padrão", m != null && m.Itens.Any(x => x.Tipo == "cooler"));
            ok("não sugere peça de outro soquete", !a.SelectMany(x => x.Itens).Any(x => x.Modelo == "r9800x3d")); ok("ignora preço absurdo", !a.SelectMany(x => x.Itens).Any(x => x.Vendedor == "Golpe"));
            var g = o.Montar(fake, 4400, 1).First(); ok("inclui a fonte quando a atual é fraca", g.Itens.Any(x => x.Tipo == "gpu") && g.Itens.Any(x => x.Tipo == "fonte" && x.Watts == 650) && g.Total <= 4400);
            var z = o.Montar(fake, 300, 0); ok("com pouco dinheiro manda guardar", !z.Any(x => x.Titulo.StartsWith("Melhor")) && o.Resumo(z, 300).Contains("guardar"));
            var ig = pc(); ig.Cpu = "AMD Ryzen 3 3200G"; ig.Gpu = "AMD Radeon Vega 8"; ig.VramGB = 1; var oi = new Orcamento(ig); bool soCpu = false; foreach (var din in new[] { 1500.0, 3000, 9000 }) for (int k = 0; k < 3; k++) soCpu |= oi.Montar(fake, din, k).Any(x => x.Itens.Any(i => i.Tipo == "cpu") && !x.Itens.Any(i => i.Tipo == "gpu"));
            ok("sem placa de vídeo, nunca sugere só o processador", !soCpu);
            var fk2 = fake.Concat(new[] { p("Placa de Vídeo RTX 3050 6GB", 2100, "KaBuM!"), p("Placa de Vídeo RTX 5070 12GB", 7000, "KaBuM!") }).ToList(); ok("com mais dinheiro escolhe placa mais forte", oi.Montar(fk2, 10000, 1).First().Itens.Any(x => x.Modelo == "rtx5070"));
            bool avisa = false; try { Loja.Ler("KaBuM!", "<html>outra página</html>"); } catch (InvalidDataException) { avisa = true; } ok("avisa quando a loja muda a página", avisa);
            foreach (var lj in new[] { "Waz", "Chipart", "Patoloco" }) { bool av = false; try { Loja.Ler(lj, "<html>outra</html>"); } catch (InvalidDataException) { av = true; } ok("avisa quando a página muda: " + lj, av); }
            string wz = "<script type=\"application/ld+json\">{\"itemListElement\":[{\"item\":{\"@id\":\"L1\",\"name\":\"Processador AMD Ryzen 7 5800XT\",\"offers\":{\"lowPrice\":1399.99,\"offers\":[{\"availability\":\"http://schema.org/S1\"}]}}}]}</script>"; Func<string, string, int> nw = (lk, st) => Loja.Ler("Waz", wz.Replace("L1", lk).Replace("S1", st)).Count;
            ok("ignora peça esgotada", nw("https://www.waz.com.br/a/p", "InStock") == 1 && nw("https://www.waz.com.br/a/p", "OutOfStock") == 0); ok("recusa link para fora da loja", nw("https://golpe.com/a", "InStock") == 0 && nw("//golpe.com/a", "InStock") == 0 && nw("https://www.waz.com.br.golpe.com/a", "InStock") == 0);
            var cw = p("Processador AMD Ryzen 7 5700X", 1300, "Waz"); cw.Loja = "Waz"; var oc = Orcamento.Ofertas(fake.Concat(new[] { cw })).First(x => x.Modelo == "r5700x"); ok("escolhe a loja mais barata e lista as outras", oc.Loja == "Waz" && oc.Outras.Count == 1 && oc.Outras[0].Loja == "KaBuM!");
            var nb = pc(); nb.Notebook = true; ok("notebook não recebe processador nem placa", !new Orcamento(nb).Montar(fake, 9000, 0).SelectMany(x => x.Itens).Any(x => x.Tipo == "cpu" || x.Tipo == "gpu"));

            // Preços de verdade, PCs variados.
            var perf2 = new Perfil(Path.GetTempFileName()); perf2["cooler"] = "wc240"; perf2["fonte.w"] = "650"; Func<string, string, double, double, int, Perfil, Diagnostico> dg = (c, v, vr, ram, mhz, pf) => new Diagnostico { Cpu = c, Gpu = v, VramGB = vr, RamGB = ram, RamMhz = mhz, P = pf, Discos = { new Disco { Sistema = true, GB = 120, Tipo = "SSD", Barramento = "SATA" } } };
            var pcs = new Dictionary<string, Diagnostico> { { "Ryzen 5500 + RTX 5060", dg("AMD Ryzen 5 5500", "NVIDIA GeForce RTX 5060", 8, 48, 3200, perf2) }, { "Ryzen 7600 + RX 6600, cooler padrão, fonte 450", dg("AMD Ryzen 5 7600 6-Core Processor", "AMD Radeon RX 6600", 8, 16, 5200, perf) }, { "i5-12400F + GTX 1660 Super", dg("12th Gen Intel(R) Core(TM) i5-12400F", "NVIDIA GeForce GTX 1660 SUPER", 6, 16, 3200, perf2) }, { "Ryzen 3200G sem placa, 8 GB", dg("AMD Ryzen 3 3200G with Radeon Vega Graphics", "AMD Radeon(TM) Vega 8 Graphics", 1, 8, 2666, perf) }, { "i5-9400F + GTX 1050 Ti", dg("Intel(R) Core(TM) i5-9400F CPU @ 2.90GHz", "NVIDIA GeForce GTX 1050 Ti", 4, 16, 2666, perf2) } };
            var fora = new List<string>(); foreach (var x in pcs) try
                {
                    var or = new Orcamento(x.Value); var ps = Loja.Buscar(or.Buscas(), fora); r.AppendLine("\n#### " + x.Key + " (" + ps.Count + " ofertas válidas: " + string.Join(", ", ps.GroupBy(zz => zz.Loja).Select(zz => zz.Key + " " + zz.Count())) + ") sem resposta: " + string.Join(", ", fora));
                    foreach (var c in new[] { Tuple.Create(500.0, 2), Tuple.Create(1200.0, 0), Tuple.Create(1200.0, 1), Tuple.Create(2500.0, 2), Tuple.Create(5000.0, 1), Tuple.Create(10000.0, 2) })
                    {
                        var l = or.Montar(ps, c.Item1, c.Item2); r.AppendLine("R$ " + c.Item1 + " obj " + c.Item2 + " " + or.NaoReconheci + " " + or.Resumo(l, c.Item1)); ok("dentro do orçamento", l.Where(k => !k.Titulo.StartsWith("Se juntar")).All(k => k.Total <= c.Item1));
                        foreach (var k in l) r.AppendLine("   [" + k.Titulo + "] " + Orcamento.Reais(k.Total) + " = " + string.Join(" + ", k.Itens.Select(i => Catalogo.Bonito(i) + " " + Orcamento.Reais(i.Preco) + " (" + i.Loja + (i.DaLoja ? "" : "/" + i.Vendedor) + (i.Outras.Count > 0 ? "; também " + string.Join(", ", i.Outras.Select(zz => zz.Loja + " " + Orcamento.Reais(zz.Preco))) : "") + ")")) + " | " + k.Porque);
                    }
                }
                catch (Exception e) { r.AppendLine("FALHOU: consulta real " + e); }
            File.WriteAllText(saida, r.ToString(), new UTF8Encoding(true));
        }
    }
}
#endif
