namespace Conciliador.Tela.Cliente;

// O formato do JSON que a API devolve, visto do lado da tela.
// Os testes de contrato (Conciliador.Api.Tests/Integracao/ContratoDaTelaTests.cs) chamam a API de verdade
// com estas classes: se a API mudar um campo, o teste quebra antes de a tela quebrar.

public sealed record Sessao(string Token, DateTimeOffset ExpiraEm, string Perfil, string Nome);

public sealed record Eu(Guid Id, string Nome, string Email, string Perfil, IReadOnlyList<Empresa> Empresas);

public sealed record Empresa(Guid Id, string Nome, string Cnpj, DateTimeOffset CriadaEm);

public sealed record Conta(
    Guid Id, Guid EmpresaId, string Banco, string Agencia, string Numero, string? Apelido, DateTimeOffset CriadaEm)
{
    public string Descricao => $"{Banco} · ag. {Agencia} · c/c {Numero}" + (Apelido is null ? "" : $" ({Apelido})");
}

public sealed record NovaConta(string Banco, string Agencia, string Numero, string? Apelido);

public sealed record Resumo(
    int Movimentos,
    int Lancamentos,
    int Exatos,
    int Provaveis,
    int PendentesExtrato,
    int PendentesLancamentos,
    int Alertas,
    decimal TaxaAutomatica);

public sealed record Importacao(
    Guid Id,
    Guid EmpresaId,
    Guid ContaBancariaId,
    string ArquivoExtrato,
    string ArquivoLancamentos,
    int DiasTolerancia,
    decimal SimilaridadeMinima,
    Resumo Resumo,
    DateTimeOffset CriadaEm,
    EstadoImportacao Estado = EstadoImportacao.Concluida,
    string? Erro = null);

/// <summary>Arquivos grandes passam pela fila: NaFila até o motor responder.</summary>
public enum EstadoImportacao
{
    Concluida,
    NaFila,
    Falhou,
}

public sealed record ConfirmacaoEmLote(int Confirmadas);

public sealed record RelatorioDiario(
    DateOnly Dia,
    int Importacoes,
    int Falhas,
    int AConfirmar,
    int PendentesExtrato,
    int PendentesLancamentos,
    DateTimeOffset GeradoEm);

public enum Nivel
{
    Exato,
    Provavel,
    Manual,
}

public enum Situacao
{
    Conciliada,
    Sugerida,
}

public sealed record Par(
    Guid Id,
    Nivel Nivel,
    Situacao Situacao,
    decimal Similaridade,
    decimal Valor,
    DateOnly DataExtrato,
    string DescricaoExtrato,
    DateOnly DataLancamento,
    string DescricaoLancamento,
    decimal ValorLancamento,
    Guid MovimentoId,
    Guid LancamentoId)
{
    public decimal Diferenca => Valor - ValorLancamento;
}

public sealed record Pendencia(string Origem, Guid Id, string IdExterno, DateOnly Data, decimal Valor, string Descricao)
{
    public const string DoExtrato = "extrato";
    public const string DosLancamentos = "lancamentos";

    public bool EhDoExtrato => Origem == DoExtrato;
}

public enum TipoAlerta
{
    Duplicidade,
    SemLancamento,
    SemMovimento,
    ValorDivergente,
}

public sealed record Alerta(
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

/// <summary>Resposta do assistente: o texto da IA e exatamente o que saiu para ela.</summary>
public sealed record ExplicacaoDaIa(string Explicacao, string EnviadoParaIa, bool EtiquetaAlterada);

public sealed record Categoria(Guid Id, string Nome);

public sealed record Regra(Guid Id, string Texto, Guid CategoriaId, string Categoria);

public enum OrigemCategoria
{
    Manual,
    Regra,
    Sugestao,
}

public sealed record MovimentoCategorizado(
    Guid MovimentoId,
    DateOnly Data,
    decimal Valor,
    string Descricao,
    Guid? CategoriaId,
    string? Categoria,
    OrigemCategoria? Origem,
    decimal? Confianca);

public sealed record ResultadoDaCategorizacao(int PorRegra, int Sugeridas, bool SugestoesIndisponiveis);

/// <summary>Arquivo escolhido na tela para enviar à API.</summary>
public sealed record ArquivoParaEnvio(string Nome, Stream Conteudo);

/// <summary>Os perfis do sistema, com o que cada um pode fazer na tela.</summary>
public static class Perfis
{
    public const string Administrador = "Administrador";
    public const string Analista = "Analista";
    public const string Leitor = "Leitor";

    public static bool PodeEditar(string? perfil) => perfil is Administrador or Analista;
}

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

public sealed record CategoriaNoMes(string Categoria, int Linhas, decimal Entradas, decimal Saidas, int Sugeridas);

public sealed record FechamentoDoMes(
    string Mes, TotaisDoMes Resumo, IReadOnlyList<ContaNoMes> Contas, IReadOnlyList<CategoriaNoMes> Categorias);

/// <summary>Link do painel do Metabase; nulo quando não está disponível.</summary>
public sealed record LinkDoPainel(string? Endereco);
