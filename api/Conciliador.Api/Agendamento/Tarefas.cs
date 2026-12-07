using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Servicos;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Agendamento;

/// <summary>Relatório diário de cada empresa. Rodar de novo no mesmo dia atualiza o relatório.</summary>
public sealed class TarefaRelatorioDiario(ConciliadorDbContext banco, TimeProvider relogio)
{
    /// <summary>Brasília não tem horário de verão desde 2019: o deslocamento é fixo.</summary>
    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);

    public async Task ExecutarAsync(CancellationToken cancelamento)
    {
        var agora = relogio.Agora();
        var dia = DateOnly.FromDateTime(agora.ToOffset(Brasilia).DateTime).AddDays(-1);
        var inicio = new DateTimeOffset(dia.ToDateTime(TimeOnly.MinValue), Brasilia).ToUniversalTime();
        var fim = inicio.AddDays(1);

        var empresas = await banco.Empresas.Select(e => e.Id).ToListAsync(cancelamento);
        foreach (var empresaId in empresas)
        {
            var relatorio = await banco.RelatoriosDiarios.FirstOrDefaultAsync(
                r => r.EmpresaId == empresaId && r.Dia == dia, cancelamento);
            if (relatorio is null)
            {
                relatorio = new RelatorioDiario { EmpresaId = empresaId, Dia = dia };
                banco.RelatoriosDiarios.Add(relatorio);
            }

            var doDia = banco.Importacoes.Where(
                i => i.EmpresaId == empresaId && i.CriadaEm >= inicio && i.CriadaEm < fim);
            relatorio.Importacoes = await doDia.CountAsync(cancelamento);
            relatorio.Falhas = await doDia.CountAsync(i => i.Estado == EstadoImportacao.Falhou, cancelamento);
            relatorio.AConfirmar = await banco.Conciliacoes.CountAsync(
                c => c.EmpresaId == empresaId && c.Situacao == SituacaoConciliacao.Sugerida, cancelamento);
            relatorio.PendentesExtrato = await banco.Movimentos.CountAsync(
                m => m.EmpresaId == empresaId && !banco.Conciliacoes.Any(c => c.MovimentoId == m.Id), cancelamento);
            relatorio.PendentesLancamentos = await banco.Lancamentos.CountAsync(
                l => l.EmpresaId == empresaId && !banco.Conciliacoes.Any(c => c.LancamentoId == l.Id), cancelamento);
            relatorio.GeradoEm = agora;
        }

        await banco.SaveChangesAsync(cancelamento);
    }
}

/// <summary>
/// Rede de segurança da fila: uma importação NaFila há mais de 2 horas não vai mais voltar
/// (ex.: a API caiu entre gravar e publicar). Vira Falhou, e o arquivo pode ser reenviado.
/// </summary>
public sealed class TarefaImportacoesParadas(ConciliadorDbContext banco, TimeProvider relogio)
{
    public static readonly TimeSpan Prazo = TimeSpan.FromHours(2);

    public async Task ExecutarAsync(CancellationToken cancelamento)
    {
        var limite = relogio.Agora() - Prazo;
        await banco.Importacoes
            .Where(i => i.Estado == EstadoImportacao.NaFila && i.CriadaEm < limite)
            .ExecuteUpdateAsync(
                mudanca => mudanca
                    .SetProperty(i => i.Estado, EstadoImportacao.Falhou)
                    .SetProperty(i => i.Erro, "O processamento demorou demais. Envie de novo."),
                cancelamento);
    }
}
