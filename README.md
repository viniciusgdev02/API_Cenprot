# Sistema de Integração com API de Protestos (CENPROT)

> Suite de aplicações .NET 8 desenvolvida para automatizar operações de cartório de protestos via API REST, com foco em performance, confiabilidade e usabilidade para atendentes.

**⚠️ Repositório de apresentação** — o código completo é comercial e privado. Este repositório contém apenas trechos selecionados que demonstram padrões técnicos e qualidade de engenharia, sem expor regras de negócio, credenciais ou lógica sensível.

---

## O problema

Cartórios de protesto interagem diariamente com a Central Nacional do IEPTB (CENPROT) para operações críticas: consultar anuências, processar cancelamentos, emitir certidões e gerenciar apontamentos. A integração nativa apresentava várias dores:

- **Operação manual exaustiva** — atendentes acessavam o portal web para cada operação, baixavam PDFs um a um, copiavam dados para planilhas internas
- **Verificação lenta de anuências** — durante atendimento, descobrir se um título tinha anuência levava 10-14 segundos consultando a API (consulta de 5 anos paginada)
- **Sem integração com o sistema principal** — o sistema legado do cartório (COBOL.NET) não conversava com a API moderna
- **Erros de servidor não documentados** — endpoints retornavam HTTP 500 sem detalhes, dificultando troubleshooting
- **Preenchimento manual de planilhas regulatórias** — dados eram digitados à mão nas planilhas do IEPTB

## A solução

Três aplicações .NET 8 integradas que cobrem todo o fluxo operacional:

### 1. Sistema principal (WinForms)
Interface unificada com 4 módulos especializados:
- **Anuências** — consulta paginada, download paralelo de PDFs, geração de arquivos .261
- **Certidões** — vinculação de PDFs por pasta, envio em lote, preenchimento automático de planilhas
- **Cancelamentos** — visualização filtrada, processamento em lote com re-autenticação
- **Apontamentos** — consulta por número ou data, download de pedidos e anexos

### 2. Bot de sincronização (Console)
Daemon que mantém uma cache MySQL atualizada da API:
- Carga completa na primeira execução do dia
- Sincronização incremental a cada 10 minutos (apenas registros novos/alterados)
- Swap atômico de tabelas — cache nunca fica vazia durante sync
- Re-autenticação transparente em caso de token expirado
- Log rotacionado por dia com limpeza automática
- Agendamento via Task Scheduler do Windows

### 3. Executável de consulta rápida
Janela compacta chamada pelo sistema COBOL.NET via linha de comando:
- Consulta SELECT indexada no MySQL (resposta em < 100ms)
- Download de PDF da anuência sob demanda
- Aviso claro quando cache ainda não foi populada

---

## Arquitetura

```
┌─────────────────────────────────────────────────────────────┐
│                       API CENPROT                            │
└───────────────────────────────┬─────────────────────────────┘
                                │
        ┌───────────────────────┼─────────────────────┐
        │                       │                     │
        ▼                       ▼                     ▼
┌──────────────────┐  ┌──────────────────┐  ┌──────────────────┐
│ Sistema Principal│  │      Bot         │  │ COBOL.NET legado │
│   (atendentes)   │  │  (sync MySQL)    │  │   (atendimento)  │
└──────────────────┘  └─────────┬────────┘  └─────────┬────────┘
                                │                     │
                                ▼                     │
                       ┌──────────────────┐           │
                       │   MySQL Cache    │◄──────────┘
                       │ (consulta rápida)│  via exe externo
                       └──────────────────┘
```

A separação em três aplicações resolve um problema clássico de performance: **a API original é lenta para consultas grandes**, mas o atendimento de balcão precisa de resposta instantânea. O bot transfere o custo da lentidão para background (a cada 10 minutos), enquanto o atendente vê resposta em < 100ms via cache local.

---

## Stack técnica

| Componente | Tecnologia |
|---|---|
| Runtime | .NET 8 |
| UI | WinForms (compatibilidade legada do cartório) |
| API client | HttpClient + Newtonsoft.Json |
| Banco | MySQL via MySqlConnector |
| Excel | ClosedXML (templates regulatórios) |
| PDF | QuestPDF (relatórios) |
| Deployment | PublishSingleFile self-contained |

**Decisões de arquitetura relevantes:**

- **WinForms em vez de WPF/MAUI** — o cartório opera em sistemas legados há mais de uma década; manter consistência visual com o ERP COBOL era requisito
- **MySqlConnector em vez de MySql.Data** — o pacote oficial da Oracle quebra em `PublishSingleFile` devido a um bug no `ReplicationManager`
- **Console app para o bot, não Windows Service** — instalação simples via Task Scheduler, debug visual quando necessário, sem dependência de privilégios elevados
- **Swap atômico de tabelas** (`RENAME TABLE`) em vez de TRUNCATE + INSERT — garante que a tabela de consulta nunca fica vazia durante a sincronização

---

## Funcionalidades destacadas

### Re-autenticação transparente
A API expira tokens com frequência. Em vez de propagar 401 para o usuário, o sistema detecta, re-autentica silenciosamente e repete a requisição original — o usuário nunca percebe.

### Download paralelo com agrupamento de erros
PDFs são baixados em paralelo (semáforo de 5 conexões). Erros similares são agrupados na tela de resultado, evitando o ruído de "39 erros idênticos" — passa a mostrar "39x HTTP 404 - Não encontrado".

### Detecção de cache vazia
Se um atendente consulta antes do bot rodar, em vez de mostrar incorretamente "sem anuência" (que poderia gerar problemas legais), o sistema avisa explicitamente: "Sincronização ainda não foi executada hoje".

### Mensagens modernas substituindo MessageBox
Diálogos com tipografia, cores contextuais (sucesso/aviso/erro), área de detalhes copiável e botão de "Copiar tudo" para integração com helpdesk.

### Preenchimento automático de planilhas regulatórias
Os atendentes preenchiam manualmente planilhas Excel do IEPTB. Agora um botão lê o template, encontra a última linha preenchida (`LastRowUsed`), adiciona borda divisória entre dias e preenche colunas conforme o regulamento — preservando dados anteriores e formatação.

### Destaque visual de atrasos
Linhas com data anterior a hoje recebem fundo laranja claro automaticamente, ajudando o atendente a identificar pedidos pendentes sem precisar ordenar.

---

## Impacto medido

- **Verificação de anuência**: 10-14 segundos → < 100ms (queda de 99%)
- **Preenchimento de planilhas regulatórias**: 30+ minutos/dia → segundos (apenas seleciona o arquivo)
- **Erros recorrentes no operacional**: bugs do servidor CENPROT foram identificados, documentados e reportados oficialmente (corrigidos pelo provedor)
- **Reclamações sobre lentidão**: zeradas após implementação do cache MySQL
- **Manuseio do portal web pelos atendentes**: substituído integralmente pelo sistema interno

---

## Trechos públicos (`/samples`)

Os arquivos em [`/samples`](./samples) demonstram padrões técnicos usados no sistema, sanitizados para serem genéricos e reutilizáveis:

| Arquivo | Demonstra |
|---|---|
| [`AtomicTableSwap.cs`](./samples/AtomicTableSwap.cs) | Swap atômico de tabelas MySQL para cache zero-downtime |
| [`ParallelDownloader.cs`](./samples/ParallelDownloader.cs) | Download paralelo com semáforo + progresso thread-safe |
| [`AutoReauthHttpClient.cs`](./samples/AutoReauthHttpClient.cs) | Wrapper de HttpClient com re-autenticação automática em 401 |
| [`ConfigLoader.cs`](./samples/ConfigLoader.cs) | Carregamento de db.config com fallback multi-path |
| [`JsonExtractionHelper.cs`](./samples/JsonExtractionHelper.cs) | Extração defensiva de arrays JSON com payloads imprevisíveis |
| [`ErrorGrouping.cs`](./samples/ErrorGrouping.cs) | Agrupamento de mensagens de erro repetidas para UI |
| [`ModernMessageDialog.cs`](./samples/ModernMessageDialog.cs) | Diálogo customizado substituindo MessageBox |
| [`ResponsiveCardGrid.cs`](./samples/ResponsiveCardGrid.cs) | Reorganização responsiva de cards em grid WinForms |

---

## Sobre

Sistema desenvolvido para o **1º Tabelionato de Protestos de Belo Horizonte** entre abril e maio de 2026.

O código completo é proprietário. Para perguntas técnicas sobre os trechos publicados ou sobre decisões de arquitetura, fique à vontade para abrir uma issue.
