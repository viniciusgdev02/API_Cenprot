// ============================================================================
// Padrão: Carregamento de configuração XML com fallback multi-path
//
// Problema: Aplicações .NET publicadas como SingleFile têm comportamentos
// variáveis para AppDomain.CurrentDomain.BaseDirectory dependendo de como
// foram iniciadas (CMD, Task Scheduler, mapeamento de rede, etc). Um único
// caminho de busca falha em ambientes corporativos heterogêneos.
//
// Solução: Tentar múltiplos caminhos em ordem de prioridade, reportando
// claramente quais foram tentados quando todos falham.
// ============================================================================

using System;
using System.IO;
using System.Xml;

namespace Samples
{
    public class ConfigLoader
    {
        public string? ConnectionString { get; private set; }
        public int IntervaloMinutos { get; private set; } = 10;
        public TimeSpan HoraParada { get; private set; } = new(17, 0, 0);

        /// <summary>
        /// Carrega config tentando múltiplos caminhos. Retorna o caminho usado
        /// ou null se nenhum foi encontrado. O log do caminho efetivo facilita
        /// muito o troubleshooting em produção.
        /// </summary>
        public string? Carregar(string nomeArquivo = "db.config")
        {
            // Ordem de prioridade dos caminhos:
            // 1. BaseDirectory — funciona na maioria dos casos
            // 2. MainModule.FileName — fallback para SingleFile publishing
            // 3. CurrentDirectory — útil quando chamado via shell script
            string[] candidatos = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, nomeArquivo),
                Path.Combine(
                    Path.GetDirectoryName(
                        System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? "") ?? "",
                    nomeArquivo),
                Path.Combine(Environment.CurrentDirectory, nomeArquivo)
            };

            string? caminhoEncontrado = null;
            foreach (var c in candidatos)
            {
                if (File.Exists(c))
                {
                    caminhoEncontrado = c;
                    break;
                }
            }

            if (caminhoEncontrado == null)
            {
                Console.Error.WriteLine($"[ERRO] {nomeArquivo} não encontrado. Caminhos tentados:");
                foreach (var c in candidatos)
                    Console.Error.WriteLine($"  - {c}");
                return null;
            }

            try
            {
                var doc = new XmlDocument();
                doc.Load(caminhoEncontrado);

                // Lê a connection string
                var connNode = doc.SelectSingleNode(
                    "//connectionStrings/add[@name='MainConnection']");
                ConnectionString = connNode?.Attributes?["connectionString"]?.Value;

                // Lê appSettings com defaults
                IntervaloMinutos = LerInt(doc, "IntervaloMinutos", IntervaloMinutos);
                HoraParada = LerHora(doc, "HoraParada", HoraParada);

                return caminhoEncontrado;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[ERRO] Falha ao parsear {nomeArquivo}: {ex.Message}");
                return null;
            }
        }

        private static int LerInt(XmlDocument doc, string chave, int padrao)
        {
            var node = doc.SelectSingleNode($"//appSettings/add[@key='{chave}']");
            var valor = node?.Attributes?["value"]?.Value;
            return int.TryParse(valor, out int n) ? n : padrao;
        }

        private static TimeSpan LerHora(XmlDocument doc, string chave, TimeSpan padrao)
        {
            var node = doc.SelectSingleNode($"//appSettings/add[@key='{chave}']");
            var valor = node?.Attributes?["value"]?.Value;
            return TimeSpan.TryParse(valor, out TimeSpan t) ? t : padrao;
        }
    }
}
