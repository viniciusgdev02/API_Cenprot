// ============================================================================
// Padrão: Download paralelo com semáforo e progresso thread-safe
//
// Problema: Baixar N arquivos sequencialmente é lento. Disparar N requests
// simultâneos sobrecarrega o servidor remoto e a rede local. Reportar
// progresso a partir de múltiplas threads requer cuidado com a UI thread.
//
// Solução: SemaphoreSlim limita a concorrência. Interlocked para contadores.
// IProgress<T> para atualizar a UI sem precisar de Invoke manual.
// ============================================================================

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Samples
{
    public record DownloadItem(string Url, string DestinoLocal);

    public record DownloadProgresso(int Concluidos, int Total, int Erros);

    public record DownloadResultado(
        int Sucesso,
        int Erros,
        IReadOnlyList<string> MensagensErro);

    public class ParallelDownloader
    {
        private readonly HttpClient _http;
        private readonly int _concorrenciaMax;

        public ParallelDownloader(HttpClient http, int concorrenciaMax = 5)
        {
            _http = http;
            _concorrenciaMax = concorrenciaMax;
        }

        public async Task<DownloadResultado> BaixarLote(
            IEnumerable<DownloadItem> itens,
            IProgress<DownloadProgresso>? progresso = null,
            CancellationToken ct = default)
        {
            var lista = itens.ToList();
            var semaforo = new SemaphoreSlim(_concorrenciaMax);

            int concluidos = 0;
            int sucesso = 0;
            int erros = 0;
            var mensagensErro = new List<string>();
            var lockErros = new object();

            var tarefas = lista.Select(async item =>
            {
                await semaforo.WaitAsync(ct);
                try
                {
                    await BaixarUm(item, ct);
                    Interlocked.Increment(ref sucesso);
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref erros);
                    lock (lockErros)
                        mensagensErro.Add($"{item.Url}: {ex.Message}");
                }
                finally
                {
                    int n = Interlocked.Increment(ref concluidos);
                    progresso?.Report(new DownloadProgresso(n, lista.Count, erros));
                    semaforo.Release();
                }
            });

            await Task.WhenAll(tarefas);

            return new DownloadResultado(sucesso, erros, mensagensErro);
        }

        private async Task BaixarUm(DownloadItem item, CancellationToken ct)
        {
            using var resp = await _http.GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();

            Directory.CreateDirectory(Path.GetDirectoryName(item.DestinoLocal)!);

            using var fileStream = File.Create(item.DestinoLocal);
            await resp.Content.CopyToAsync(fileStream, ct);
        }
    }
}
