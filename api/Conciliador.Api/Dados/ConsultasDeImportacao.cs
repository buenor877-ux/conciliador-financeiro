using Conciliador.Api.Contratos;
using Dapper;
using Npgsql;

namespace Conciliador.Api.Dados;

/// <summary>
/// Consultas de leitura escritas em SQL e executadas com Dapper (ADR 0006).
/// O EF Core cuida de gravar; o Dapper cuida de relatórios com JOIN, onde o SQL à mão é mais claro e rápido.
/// Toda consulta filtra por empresa_id (RNF02).
/// O Dapper liga cada coluna ao parâmetro do record pelo nome e pela ordem:
/// por isso os apelidos sem "_" no SQL (data_extrato AS dataextrato).
/// </summary>
public sealed class ConsultasDeImportacao(NpgsqlDataSource fonte)
{
    public async Task<IReadOnlyList<ConciliacaoLinha>> ConciliacoesAsync(Guid empresaId, Guid importacaoId)
    {
        const string sql = """
            SELECT c.id, c.nivel, c.situacao, c.similaridade, m.valor,
                   m.data AS dataextrato,    m.descricao AS descricaoextrato,
                   l.data AS datalancamento, l.descricao AS descricaolancamento,
                   l.valor AS valorlancamento, c.movimento_id AS movimentoid, c.lancamento_id AS lancamentoid
            FROM conciliacoes c
            JOIN movimentos  m ON m.id = c.movimento_id
            JOIN lancamentos l ON l.id = c.lancamento_id
            WHERE c.empresa_id = @empresaId AND c.importacao_id = @importacaoId
            ORDER BY m.data, m.id_externo
            """;
        await using var conexao = await fonte.OpenConnectionAsync();
        var linhas = await conexao.QueryAsync<ConciliacaoLinha>(sql, new { empresaId, importacaoId });
        return linhas.AsList();
    }

    /// <summary>Linhas do extrato com a categoria de cada uma (nula quando não há).</summary>
    public async Task<IReadOnlyList<MovimentoCategorizado>> MovimentosCategorizadosAsync(Guid empresaId, Guid importacaoId)
    {
        const string sql = """
            SELECT m.id AS movimentoid, m.data, m.valor, m.descricao,
                   k.categoria_id AS categoriaid, c.nome AS categoria, k.origem, k.confianca
            FROM movimentos m
            LEFT JOIN categorizacoes k ON k.movimento_id = m.id
            LEFT JOIN categorias c ON c.id = k.categoria_id
            WHERE m.empresa_id = @empresaId AND m.importacao_id = @importacaoId
            ORDER BY m.data, m.id_externo
            """;
        await using var conexao = await fonte.OpenConnectionAsync();
        var linhas = await conexao.QueryAsync<MovimentoCategorizado>(sql, new { empresaId, importacaoId });
        return linhas.AsList();
    }

    /// <summary>Movimentos e lançamentos que ficaram sem par.</summary>
    public async Task<IReadOnlyList<PendenciaLinha>> PendenciasAsync(Guid empresaId, Guid importacaoId)
    {
        const string sql = """
            SELECT 'extrato' AS origem, m.id, m.id_externo AS idexterno, m.data, m.valor, m.descricao
            FROM movimentos m
            WHERE m.empresa_id = @empresaId AND m.importacao_id = @importacaoId
              AND NOT EXISTS (SELECT 1 FROM conciliacoes c WHERE c.movimento_id = m.id)
            UNION ALL
            SELECT 'lancamentos' AS origem, l.id, l.id_externo AS idexterno, l.data, l.valor, l.descricao
            FROM lancamentos l
            WHERE l.empresa_id = @empresaId AND l.importacao_id = @importacaoId
              AND NOT EXISTS (SELECT 1 FROM conciliacoes c WHERE c.lancamento_id = l.id)
            ORDER BY origem, data, idexterno
            """;
        await using var conexao = await fonte.OpenConnectionAsync();
        var linhas = await conexao.QueryAsync<PendenciaLinha>(sql, new { empresaId, importacaoId });
        return linhas.AsList();
    }
}
