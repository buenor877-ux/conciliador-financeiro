namespace Conciliador.Api.Servicos;

public static class Relogio
{
    /// <summary>
    /// Hora atual em UTC cortada nos microssegundos, a precisão do PostgreSQL.
    /// Assim o valor devolvido ao criar é igual ao que se lê depois do banco.
    /// </summary>
    public static DateTimeOffset Agora(this TimeProvider relogio)
    {
        var agora = relogio.GetUtcNow();
        return agora.AddTicks(-(agora.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
