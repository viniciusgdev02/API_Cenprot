// ============================================================================
// Padrão: Swap atômico de tabelas para cache zero-downtime
//
// Problema: Quando um job de sincronização precisa recarregar uma tabela
// inteira a partir de uma fonte externa (API), TRUNCATE + INSERT deixa a
// tabela vazia durante a operação. Consultas simultâneas veem "sem dados".
//
// Solução: Gravar tudo numa tabela auxiliar e fazer RENAME TABLE no final.
// O RENAME no MySQL é atômico — a tabela de consulta nunca fica vazia.
// ============================================================================

using System;
using System.Threading.Tasks;
using MySqlConnector;

namespace Samples
{
    public class AtomicTableSwap
    {
        private readonly string _connString;
        private const string TABELA_PRINCIPAL = "registros_cache";
        private const string TABELA_STAGING   = "registros_cache_nova";
        private const string TABELA_OLD       = "registros_cache_old";

        public AtomicTableSwap(string connString) => _connString = connString;

        /// <summary>
        /// Cria a tabela staging com a mesma estrutura da principal.
        /// Drop antes de criar garante idempotência caso a execução anterior
        /// tenha falhado deixando a staging para trás.
        /// </summary>
        public async Task PrepararStaging()
        {
            using var conn = new MySqlConnection(_connString);
            await conn.OpenAsync();

            await Exec(conn, $"DROP TABLE IF EXISTS {TABELA_STAGING}");

            string ddl = $@"
                CREATE TABLE {TABELA_STAGING} (
                    id INT AUTO_INCREMENT PRIMARY KEY,
                    chave VARCHAR(50) NOT NULL,
                    valor TEXT,
                    dt_importacao DATETIME DEFAULT CURRENT_TIMESTAMP,
                    INDEX idx_chave (chave)
                ) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4";

            await Exec(conn, ddl);
        }

        /// <summary>
        /// Troca staging pela principal de forma atômica.
        ///
        /// O RENAME TABLE com múltiplas tabelas é executado como operação única
        /// no nível do server — não há ponto em que ambas estejam ausentes.
        /// Consultas concorrentes veem ou a tabela antiga ou a nova, nunca vazio.
        /// </summary>
        public async Task EfetuarSwap()
        {
            using var conn = new MySqlConnection(_connString);
            await conn.OpenAsync();

            // Garante que não há resíduo de execução anterior
            await Exec(conn, $"DROP TABLE IF EXISTS {TABELA_OLD}");

            // Swap atômico — uma única transação no engine MySQL
            string sql = $@"
                RENAME TABLE
                    {TABELA_PRINCIPAL} TO {TABELA_OLD},
                    {TABELA_STAGING}   TO {TABELA_PRINCIPAL}";

            await Exec(conn, sql);

            // Limpa a tabela antiga (não bloqueia consultas, já é "invisível")
            await Exec(conn, $"DROP TABLE IF EXISTS {TABELA_OLD}");
        }

        /// <summary>
        /// Limpa staging caso a importação tenha falhado.
        /// Mantém a tabela principal intacta — comportamento "fail-safe".
        /// </summary>
        public async Task AbortarStaging()
        {
            using var conn = new MySqlConnection(_connString);
            await conn.OpenAsync();
            await Exec(conn, $"DROP TABLE IF EXISTS {TABELA_STAGING}");
        }

        private static async Task Exec(MySqlConnection conn, string sql)
        {
            using var cmd = new MySqlCommand(sql, conn) { CommandTimeout = 30 };
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
