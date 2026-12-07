using Hangfire;
using Hangfire.PostgreSql;

namespace Conciliador.Api.Agendamento;

/// <summary>
/// Hangfire: tarefas agendadas guardadas no próprio PostgreSQL (schema "hangfire").
/// Desligado por padrão; o Docker Compose liga com Agendamento:Ligado.
/// </summary>
public static class ConfiguracaoDoAgendamento
{
    public const string RelatorioDiario = "relatorio-diario";
    public const string ImportacoesParadas = "importacoes-paradas";

    public static IServiceCollection AddAgendamento(this IServiceCollection servicos, IConfiguration configuracao)
    {
        servicos.AddScoped<TarefaRelatorioDiario>();
        servicos.AddScoped<TarefaImportacoesParadas>();
        if (!configuracao.GetValue<bool>("Agendamento:Ligado"))
        {
            return servicos;
        }

        servicos.AddHangfire((provedor, hangfire) => hangfire.UsePostgreSqlStorage(banco => banco
            .UseNpgsqlConnection(provedor.GetRequiredService<IConfiguration>().GetConnectionString("Conciliador"))));
        servicos.AddHangfireServer(opcoes => opcoes.WorkerCount = 2);
        return servicos;
    }

    public static void AgendarTarefas(this WebApplication app)
    {
        if (!app.Configuration.GetValue<bool>("Agendamento:Ligado"))
        {
            return;
        }

        var agenda = app.Services.GetRequiredService<IRecurringJobManager>();
        // Horários em UTC: 09:00 UTC = 06:00 em Brasília.
        agenda.AddOrUpdate<TarefaRelatorioDiario>(
            RelatorioDiario, tarefa => tarefa.ExecutarAsync(CancellationToken.None), "0 9 * * *");
        agenda.AddOrUpdate<TarefaImportacoesParadas>(
            ImportacoesParadas, tarefa => tarefa.ExecutarAsync(CancellationToken.None), Cron.Hourly());
    }
}
