using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NpgsqlTypes;

namespace Conciliador.Api.Fila;

/// <summary>
/// Grava as linhas de uma importação grande com o COPY do PostgreSQL (carga em massa).
/// Com o EF Core, linha por linha, 150 mil linhas levavam quase 2 minutos.
/// Precisa rodar dentro de uma transação aberta no DbContext.
/// Atenção: coluna nova nestas tabelas precisa entrar aqui também (o FilaTests confere).
/// </summary>
internal static class GravadorEmLote
{
    public static async Task GravarAsync(
        ConciliadorDbContext banco, IReadOnlyList<object> linhas, CancellationToken cancelamento)
    {
        var conexao = (NpgsqlConnection)banco.Database.GetDbConnection();

        // A ordem importa por causa das chaves estrangeiras: primeiro as linhas, depois quem aponta para elas.
        await Copiar(
            conexao,
            "COPY movimentos (id, empresa_id, importacao_id, id_externo, data, valor, descricao) FROM STDIN (FORMAT BINARY)",
            linhas.OfType<Movimento>(),
            async (escritor, m) =>
            {
                await escritor.WriteAsync(m.Id, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(m.EmpresaId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(m.ImportacaoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(m.IdExterno, NpgsqlDbType.Varchar, cancelamento);
                await escritor.WriteAsync(m.Data, NpgsqlDbType.Date, cancelamento);
                await escritor.WriteAsync(m.Valor, NpgsqlDbType.Numeric, cancelamento);
                await escritor.WriteAsync(m.Descricao, NpgsqlDbType.Varchar, cancelamento);
            },
            cancelamento);

        await Copiar(
            conexao,
            "COPY lancamentos (id, empresa_id, importacao_id, id_externo, data, valor, descricao) FROM STDIN (FORMAT BINARY)",
            linhas.OfType<Lancamento>(),
            async (escritor, l) =>
            {
                await escritor.WriteAsync(l.Id, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(l.EmpresaId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(l.ImportacaoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(l.IdExterno, NpgsqlDbType.Varchar, cancelamento);
                await escritor.WriteAsync(l.Data, NpgsqlDbType.Date, cancelamento);
                await escritor.WriteAsync(l.Valor, NpgsqlDbType.Numeric, cancelamento);
                await escritor.WriteAsync(l.Descricao, NpgsqlDbType.Varchar, cancelamento);
            },
            cancelamento);

        await Copiar(
            conexao,
            "COPY conciliacoes (id, empresa_id, importacao_id, movimento_id, lancamento_id, nivel, situacao, similaridade, criada_em) FROM STDIN (FORMAT BINARY)",
            linhas.OfType<Conciliacao>(),
            async (escritor, c) =>
            {
                await escritor.WriteAsync(c.Id, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.EmpresaId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.ImportacaoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.MovimentoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.LancamentoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.Nivel.ToString(), NpgsqlDbType.Varchar, cancelamento);
                await escritor.WriteAsync(c.Situacao.ToString(), NpgsqlDbType.Varchar, cancelamento);
                await escritor.WriteAsync(c.Similaridade, NpgsqlDbType.Numeric, cancelamento);
                await escritor.WriteAsync(c.CriadaEm, NpgsqlDbType.TimestampTz, cancelamento);
            },
            cancelamento);

        await Copiar(
            conexao,
            "COPY alertas (id, empresa_id, importacao_id, tipo, mensagem, movimento_id, lancamento_id, data, valor, valor_lancamento, descricao) FROM STDIN (FORMAT BINARY)",
            linhas.OfType<Alerta>(),
            async (escritor, a) =>
            {
                await escritor.WriteAsync(a.Id, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(a.EmpresaId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(a.ImportacaoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(a.Tipo.ToString(), NpgsqlDbType.Varchar, cancelamento);
                await escritor.WriteAsync(a.Mensagem, NpgsqlDbType.Varchar, cancelamento);
                await Opcional(escritor, a.MovimentoId, NpgsqlDbType.Uuid, cancelamento);
                await Opcional(escritor, a.LancamentoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(a.Data, NpgsqlDbType.Date, cancelamento);
                await escritor.WriteAsync(a.Valor, NpgsqlDbType.Numeric, cancelamento);
                await Opcional(escritor, a.ValorLancamento, NpgsqlDbType.Numeric, cancelamento);
                await escritor.WriteAsync(a.Descricao, NpgsqlDbType.Varchar, cancelamento);
            },
            cancelamento);
    }

    /// <summary>As categorias de uma importação (uma por linha do extrato).</summary>
    public static Task GravarCategorizacoesAsync(
        ConciliadorDbContext banco, IReadOnlyList<Categorizacao> categorizacoes, CancellationToken cancelamento) =>
        Copiar(
            (NpgsqlConnection)banco.Database.GetDbConnection(),
            "COPY categorizacoes (movimento_id, empresa_id, importacao_id, categoria_id, origem, confianca) FROM STDIN (FORMAT BINARY)",
            categorizacoes,
            async (escritor, c) =>
            {
                await escritor.WriteAsync(c.MovimentoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.EmpresaId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.ImportacaoId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.CategoriaId, NpgsqlDbType.Uuid, cancelamento);
                await escritor.WriteAsync(c.Origem.ToString(), NpgsqlDbType.Varchar, cancelamento);
                await Opcional(escritor, c.Confianca, NpgsqlDbType.Numeric, cancelamento);
            },
            cancelamento);

    private static async Task Copiar<T>(
        NpgsqlConnection conexao,
        string comando,
        IEnumerable<T> linhas,
        Func<NpgsqlBinaryImporter, T, Task> escrever,
        CancellationToken cancelamento)
    {
        await using var escritor = await conexao.BeginBinaryImportAsync(comando, cancelamento);
        foreach (var linha in linhas)
        {
            await escritor.StartRowAsync(cancelamento);
            await escrever(escritor, linha);
        }

        await escritor.CompleteAsync(cancelamento);
    }

    private static Task Opcional<T>(
        NpgsqlBinaryImporter escritor, T? valor, NpgsqlDbType tipo, CancellationToken cancelamento)
        where T : struct =>
        valor is { } preenchido
            ? escritor.WriteAsync(preenchido, tipo, cancelamento)
            : escritor.WriteNullAsync(cancelamento);
}
