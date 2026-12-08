using System.Net;
using Conciliador.Tela.Cliente;

namespace Conciliador.Tela.Tests.Apoio;

/// <summary>
/// Faz o papel da API nos testes da tela: guarda os dados na memória e anota o que a tela pediu.
/// Assim o teste confere o que a tela MOSTRA e o que ela MANDA, sem banco e sem rede.
/// </summary>
public sealed class ApiFalsa : IClienteDaApi
{
    public static readonly Guid EmpresaId = Guid.Parse("01900000-0000-7000-8000-000000000001");
    public static readonly Guid ContaId = Guid.Parse("01900000-0000-7000-8000-000000000002");
    public static readonly Guid ImportacaoId = Guid.Parse("01900000-0000-7000-8000-000000000003");

    private static readonly DateOnly Dia = new(2026, 11, 5);

    /// <summary>Se preenchido, toda chamada lança este erro (ex.: 401 para simular sessão vencida).</summary>
    public ErroDaApi? FalharCom { get; set; }

    /// <summary>Senha aceita no login falso.</summary>
    public string SenhaCerta { get; set; } = "SenhaCerta123";

    public string PerfilDoLogin { get; set; } = Perfis.Analista;

    public List<string> Chamadas { get; } = [];

    public List<Empresa> Empresas { get; } = [new(EmpresaId, "Padaria Aurora", "11444777000161", DateTimeOffset.UnixEpoch)];

    public List<Conta> Contas { get; } = [new(ContaId, EmpresaId, "341", "1234", "56789-0", "Movimento", DateTimeOffset.UnixEpoch)];

    public List<Importacao> Importacoes { get; } =
    [
        new(ImportacaoId, EmpresaId, ContaId, "extrato.ofx", "lancamentos.xlsx", 3, 60,
            new Resumo(4, 4, 1, 1, 2, 2, 2, 0.5m), DateTimeOffset.UnixEpoch),
    ];

    public static readonly Guid ParExato = Guid.Parse("01900000-0000-7000-8000-0000000000a1");
    public static readonly Guid ParProvavel = Guid.Parse("01900000-0000-7000-8000-0000000000a2");
    public static readonly Guid MovimentoTarifa = Guid.Parse("01900000-0000-7000-8000-0000000000b1");
    public static readonly Guid MovimentoJuros = Guid.Parse("01900000-0000-7000-8000-0000000000b2");
    public static readonly Guid LancamentoAna = Guid.Parse("01900000-0000-7000-8000-0000000000c1");
    public static readonly Guid LancamentoJuros = Guid.Parse("01900000-0000-7000-8000-0000000000c2");

    public List<Par> Pares { get; } =
    [
        new(ParExato, Nivel.Exato, Situacao.Conciliada, 100, 1500m, Dia, "PIX REC JOAO", Dia, "Recebimento João",
            1500m, Guid.NewGuid(), Guid.NewGuid()),
        new(ParProvavel, Nivel.Provavel, Situacao.Sugerida, 87.5m, -1993.14m, Dia.AddDays(1), "PIX ENV LOPES SA", Dia,
            "Pagamento Lopes S.A.", -1993.14m, Guid.NewGuid(), Guid.NewGuid()),
    ];

    public List<Pendencia> Pendencias { get; } =
    [
        new(Pendencia.DoExtrato, MovimentoTarifa, "E3", Dia, -49.90m, "TARIFA PACOTE"),
        new(Pendencia.DoExtrato, MovimentoJuros, "E4", Dia, -105.30m, "PAGTO BOLETO ENERGIA"),
        new(Pendencia.DosLancamentos, LancamentoAna, "L3", Dia, 800m, "Recebimento cliente Ana"),
        new(Pendencia.DosLancamentos, LancamentoJuros, "L4", Dia, -100m, "Conta de energia"),
    ];

    public List<Alerta> Alertas { get; } =
    [
        new(Guid.NewGuid(), TipoAlerta.SemLancamento, "Movimento sem lançamento.", MovimentoTarifa, null, Dia, -49.90m,
            null, "TARIFA PACOTE", false),
        new(Guid.NewGuid(), TipoAlerta.SemMovimento, "Lançamento sem movimento.", null, LancamentoAna, Dia, 800m,
            null, "Recebimento cliente Ana", true),
    ];

    public Task<Sessao> EntrarAsync(string email, string senha, CancellationToken cancelamento = default)
    {
        Anotar($"entrar {email}");
        return senha == SenhaCerta
            ? Task.FromResult(new Sessao("token-falso", DateTimeOffset.UtcNow.AddHours(1), PerfilDoLogin, "Ana Teste"))
            : throw new ErroDaApi(HttpStatusCode.Unauthorized, "E-mail ou senha incorretos.", new Dictionary<string, string[]>());
    }

    public Task<Eu> EuAsync(CancellationToken cancelamento = default) =>
        Responder("eu", new Eu(Guid.NewGuid(), "Ana Teste", "ana@teste.local", PerfilDoLogin, Empresas));

    public Task TrocarSenhaAsync(string senhaAtual, string novaSenha, CancellationToken cancelamento = default) =>
        Responder($"senha {senhaAtual}->{novaSenha}", true);

    public async Task<IReadOnlyList<Empresa>> EmpresasAsync(CancellationToken cancelamento = default) =>
        await Responder("empresas", Empresas.ToList());

    public Task<Empresa> EmpresaAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        Responder($"empresa {empresaId}", Empresas.Single(e => e.Id == empresaId));

    public Task<Empresa> CriarEmpresaAsync(string nome, string cnpj, CancellationToken cancelamento = default)
    {
        var empresa = new Empresa(Guid.NewGuid(), nome, cnpj, DateTimeOffset.UtcNow);
        return Responder($"criar empresa {nome} {cnpj}", empresa, () => Empresas.Add(empresa));
    }

    public async Task<IReadOnlyList<Conta>> ContasAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Responder("contas", Contas.ToList());

    public Task<Conta> CriarContaAsync(Guid empresaId, NovaConta conta, CancellationToken cancelamento = default)
    {
        var criada = new Conta(Guid.NewGuid(), empresaId, conta.Banco, conta.Agencia, conta.Numero, conta.Apelido, DateTimeOffset.UtcNow);
        return Responder($"criar conta {conta.Banco} {conta.Agencia} {conta.Numero}", criada, () => Contas.Add(criada));
    }

    public async Task<IReadOnlyList<Importacao>> ImportacoesAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Responder("importacoes", Importacoes.ToList());

    public Task<Importacao> ImportacaoAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        Responder("importacao", Importacoes.Single(i => i.Id == importacaoId));

    public async Task<Importacao> ImportarAsync(
        Guid empresaId,
        Guid contaId,
        ArquivoParaEnvio extrato,
        ArquivoParaEnvio lancamentos,
        int diasTolerancia,
        decimal similaridadeMinima,
        CancellationToken cancelamento = default)
    {
        using var leitor = new StreamReader(extrato.Conteudo);
        var conteudo = await leitor.ReadToEndAsync(cancelamento);
        return await Responder(
            $"importar {contaId} {extrato.Nome}({conteudo}) {lancamentos.Nome} {diasTolerancia} {similaridadeMinima}",
            Importacoes[0]);
    }

    public async Task<IReadOnlyList<Par>> ParesAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Responder("pares", Pares.ToList());

    public async Task<IReadOnlyList<Pendencia>> PendenciasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Responder("pendencias", Pendencias.ToList());

    public async Task<IReadOnlyList<Alerta>> AlertasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Responder("alertas", Alertas.ToList());

    public ExplicacaoDaIa Explicacao { get; set; } =
        new("Provavelmente é a tarifa do pacote do banco.", "Descrição: \"TARIFA PACOTE\"", false);

    public async Task<ExplicacaoDaIa> ExplicarAlertaAsync(
        Guid empresaId, Guid importacaoId, Guid alertaId, CancellationToken cancelamento = default) =>
        await Responder($"explicar {alertaId}", Explicacao);

    public Task ConfirmarAsync(Guid empresaId, Guid importacaoId, Guid parId, CancellationToken cancelamento = default) =>
        Responder($"confirmar {parId}", true, () =>
        {
            var indice = Pares.FindIndex(p => p.Id == parId);
            Pares[indice] = Pares[indice] with { Situacao = Situacao.Conciliada };
        });

    public Task<ConfirmacaoEmLote> ConfirmarTodasAsync(Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default)
    {
        var sugeridos = Pares.Count(p => p.Situacao == Situacao.Sugerida);
        return Responder("confirmar todas", new ConfirmacaoEmLote(sugeridos), () =>
        {
            for (var i = 0; i < Pares.Count; i++)
            {
                Pares[i] = Pares[i] with { Situacao = Situacao.Conciliada };
            }
        });
    }

    public List<RelatorioDiario> Relatorios { get; } = [];

    public async Task<IReadOnlyList<RelatorioDiario>> RelatoriosAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Responder("relatorios", Relatorios.ToList());

    public Task DesfazerAsync(Guid empresaId, Guid importacaoId, Guid parId, CancellationToken cancelamento = default) =>
        Responder($"desfazer {parId}", true, () => Pares.RemoveAll(p => p.Id == parId));

    public Task<Par> ConciliarAMaoAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid lancamentoId, CancellationToken cancelamento = default)
    {
        var movimento = Pendencias.Single(p => p.Id == movimentoId);
        var lancamento = Pendencias.Single(p => p.Id == lancamentoId);
        var par = new Par(Guid.NewGuid(), Nivel.Manual, Situacao.Conciliada, 0, movimento.Valor, movimento.Data,
            movimento.Descricao, lancamento.Data, lancamento.Descricao, lancamento.Valor, movimentoId, lancamentoId);
        return Responder($"manual {movimentoId} {lancamentoId}", par, () =>
        {
            Pares.Add(par);
            Pendencias.Remove(movimento);
            Pendencias.Remove(lancamento);
        });
    }

    public static readonly Guid CategoriaTarifas = Guid.Parse("01900000-0000-7000-8000-0000000000d1");
    public static readonly Guid CategoriaOutras = Guid.Parse("01900000-0000-7000-8000-0000000000d2");

    public List<Categoria> Categorias { get; } = [new(CategoriaOutras, "Outras"), new(CategoriaTarifas, "Tarifas bancárias")];

    public List<Regra> Regras { get; } = [];

    public List<MovimentoCategorizado> Movimentos { get; } =
    [
        new(MovimentoTarifa, Dia, -49.90m, "TARIFA PACOTE", null, null, null, null),
        new(MovimentoJuros, Dia, -105.30m, "PAGTO BOLETO ENERGIA", CategoriaOutras, "Outras", OrigemCategoria.Sugestao, 82.4m),
    ];

    public ResultadoDaCategorizacao Resultado { get; set; } = new(0, 1, false);

    public async Task<IReadOnlyList<Categoria>> CategoriasAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Responder("categorias", Categorias.ToList());

    public Task<Categoria> CriarCategoriaAsync(Guid empresaId, string nome, CancellationToken cancelamento = default)
    {
        var categoria = new Categoria(Guid.NewGuid(), nome);
        return Responder($"criar categoria {nome}", categoria, () => Categorias.Add(categoria));
    }

    public async Task<IReadOnlyList<Regra>> RegrasAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        await Responder("regras", Regras.ToList());

    public Task<Regra> CriarRegraAsync(Guid empresaId, string texto, Guid categoriaId, CancellationToken cancelamento = default)
    {
        var regra = new Regra(Guid.NewGuid(), texto, categoriaId, Categorias.Single(c => c.Id == categoriaId).Nome);
        return Responder($"criar regra {texto} {categoriaId}", regra, () => Regras.Add(regra));
    }

    public Task RemoverRegraAsync(Guid empresaId, Guid regraId, CancellationToken cancelamento = default) =>
        Responder($"remover regra {regraId}", true, () => Regras.RemoveAll(r => r.Id == regraId));

    public async Task<IReadOnlyList<MovimentoCategorizado>> MovimentosAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        await Responder("movimentos", Movimentos.ToList());

    public Task<ResultadoDaCategorizacao> CategorizarAsync(
        Guid empresaId, Guid importacaoId, CancellationToken cancelamento = default) =>
        Responder("categorizar", Resultado);

    public Task<ResultadoDaCategorizacao> DefinirCategoriaAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, Guid categoriaId, CancellationToken cancelamento = default) =>
        Responder($"categoria {movimentoId} {categoriaId}", Resultado, () =>
        {
            var indice = Movimentos.FindIndex(m => m.MovimentoId == movimentoId);
            Movimentos[indice] = Movimentos[indice] with
            {
                CategoriaId = categoriaId,
                Categoria = Categorias.Single(c => c.Id == categoriaId).Nome,
                Origem = OrigemCategoria.Manual,
                Confianca = null,
            };
        });

    public Task<ResultadoDaCategorizacao> LimparCategoriaAsync(
        Guid empresaId, Guid importacaoId, Guid movimentoId, CancellationToken cancelamento = default) =>
        Responder($"limpar categoria {movimentoId}", Resultado);

    public List<string> Meses { get; } = ["2026-11", "2026-10"];

    public string? EnderecoDoPainel { get; set; } = "http://metabase.teste/embed/dashboard/token";

    public async Task<IReadOnlyList<string>> MesesDoFechamentoAsync(
        Guid empresaId, CancellationToken cancelamento = default) =>
        await Responder("meses", Meses.ToList());

    public Task<FechamentoDoMes> FechamentoAsync(Guid empresaId, string mes, CancellationToken cancelamento = default) =>
        Responder($"fechamento {mes}", new FechamentoDoMes(
            mes,
            new TotaisDoMes(3, 1500m, -2043.04m, -543.04m, 1, 1, 1, 1, 0),
            [new ContaNoMes("Movimento", 3, 1500m, -2043.04m, 1)],
            [new CategoriaNoMes("Tarifas bancárias", 1, 0m, -49.90m, 0)]));

    public Task<byte[]> BaixarFechamentoAsync(
        Guid empresaId, string mes, string formato, CancellationToken cancelamento = default) =>
        Responder($"baixar {formato} {mes}", new byte[] { 1, 2, 3 });

    public Task<LinkDoPainel> PainelAsync(Guid empresaId, CancellationToken cancelamento = default) =>
        Responder("painel", new LinkDoPainel(EnderecoDoPainel));

    private void Anotar(string chamada) => Chamadas.Add(chamada);

    private Task<T> Responder<T>(string chamada, T resposta, Action? efeito = null)
    {
        Anotar(chamada);
        if (FalharCom is not null)
        {
            throw FalharCom;
        }

        efeito?.Invoke();
        return Task.FromResult(resposta);
    }
}
