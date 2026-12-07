using System.Net.Http.Json;
using Conciliador.Api.Agendamento;
using Conciliador.Api.Contratos;
using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Tests.Apoio;
using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>Tarefas agendadas (RF16): relatório diário e limpeza das importações paradas.</summary>
[Collection("api")]
public sealed class AgendamentoTests : IDisposable
{
    private readonly FabricaDaApi _fabrica;
    private readonly HttpClient _cliente;

    public AgendamentoTests(FabricaDaApi fabrica)
    {
        _fabrica = fabrica;
        _fabrica.Motor.Restaurar();
        _fabrica.Fila.Restaurar();
        _cliente = fabrica.ClienteAdmin();
    }

    public void Dispose() => _fabrica.Fila.Restaurar();

    [Fact]
    public async Task Relatorio_conta_o_que_entrou_ontem_e_o_que_esta_em_aberto()
    {
        var (empresa, conta) = await EmpresaComConta();
        await Enviar(empresa, conta);

        // A tarefa roda "amanhã": a importação de agora entra como a do dia anterior.
        await RodarRelatorio(TimeSpan.FromDays(1));
        await RodarRelatorio(TimeSpan.FromDays(1)); // de novo: atualiza, não duplica

        var relatorios = await _cliente.GetFromJsonAsync<List<RelatorioDiarioResposta>>(
            $"/empresas/{empresa}/relatorios-diarios", Json.Opcoes);
        var relatorio = Assert.Single(relatorios!);
        Assert.Equal(1, relatorio.Importacoes);
        Assert.Equal(0, relatorio.Falhas);
        Assert.Equal(1, relatorio.AConfirmar);
        Assert.Equal(1, relatorio.PendentesExtrato);
        Assert.Equal(1, relatorio.PendentesLancamentos);
    }

    [Fact]
    public async Task Importacao_parada_ha_mais_de_duas_horas_vira_falha()
    {
        var (empresa, conta) = await EmpresaComConta();
        _fabrica.Fila.Ligada = true;
        var id = await Enviar(empresa, conta);

        await RodarLimpeza(TimeSpan.FromHours(1));
        var ainda = await Obter(empresa, id);
        await RodarLimpeza(TimeSpan.FromHours(3));
        var depois = await Obter(empresa, id);

        Assert.Equal(EstadoImportacao.NaFila, ainda.Estado);
        Assert.Equal(EstadoImportacao.Falhou, depois.Estado);
        Assert.Equal("O processamento demorou demais. Envie de novo.", depois.Erro);
    }

    [Fact]
    public async Task Com_o_agendamento_ligado_as_duas_tarefas_ficam_registradas()
    {
        await using var api = _fabrica.WithWebHostBuilder(builder => builder.UseSetting("Agendamento:Ligado", "true"));
        _ = api.CreateClient();

        using var conexao = api.Services.GetRequiredService<JobStorage>().GetConnection();
        var tarefas = conexao.GetRecurringJobs().ToDictionary(t => t.Id, t => t.Cron);

        Assert.Equal("0 9 * * *", tarefas[ConfiguracaoDoAgendamento.RelatorioDiario]);
        Assert.Equal("0 * * * *", tarefas[ConfiguracaoDoAgendamento.ImportacoesParadas]);
    }

    private async Task RodarRelatorio(TimeSpan noFuturo)
    {
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<ConciliadorDbContext>();
        await new TarefaRelatorioDiario(banco, new RelogioAdiantado(noFuturo)).ExecutarAsync(CancellationToken.None);
    }

    private async Task RodarLimpeza(TimeSpan noFuturo)
    {
        await using var escopo = _fabrica.Services.CreateAsyncScope();
        var banco = escopo.ServiceProvider.GetRequiredService<ConciliadorDbContext>();
        await new TarefaImportacoesParadas(banco, new RelogioAdiantado(noFuturo)).ExecutarAsync(CancellationToken.None);
    }

    private async Task<(Guid Empresa, Guid Conta)> EmpresaComConta()
    {
        var empresa = await _cliente.CriarEmpresa();
        var conta = await _cliente.CriarConta(empresa.Id);
        return (empresa.Id, conta.Id);
    }

    private async Task<Guid> Enviar(Guid empresa, Guid conta)
    {
        var resposta = await _cliente.PostAsync(
            $"/empresas/{empresa}/contas/{conta}/importacoes",
            DadosDeTeste.Formulario(conteudoExtrato: "OFX " + Guid.NewGuid()));
        resposta.EnsureSuccessStatusCode();
        return (await resposta.Content.ReadFromJsonAsync<ImportacaoResposta>(Json.Opcoes))!.Id;
    }

    private async Task<ImportacaoResposta> Obter(Guid empresa, Guid id) =>
        (await _cliente.GetFromJsonAsync<ImportacaoResposta>($"/empresas/{empresa}/importacoes/{id}", Json.Opcoes))!;

    private sealed class RelogioAdiantado(TimeSpan quanto) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + quanto;
    }
}
