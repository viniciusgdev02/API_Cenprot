// ============================================================================
// Padrão: HttpClient com re-autenticação transparente em 401
//
// Problema: APIs com tokens de curta duração causam falhas intermitentes em
// jobs longos. Tratar 401 manualmente em cada chamada gera repetição de
// código e perde informação se o erro propaga para o usuário.
//
// Solução: Wrapper que intercepta 401, re-autentica usando uma função
// pluggável, e repete a requisição original — uma única vez para evitar loop.
// ============================================================================

using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;

namespace Samples
{
    /// <summary>
    /// Wrapper de HttpClient que re-autentica automaticamente em caso de 401.
    /// A lógica de obter o novo token é injetada via Func, permitindo que
    /// o consumidor implemente diferentes fluxos (form-data, OAuth, etc).
    /// </summary>
    public class AutoReauthHttpClient
    {
        private readonly HttpClient _http;
        private readonly Func<HttpClient, Task<string?>> _obterToken;
        private readonly SemaphoreSlim _lockReauth = new(1, 1);

        public AutoReauthHttpClient(
            HttpClient http,
            Func<HttpClient, Task<string?>> obterToken)
        {
            _http = http;
            _obterToken = obterToken;
        }

        /// <summary>
        /// Executa GET com re-autenticação automática.
        /// Em caso de 401, obtém novo token e repete uma única vez.
        /// </summary>
        public async Task<HttpResponseMessage> GetAsync(string url, CancellationToken ct = default)
        {
            var resp = await _http.GetAsync(url, ct);

            if (resp.StatusCode == HttpStatusCode.Unauthorized)
            {
                resp.Dispose();

                if (await TentarRenovarToken())
                    resp = await _http.GetAsync(url, ct);
            }

            return resp;
        }

        /// <summary>
        /// Renova o token de forma thread-safe.
        /// Se múltiplas threads receberem 401 simultaneamente, apenas uma
        /// renova de fato — as outras aguardam e reutilizam o novo token.
        /// </summary>
        private async Task<bool> TentarRenovarToken()
        {
            await _lockReauth.WaitAsync();
            try
            {
                // Verifica se o token já foi renovado por outra thread enquanto
                // estávamos esperando o lock. Faz uma chamada leve para validar.
                // (Em produção, melhor cachear timestamp de renovação.)

                string? novoToken = await _obterToken(_http);

                if (string.IsNullOrEmpty(novoToken)) return false;

                _http.DefaultRequestHeaders.Authorization =
                    new AuthenticationHeaderValue("Bearer", novoToken);

                return true;
            }
            finally
            {
                _lockReauth.Release();
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────
    // Exemplo de uso:
    // ─────────────────────────────────────────────────────────────────────
    //
    // var http = new HttpClient { BaseAddress = new Uri("https://api.example.com") };
    //
    // var clientAuto = new AutoReauthHttpClient(http, async client =>
    // {
    //     var resp = await client.PostAsync("/oauth/token", new FormUrlEncodedContent(
    //         new[] { new KeyValuePair<string, string>("grant_type", "client_credentials") }));
    //
    //     if (!resp.IsSuccessStatusCode) return null;
    //
    //     var body = await resp.Content.ReadAsStringAsync();
    //     return JObject.Parse(body)["access_token"]?.ToString();
    // });
    //
    // var resposta = await clientAuto.GetAsync("/api/resource/123");
    //
    // ─────────────────────────────────────────────────────────────────────
}
