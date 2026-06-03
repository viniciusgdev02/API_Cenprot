// ============================================================================
// Padrão: Agrupamento de mensagens de erro repetidas para UI
//
// Problema: Operações em lote podem gerar centenas de erros do mesmo tipo
// (ex: 39x "HTTP 404"). Listar todos é ruído visual e cognitivo — o usuário
// só precisa saber "39 falharam por não estarem no servidor".
//
// Solução: Classificar erros em categorias semânticas e mostrar
// contagem + amostra detalhada.
// ============================================================================

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Samples
{
    public record ErrorGroup(string Categoria, int Quantidade, IReadOnlyList<string> Amostras);

    public static class ErrorGrouping
    {
        /// <summary>
        /// Classifica erros em categorias semânticas baseadas em substrings
        /// reconhecíveis. Retorna grupos ordenados por frequência.
        /// </summary>
        public static IReadOnlyList<ErrorGroup> Agrupar(
            IEnumerable<string> erros,
            int amostraPorGrupo = 3)
        {
            var grupos = new Dictionary<string, List<string>>();

            foreach (var erro in erros)
            {
                string categoria = Classificar(erro);
                if (!grupos.ContainsKey(categoria))
                    grupos[categoria] = new List<string>();
                grupos[categoria].Add(erro);
            }

            return grupos
                .OrderByDescending(g => g.Value.Count)
                .Select(g => new ErrorGroup(
                    g.Key,
                    g.Value.Count,
                    g.Value.Take(amostraPorGrupo).ToList()))
                .ToList();
        }

        private static string Classificar(string erro)
        {
            if (erro.Contains("HTTP 404"))
                return "Recurso não encontrado (404)";

            if (erro.Contains("HTTP 401"))
                return "Não autorizado (401) — token expirado?";

            if (erro.Contains("HTTP 422"))
                return "Parâmetros inválidos (422)";

            if (erro.Contains("HTTP 500"))
                return "Erro interno do servidor (500)";

            if (erro.Contains("HTTP 503"))
                return "Serviço indisponível (503)";

            if (erro.Contains("timeout", StringComparison.OrdinalIgnoreCase) ||
                erro.Contains("Timeout"))
                return "Timeout de requisição";

            if (erro.Contains("<html") || erro.Contains("<!DOCTYPE"))
                return "Resposta HTML inesperada (provável erro de proxy)";

            if (erro.Contains("HTTP "))
            {
                int idx = erro.IndexOf("HTTP ");
                int fim = erro.IndexOf(' ', idx + 5);
                return fim > idx
                    ? "Erro HTTP genérico: " + erro.Substring(idx, fim - idx)
                    : "Erro HTTP genérico";
            }

            return "Outros erros";
        }

        /// <summary>
        /// Formata os grupos como texto legível para diálogos modernos.
        /// </summary>
        public static string FormatarParaUI(IReadOnlyList<ErrorGroup> grupos)
        {
            if (grupos.Count == 0) return string.Empty;

            var sb = new StringBuilder();
            sb.AppendLine("RESUMO DE ERROS:");

            foreach (var g in grupos)
                sb.AppendLine($"  • {g.Quantidade}x  {g.Categoria}");

            if (grupos.Any(g => g.Amostras.Count > 0))
            {
                sb.AppendLine();
                sb.AppendLine("EXEMPLOS:");
                foreach (var g in grupos)
                    foreach (var amostra in g.Amostras)
                        sb.AppendLine($"  - {amostra}");
            }

            return sb.ToString().TrimEnd();
        }
    }
}
