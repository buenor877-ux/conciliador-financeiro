namespace Conciliador.Api.Fila;

public static class ConfiguracaoDaFila
{
    public static IServiceCollection AddFila(this IServiceCollection servicos, IConfiguration configuracao)
    {
        servicos.Configure<FilaOpcoes>(configuracao.GetSection("Fila"));
        servicos.AddSingleton<IFilaDeConciliacao, FilaRabbitMq>();
        servicos.AddScoped<ProcessadorDaFila>();
        servicos.AddHostedService<ConsumidorDaFila>();
        return servicos;
    }
}
