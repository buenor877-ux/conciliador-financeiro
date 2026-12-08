using Conciliador.Api.Contratos;
using Conciliador.Api.Motor;

namespace Conciliador.Api.Tests.Apoio;

/// <summary>Faz o papel do motor Python: devolve uma resposta pronta ou lança um erro.</summary>
public sealed class MotorFalso : IClienteMotor
{
    private Func<RespostaMotor> _comportamento = RespostaPadrao;

    public int Chamadas { get; private set; }

    public void Responder(RespostaMotor resposta) => _comportamento = () => resposta;

    public void Falhar(Exception erro) => _comportamento = () => throw erro;

    public void Restaurar()
    {
        _comportamento = RespostaPadrao;
        Categorizar = NenhumaSugestao;
        PedidosDeCategorias.Clear();
        Fechamentos.Clear();
        PedidosDeExplicacao.Clear();
    }

    /// <summary>O que o motor falso responde em /categorizar.</summary>
    public Func<PedidoDeCategorias, IReadOnlyList<SugestaoDoMotor>> Categorizar { get; set; } = NenhumaSugestao;

    public List<PedidoDeCategorias> PedidosDeCategorias { get; } = [];

    /// <summary>Os "bytes da planilha" que o motor falso devolve.</summary>
    public static readonly byte[] Planilha = "PK-planilha-de-teste"u8.ToArray();

    public List<Fechamento> Fechamentos { get; } = [];

    public Task<byte[]> PlanilhaDoFechamentoAsync(Fechamento fechamento, CancellationToken cancelamento)
    {
        Fechamentos.Add(fechamento);
        _ = _comportamento(); // Falhar(...) vale também para a planilha
        return Task.FromResult(Planilha);
    }

    public List<PedidoDeExplicacao> PedidosDeExplicacao { get; } = [];

    public Task<ExplicacaoDoMotor> ExplicarAsync(PedidoDeExplicacao pedido, CancellationToken cancelamento)
    {
        PedidosDeExplicacao.Add(pedido);
        _ = _comportamento(); // Falhar(...) vale também para o assistente
        return Task.FromResult(new ExplicacaoDoMotor("Confira a tarifa no banco.", "Situação: ...", false));
    }

    private static IReadOnlyList<SugestaoDoMotor> NenhumaSugestao(PedidoDeCategorias pedido) => [];

    public Task<IReadOnlyList<SugestaoDoMotor>> CategorizarAsync(
        PedidoDeCategorias pedido, CancellationToken cancelamento)
    {
        PedidosDeCategorias.Add(pedido);
        return Task.FromResult(Categorizar(pedido));
    }

    public Task<RespostaMotor> ConciliarAsync(
        ArquivoEnviado extrato, ArquivoEnviado lancamentos, ParametrosConciliacao parametros, CancellationToken cancelamento)
    {
        Chamadas++;
        return Task.FromResult(_comportamento());
    }

    /// <summary>
    /// 3 movimentos e 3 lançamentos: 1 par exato, 1 provável,
    /// 1 tarifa sem lançamento e 1 recebimento que não ocorreu.
    /// </summary>
    public static RespostaMotor RespostaPadrao()
    {
        var dia = new DateOnly(2026, 11, 5);
        return new RespostaMotor(
            new ResumoMotor(3, 3, 1, 1, 1, 1, 2, 0.6667m),
            [
                new ParMotor("exato", "E1", "L1", 100.0m),
                new ParMotor("provavel", "E2", "L2", 87.5m),
            ],
            [
                new AlertaMotor("sem_lancamento", "Movimento no extrato sem lançamento no financeiro.",
                    "E3", null, dia, -49.90m, null, "TARIFA PACOTE"),
                new AlertaMotor("sem_movimento", "Lançamento sem movimento no extrato: não ocorreu?",
                    null, "L3", dia, 800.00m, null, "Recebimento cliente Ana"),
            ],
            [
                new LinhaMotor("E1", dia, 1500.00m, "PIX REC JOAO"),
                new LinhaMotor("E2", dia.AddDays(1), -1993.14m, "PIX ENV LOPES SA"),
                new LinhaMotor("E3", dia, -49.90m, "TARIFA PACOTE"),
            ],
            [
                new LinhaMotor("L1", dia, 1500.00m, "Recebimento João"),
                new LinhaMotor("L2", dia, -1993.14m, "Pagamento Lopes S.A."),
                new LinhaMotor("L3", dia, 800.00m, "Recebimento cliente Ana"),
            ]);
    }
}
