using Dapper;
using Npgsql;

namespace Conciliador.Api.Dados;

// A ordem dos parâmetros é a das colunas do SELECT (Dapper).
public sealed record MovimentoLido(
    Guid ContaId, DateOnly Data, decimal Valor, string Descricao,
    string? Situacao, string? Lancamento, string? Categoria, string? Origem);

public sealed record LancamentoLido(Guid ContaId, DateOnly Data, decimal Valor, string Descricao);

public sealed record AlertaLido(
    string Tipo, DateOnly Data, Guid ContaId, string Descricao, decimal Valor, string Mensagem);

/// <summary>
/// Leituras do fechamento mensal. Só entram importações concluídas.
/// Dois extratos da mesma conta podem cobrir os mesmos dias: a mesma linha
/// (conta, data, valor, id e descrição) é contada uma vez só.
/// </summary>
public sealed class ConsultasDeFechamento(NpgsqlDataSource fonte)
{
    /// <summary>Meses com movimento no extrato ("2026-11"), do mais novo para o mais antigo.</summary>
    public async Task<IReadOnlyList<string>> MesesAsync(Guid empresaId, CancellationToken cancelamento)
    {
        const string sql = """
            SELECT DISTINCT to_char(m.data, 'YYYY-MM')
            FROM movimentos m
            JOIN importacoes i ON i.id = m.importacao_id
            WHERE i.empresa_id = @empresaId AND i.estado = 'Concluida'
            ORDER BY 1 DESC
            """;
        return await ListarAsync<string>(sql, new { empresaId }, cancelamento);
    }

    /// <summary>Linhas do extrato no mês. Entre cópias da mesma linha, vence a que tem par e categoria.</summary>
    public Task<IReadOnlyList<MovimentoLido>> MovimentosAsync(
        Guid empresaId, int ano, int mes, CancellationToken cancelamento)
    {
        const string sql = """
            SELECT DISTINCT ON (i.conta_bancaria_id, m.data, m.valor, m.id_externo, m.descricao)
                   i.conta_bancaria_id AS contaid, m.data, m.valor, m.descricao,
                   c.situacao, l.descricao AS lancamento, g.nome AS categoria, k.origem
            FROM movimentos m
            JOIN importacoes i ON i.id = m.importacao_id
            LEFT JOIN conciliacoes c ON c.movimento_id = m.id
            LEFT JOIN lancamentos l ON l.id = c.lancamento_id
            LEFT JOIN categorizacoes k ON k.movimento_id = m.id
            LEFT JOIN categorias g ON g.id = k.categoria_id
            WHERE i.empresa_id = @empresaId AND m.empresa_id = @empresaId AND i.estado = 'Concluida'
              AND m.data >= make_date(@ano, @mes, 1)
              AND m.data < make_date(@ano, @mes, 1) + interval '1 month'
            ORDER BY i.conta_bancaria_id, m.data, m.valor, m.id_externo, m.descricao,
                     (c.situacao = 'Conciliada') DESC NULLS LAST, (c.id IS NULL),
                     (k.origem = 'Manual') DESC NULLS LAST, (k.movimento_id IS NULL), i.criada_em DESC
            """;
        return ListarAsync<MovimentoLido>(sql, new { empresaId, ano, mes }, cancelamento);
    }

    /// <summary>Lançamentos do financeiro no mês que não têm par em nenhuma importação.</summary>
    public Task<IReadOnlyList<LancamentoLido>> LancamentosSemParAsync(
        Guid empresaId, int ano, int mes, CancellationToken cancelamento)
    {
        const string sql = """
            SELECT i.conta_bancaria_id AS contaid, l.data, l.valor, l.descricao
            FROM lancamentos l
            JOIN importacoes i ON i.id = l.importacao_id
            LEFT JOIN conciliacoes c ON c.lancamento_id = l.id
            WHERE i.empresa_id = @empresaId AND l.empresa_id = @empresaId AND i.estado = 'Concluida'
              AND l.data >= make_date(@ano, @mes, 1)
              AND l.data < make_date(@ano, @mes, 1) + interval '1 month'
            GROUP BY i.conta_bancaria_id, l.data, l.valor, l.id_externo, l.descricao
            HAVING count(c.id) = 0
            ORDER BY l.data, l.descricao
            """;
        return ListarAsync<LancamentoLido>(sql, new { empresaId, ano, mes }, cancelamento);
    }

    /// <summary>
    /// Duplicidades e valores divergentes do mês. Os outros dois tipos de alerta
    /// são as próprias linhas sem par, que o fechamento já lista.
    /// </summary>
    public Task<IReadOnlyList<AlertaLido>> AlertasAsync(
        Guid empresaId, int ano, int mes, CancellationToken cancelamento)
    {
        const string sql = """
            SELECT DISTINCT a.tipo, a.data, i.conta_bancaria_id AS contaid, a.descricao, a.valor, a.mensagem
            FROM alertas a
            JOIN importacoes i ON i.id = a.importacao_id
            WHERE i.empresa_id = @empresaId AND a.empresa_id = @empresaId AND i.estado = 'Concluida'
              AND a.tipo IN ('Duplicidade', 'ValorDivergente')
              AND a.data >= make_date(@ano, @mes, 1)
              AND a.data < make_date(@ano, @mes, 1) + interval '1 month'
            ORDER BY a.data, a.tipo, a.descricao
            """;
        return ListarAsync<AlertaLido>(sql, new { empresaId, ano, mes }, cancelamento);
    }

    private async Task<IReadOnlyList<T>> ListarAsync<T>(string sql, object parametros, CancellationToken cancelamento)
    {
        await using var conexao = await fonte.OpenConnectionAsync(cancelamento);
        var linhas = await conexao.QueryAsync<T>(new CommandDefinition(sql, parametros, cancellationToken: cancelamento));
        return linhas.AsList();
    }
}
