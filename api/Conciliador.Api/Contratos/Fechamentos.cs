namespace Conciliador.Api.Contratos;

/// <summary>Os números do mês. Saídas são negativas, como no extrato; resultado = entradas + saídas.</summary>
public sealed record TotaisDoMes(
    int Linhas,
    decimal Entradas,
    decimal Saidas,
    decimal Resultado,
    int Conciliadas,
    int AConfirmar,
    int SemParExtrato,
    int SemParLancamentos,
    int Alertas);

public sealed record ContaNoMes(string Conta, int Linhas, decimal Entradas, decimal Saidas, int SemPar);

/// <summary>Sugeridas: linhas cuja categoria veio do aprendizado e ainda não foi confirmada.</summary>
public sealed record CategoriaNoMes(string Categoria, int Linhas, decimal Entradas, decimal Saidas, int Sugeridas);

public sealed record MovimentoDoMes(
    DateOnly Data,
    string Conta,
    string Descricao,
    decimal Valor,
    string Situacao,
    string? Categoria,
    string? Origem,
    string? Lancamento);

public sealed record LancamentoDoMes(DateOnly Data, string Conta, string Descricao, decimal Valor);

public sealed record AlertaDoMes(
    string Tipo, DateOnly Data, string Conta, string Descricao, decimal Valor, string Mensagem);

/// <summary>O fechamento completo de um mês: é o que vira Excel e PDF.</summary>
public sealed record Fechamento(
    string Empresa,
    string Cnpj,
    string Mes,
    string GeradoEm,
    TotaisDoMes Resumo,
    IReadOnlyList<ContaNoMes> Contas,
    IReadOnlyList<CategoriaNoMes> Categorias,
    IReadOnlyList<MovimentoDoMes> Movimentos,
    IReadOnlyList<LancamentoDoMes> LancamentosSemPar,
    IReadOnlyList<AlertaDoMes> Alertas);

/// <summary>O que a tela mostra: os totais, sem as linhas.</summary>
public sealed record FechamentoResposta(
    string Mes,
    TotaisDoMes Resumo,
    IReadOnlyList<ContaNoMes> Contas,
    IReadOnlyList<CategoriaNoMes> Categorias);

/// <summary>Endereço do painel para abrir dentro da tela; nulo quando o painel não está disponível.</summary>
public sealed record PainelResposta(string? Endereco);
