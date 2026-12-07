using System.Text.Json.Serialization;
using Conciliador.Api.Dominio;

namespace Conciliador.Api.Contratos;

/// <summary>Formulário multipart de POST .../importacoes.</summary>
public sealed class NovaImportacao
{
    /// <summary>Extrato do banco (.ofx ou .csv).</summary>
    public IFormFile? Extrato { get; init; }

    /// <summary>Lançamentos do financeiro (.xlsx ou .csv).</summary>
    public IFormFile? Lancamentos { get; init; }

    /// <summary>Diferença máxima de dias para o nível provável (0 a 15).</summary>
    public int DiasTolerancia { get; init; } = 3;

    /// <summary>Nota mínima de 0 a 100 de semelhança entre as descrições.</summary>
    public decimal SimilaridadeMinima { get; init; } = 60;
}

public sealed record ResumoResposta(
    int Movimentos,
    int Lancamentos,
    int Exatos,
    int Provaveis,
    int PendentesExtrato,
    int PendentesLancamentos,
    int Alertas,
    decimal TaxaAutomatica);

public sealed record ImportacaoResposta(
    Guid Id,
    Guid EmpresaId,
    Guid ContaBancariaId,
    string ArquivoExtrato,
    string ArquivoLancamentos,
    int DiasTolerancia,
    decimal SimilaridadeMinima,
    ResumoResposta Resumo,
    DateTimeOffset CriadaEm,
    EstadoImportacao Estado,
    string? Erro)
{
    public static ImportacaoResposta De(Importacao i) => new(
        i.Id, i.EmpresaId, i.ContaBancariaId, i.ArquivoExtrato, i.ArquivoLancamentos,
        i.DiasTolerancia, i.SimilaridadeMinima,
        new ResumoResposta(
            i.TotalMovimentos, i.TotalLancamentos, i.Exatos, i.Provaveis,
            i.PendentesExtrato, i.PendentesLancamentos, i.TotalAlertas, i.TaxaAutomatica),
        i.CriadaEm,
        i.Estado,
        i.Erro);
}

public sealed record RelatorioDiarioResposta(
    DateOnly Dia,
    int Importacoes,
    int Falhas,
    int AConfirmar,
    int PendentesExtrato,
    int PendentesLancamentos,
    DateTimeOffset GeradoEm);

public sealed record AlertaResposta(
    Guid Id,
    TipoAlerta Tipo,
    string Mensagem,
    Guid? MovimentoId,
    Guid? LancamentoId,
    DateOnly Data,
    decimal Valor,
    decimal? ValorLancamento,
    string Descricao,
    bool Resolvido);

// Linhas das consultas feitas com Dapper (Dados/ConsultasDeImportacao.cs).
// A ordem dos parâmetros é a mesma das colunas do SELECT.

public sealed record ConciliacaoLinha(
    Guid Id,
    string Nivel,
    string Situacao,
    decimal Similaridade,
    decimal Valor,
    DateOnly DataExtrato,
    string DescricaoExtrato,
    DateOnly DataLancamento,
    string DescricaoLancamento,
    decimal ValorLancamento,
    Guid MovimentoId,
    Guid LancamentoId);

/// <summary>Par feito à mão: um movimento do extrato com um lançamento do financeiro (RF08).</summary>
/// <remarks>Os dois ids são obrigatórios no JSON: sem eles a API responde 400, em vez de usar um id vazio.</remarks>
public sealed record NovaConciliacaoManual(
    [property: JsonRequired] Guid MovimentoId,
    [property: JsonRequired] Guid LancamentoId);

public sealed record ConfirmacaoEmLote(int Confirmadas);

public sealed record PendenciaLinha(string Origem, Guid Id, string IdExterno, DateOnly Data, decimal Valor, string Descricao);
