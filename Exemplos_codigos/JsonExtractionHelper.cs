// ============================================================================
// Padrão: Extração defensiva de arrays JSON com payloads imprevisíveis
//
// Problema: APIs externas mudam o formato de resposta sem aviso. Hoje retorna
// {"data": [...]}, amanhã {"items": [...]}, depois disso {"result": [...]}.
// Hardcodar o nome da chave gera bugs intermitentes difíceis de reproduzir.
//
// Solução: Tenta nomes de chaves comuns em ordem de prioridade, com fallback
// para a primeira propriedade do objeto que seja um array.
// ============================================================================

using System;
using Newtonsoft.Json.Linq;

namespace Samples
{
    public static class JsonExtractionHelper
    {
        /// <summary>
        /// Nomes de propriedade típicas onde arrays de dados costumam aparecer
        /// em APIs REST. A ordem reflete frequência observada em campo.
        /// </summary>
        private static readonly string[] ChavesComuns =
        {
            "data",
            "items",
            "content",
            "result",
            "results",
            "records",
            "registros",
            "list",
            "rows"
        };

        /// <summary>
        /// Extrai um JArray de uma resposta JSON, sendo robusta a variações
        /// de formato. Aceita tanto root array direto quanto objeto com array
        /// numa de suas propriedades.
        /// </summary>
        public static JArray? ExtrairArray(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;

            JToken root;
            try { root = JToken.Parse(json); }
            catch { return null; }

            // Caso 1: resposta é um array direto — [{...}, {...}]
            if (root is JArray rootArray) return rootArray;

            // Caso 2: resposta é um objeto com propriedade conhecida
            if (root is JObject obj)
            {
                // Tenta primeiro as chaves mais comuns
                foreach (string chave in ChavesComuns)
                {
                    if (obj[chave] is JArray arr)
                        return arr;
                }

                // Fallback: usa o primeiro array não-vazio que encontrar.
                // Isso cobre o caso de a API usar uma chave inesperada como
                // "anuencias", "pedidos", "transactions", etc.
                foreach (var prop in obj.Properties())
                {
                    if (prop.Value is JArray fa && fa.Count > 0)
                        return fa;
                }
            }

            return null;
        }

        /// <summary>
        /// Lê um valor decimal de um JToken aceitando tanto número quanto
        /// string com vírgula ou ponto. Comum em APIs brasileiras que misturam
        /// formatos no mesmo endpoint.
        /// </summary>
        public static decimal LerDecimal(JToken? token, decimal padrao = 0m)
        {
            if (token == null || token.Type == JTokenType.Null) return padrao;

            if (token.Type == JTokenType.Float || token.Type == JTokenType.Integer)
                return token.Value<decimal>();

            string s = token.ToString().Trim();

            // Aceita "1.234,56" (BR) ou "1234.56" (US)
            if (decimal.TryParse(s,
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out decimal n))
                return n;

            if (decimal.TryParse(s.Replace(".", "").Replace(",", "."),
                System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out n))
                return n;

            return padrao;
        }

        /// <summary>
        /// Lê um boolean aceitando todas as variações comuns: true/false,
        /// "true"/"false", "s"/"n", "sim"/"não", "1"/"0", "Y"/"N".
        /// </summary>
        public static bool LerBool(JToken? token, bool padrao = false)
        {
            if (token == null || token.Type == JTokenType.Null) return padrao;
            if (token.Type == JTokenType.Boolean) return token.Value<bool>();

            string s = token.ToString().Trim().ToLowerInvariant();
            return s switch
            {
                "true" or "1" or "s" or "sim" or "y" or "yes" => true,
                "false" or "0" or "n" or "nao" or "não" or "no" => false,
                _ => padrao
            };
        }
    }
}
