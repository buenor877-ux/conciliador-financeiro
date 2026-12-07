using Conciliador.Api.Dominio;
using Conciliador.Api.Motor;

namespace Conciliador.Api.Servicos;

/// <summary>
/// Transforma a resposta do motor nas linhas do banco. Usado nos dois caminhos:
/// a resposta HTTP (arquivo pequeno) e o resultado que volta pela fila (arquivo grande).
/// </summary>
public static class MontadorDeImportacao
{
    /// <summary>
    /// Preenche o resumo da importação e devolve movimentos, lançamentos, pares e alertas para gravar.
    /// </summary>
    public static IReadOnlyList<object> Preencher(Importacao importacao, RespostaMotor resposta, DateTimeOffset agora)
    {
        var empresaId = importacao.EmpresaId;
        importacao.TotalMovimentos = resposta.Resumo.MovimentosExtrato;
        importacao.TotalLancamentos = resposta.Resumo.Lancamentos;
        importacao.Exatos = resposta.Resumo.Exatos;
        importacao.Provaveis = resposta.Resumo.Provaveis;
        importacao.PendentesExtrato = resposta.Resumo.PendentesExtrato;
        importacao.PendentesLancamentos = resposta.Resumo.PendentesLancamentos;
        importacao.TotalAlertas = resposta.Resumo.Alertas;
        importacao.TaxaAutomatica = resposta.Resumo.TaxaAutomatica;

        // O motor identifica as linhas pelo id do arquivo; o banco usa Guid.
        // Os dicionários traduzem um para o outro.
        var movimentos = resposta.Movimentos.ToDictionary(
            m => m.Id,
            m => new Movimento
            {
                EmpresaId = empresaId,
                ImportacaoId = importacao.Id,
                IdExterno = m.Id,
                Data = m.Data,
                Valor = m.Valor,
                Descricao = Cortar(m.Descricao, 500),
            });
        var lancamentos = resposta.Lancamentos.ToDictionary(
            l => l.Id,
            l => new Lancamento
            {
                EmpresaId = empresaId,
                ImportacaoId = importacao.Id,
                IdExterno = l.Id,
                Data = l.Data,
                Valor = l.Valor,
                Descricao = Cortar(l.Descricao, 500),
            });
        var pares = resposta.Pares.Select(p =>
        {
            var exato = p.Nivel == "exato";
            return new Conciliacao
            {
                EmpresaId = empresaId,
                ImportacaoId = importacao.Id,
                MovimentoId = Buscar(movimentos, p.ExtratoId).Id,
                LancamentoId = Buscar(lancamentos, p.LancamentoId).Id,
                Nivel = exato ? NivelConciliacao.Exato : NivelConciliacao.Provavel,
                Situacao = exato ? SituacaoConciliacao.Conciliada : SituacaoConciliacao.Sugerida,
                Similaridade = p.Similaridade,
                CriadaEm = agora,
            };
        }).ToList();
        var alertas = resposta.Alertas.Select(a => new Alerta
        {
            EmpresaId = empresaId,
            ImportacaoId = importacao.Id,
            Tipo = TipoDoAlerta(a.Tipo),
            Mensagem = Cortar(a.Mensagem, 300),
            MovimentoId = a.ExtratoId is null ? null : Buscar(movimentos, a.ExtratoId).Id,
            LancamentoId = a.LancamentoId is null ? null : Buscar(lancamentos, a.LancamentoId).Id,
            Data = a.Data,
            Valor = a.Valor,
            ValorLancamento = a.ValorLancamento,
            Descricao = Cortar(a.Descricao, 500),
        }).ToList();

        return [.. movimentos.Values, .. lancamentos.Values, .. pares, .. alertas];
    }

    public static string Cortar(string texto, int tamanho) => texto.Length <= tamanho ? texto : texto[..tamanho];

    private static T Buscar<T>(Dictionary<string, T> linhas, string id) =>
        linhas.TryGetValue(id, out var linha)
            ? linha
            : throw new MotorIndisponivelException($"Resposta do motor cita a linha '{id}', que não veio na lista.");

    private static TipoAlerta TipoDoAlerta(string tipo) => tipo switch
    {
        "duplicidade" => TipoAlerta.Duplicidade,
        "sem_lancamento" => TipoAlerta.SemLancamento,
        "sem_movimento" => TipoAlerta.SemMovimento,
        "valor_divergente" => TipoAlerta.ValorDivergente,
        _ => throw new MotorIndisponivelException($"Tipo de alerta desconhecido: '{tipo}'."),
    };
}
