using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PCTurbo
{
    // A pessoa envia a foto para a IA que preferir e cola a resposta aqui. O app não envia nada.
    // A resposta é tratada como texto não confiável: só entram as chaves e os valores desta lista.
    static class FotoIA
    {
        static readonly Dictionary<string, string[]> Fechadas = new Dictionary<string, string[]> {
            { "gab.tipo", new[] { "malha", "fechado", "aquario" } }, { "gab.cor", new[] { "preto", "branco" } },
            { "cooler", new[] { "padrao", "torre", "wc120", "wc240", "wc360" } }, { "cooler.pos", new[] { "topo", "frente" } },
            { "fans.rgb", new[] { "sim", "nao" } }, { "ram.rgb", new[] { "sim", "nao" } }, { "cabos", new[] { "comuns", "sleeve", "rgb" } }, { "ctrl", new[] { "sim", "nao" } } };
        static readonly Dictionary<string, int> Numeros = new Dictionary<string, int> { { "fans.frente", 3 }, { "fans.topo", 3 }, { "fans.tras", 1 }, { "fans.baixo", 3 }, { "cabos.qtd", 6 }, { "fonte.w", 2000 } };
        static readonly string[] Livres = { "gab.marca", "cooler.marca", "fans.marca", "fonte.marca", "ctrl.marca" };
        static readonly Dictionary<string, string> Nomes = new Dictionary<string, string> {
            { "gab.tipo", "tipo do gabinete" }, { "gab.cor", "cor do gabinete" }, { "cooler", "cooler" }, { "fans.frente", "fans da frente" }, { "fans.topo", "fans do topo" }, { "fans.tras", "fan de trás" }, { "fans.baixo", "fans de baixo" }, { "cabos", "cabos" }, { "fonte.w", "potência da fonte" } };

        public const string Pedido =
@"Analise a foto do interior do meu PC e descreva só o que dá para ver com segurança.
Responda APENAS com as linhas abaixo, no formato chave=valor, uma por linha, sem explicações.
Se não der para ver ou tiver dúvida, escreva nao_sei. Não invente marca nem modelo.

gab.tipo = malha (frente em grade), fechado (frente lisa) ou aquario (vidro na frente e na lateral)
gab.cor = preto ou branco
gab.marca = marca e modelo do gabinete
cooler = padrao (cooler baixo que vem na caixa), torre (a ar), wc120, wc240 ou wc360 (water cooler; use wc240 para 280 mm)
cooler.pos = topo ou frente (posição do radiador; use frente também se estiver na lateral)
cooler.marca = marca e modelo do cooler
fans.frente = número de 0 a 3 (frente ou lateral, sem contar as do radiador)
fans.topo = número de 0 a 3 (sem contar as do radiador)
fans.tras = 0 ou 1
fans.baixo = número de 0 a 3
fans.rgb = sim ou nao
fans.marca = marca das fans
ram.rgb = sim ou nao
cabos = comuns, sleeve (com capa colorida) ou rgb (com capa iluminada)
cabos.qtd = número de cabos com capa, de 1 a 6
fonte.w = potência em watts, só se a etiqueta estiver legível
fonte.marca = marca e modelo da fonte
ctrl = sim se houver controladora RGB visível
ctrl.marca = marca da controladora
luz = cor principal das luzes em hexadecimal, como #8B5CF6, ou arco se forem várias cores";

        // Devolve quantas respostas aproveitou e o que ainda precisa ser conferido.
        public static int Aplicar(string resposta, Perfil p, List<string> faltou)
        {
            var ok = new HashSet<string>();
            foreach (var linha in (resposta ?? "").Split('\n'))
            {
                var m = Regex.Match(linha, @"^[\s\-\*•`>]*([a-zA-Z]+(?:\.[a-zA-Z]+)?)[\s`\*]*[=:]\s*(.+?)\s*$"); if (!m.Success) continue;
                string k = m.Groups[1].Value.ToLowerInvariant(), v = m.Groups[2].Value.Trim(' ', '\t', '`', '*', '"', '\'', '.', ','), s = SemAcento(v.ToLowerInvariant());
                if (s == "" || Regex.IsMatch(s, @"^nao[ _]?sei")) continue;
                string final = null; int n;
                if (Fechadas.ContainsKey(k)) final = Fechadas[k].FirstOrDefault(x => x == s);
                else if (Numeros.ContainsKey(k))
                {
                    var d = Regex.Match(s, @"^\d{1,4}");
                    if (d.Success && int.TryParse(d.Value, out n) && n <= Numeros[k] && !(k == "fonte.w" && n < 200) && !(k == "cabos.qtd" && n < 1)) final = n.ToString();
                }
                else if (k == "luz") final = s == "arco" ? s : Regex.IsMatch(v, "^#[0-9a-fA-F]{6}$") ? v.ToUpperInvariant() : null;
                else if (Livres.Contains(k)) final = v.Length > 40 ? v.Substring(0, 40) : v;
                if (final == null) continue;
                p[k] = final; ok.Add(k);
            }
            // Informações sem efeito visual ou opcionais não entram na lista do que faltou.
            faltou.AddRange(Nomes.Where(x => !ok.Contains(x.Key)).Select(x => x.Value));
            return ok.Count;
        }
        static string SemAcento(string s)
        {
            return new string(s.Normalize(System.Text.NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        }
    }
}
