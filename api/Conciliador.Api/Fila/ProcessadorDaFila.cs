using System.Text.Json;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Motor;
using Conciliador.Api.Servicos;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Fila;

/// <summary>
/// Grava no banco o que o motor devolveu pela fila. Só mexe em importação que ainda está NaFila:
/// assim uma mensagem repetida não grava tudo de novo.
/// Erro de banco sobe para o consumidor, que devolve a mensagem para a fila.
/// </summary>
public sealed partial class ProcessadorDaFila(
    ConciliadorDbContext banco,
    ServicoDeCategorizacao categorizacao,
    TimeProvider relogio,
    ILogger<ProcessadorDaFila> log)
{
    public async Task ReceberResultadoAsync(Guid importacaoId, byte[] corpo, CancellationToken cancelamento)
    {
        var importacao = await BuscarNaFila(importacaoId, cancelamento);
        if (importacao is null)
        {
            return;
        }

        IReadOnlyList<object> linhas;
        try
        {
            var mensagem = FormatoDaFila.Ler<ResultadoNaFila>(corpo);
            if (mensagem.Situacao != "ok" || mensagem.Resultado is null)
            {
                await Falhar(importacao, mensagem.Erro ?? "O motor não conseguiu ler os arquivos.", cancelamento);
                return;
            }

            linhas = MontadorDeImportacao.Preencher(importacao, mensagem.Resultado, relogio.Agora());
        }
        catch (Exception erro) when (erro is JsonException or InvalidDataException or ArgumentException or MotorIndisponivelException)
        {
            // Resultado estragado: tentar de novo não resolve.
            LogResultadoInvalido(log, erro, importacaoId);
            banco.ChangeTracker.Clear();
            await FalharAsync(importacaoId, "O motor devolveu um resultado inválido.", cancelamento);
            return;
        }

        // Tudo ou nada: as linhas e o novo estado entram na mesma transação.
        await using (var transacao = await banco.Database.BeginTransactionAsync(cancelamento))
        {
            await GravadorEmLote.GravarAsync(banco, linhas, cancelamento);
            importacao.Estado = EstadoImportacao.Concluida;
            await banco.SaveChangesAsync(cancelamento);
            await transacao.CommitAsync(cancelamento);
        }

        await categorizacao.CategorizarSemFalharAsync(importacao.EmpresaId, importacaoId, cancelamento);
        LogResultadoGravado(log, importacaoId, importacao.TotalMovimentos);
    }

    /// <summary>Marca como Falhou uma importação que ainda está na fila.</summary>
    public async Task FalharAsync(Guid importacaoId, string motivo, CancellationToken cancelamento)
    {
        var importacao = await BuscarNaFila(importacaoId, cancelamento);
        if (importacao is not null)
        {
            await Falhar(importacao, motivo, cancelamento);
        }
    }

    private async Task Falhar(Importacao importacao, string motivo, CancellationToken cancelamento)
    {
        importacao.Estado = EstadoImportacao.Falhou;
        importacao.Erro = MontadorDeImportacao.Cortar(motivo, 500);
        await banco.SaveChangesAsync(cancelamento);
        LogImportacaoFalhou(log, importacao.Id, importacao.Erro);
    }

    private Task<Importacao?> BuscarNaFila(Guid importacaoId, CancellationToken cancelamento) =>
        banco.Importacoes.FirstOrDefaultAsync(
            i => i.Id == importacaoId && i.Estado == EstadoImportacao.NaFila, cancelamento);

    [LoggerMessage(Level = LogLevel.Information, Message = "Importação {ImportacaoId} concluída pela fila: {Movimentos} movimentos")]
    private static partial void LogResultadoGravado(ILogger log, Guid importacaoId, int movimentos);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Importação {ImportacaoId} falhou: {Motivo}")]
    private static partial void LogImportacaoFalhou(ILogger log, Guid importacaoId, string motivo);

    [LoggerMessage(Level = LogLevel.Error, Message = "Resultado inválido para a importação {ImportacaoId}")]
    private static partial void LogResultadoInvalido(ILogger log, Exception erro, Guid importacaoId);
}
