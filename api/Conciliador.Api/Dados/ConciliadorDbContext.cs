using Conciliador.Api.Dominio;
using Microsoft.EntityFrameworkCore;

namespace Conciliador.Api.Dados;

/// <summary>
/// Porta de entrada do EF Core para o banco. Cada DbSet vira uma tabela.
/// Os detalhes de cada tabela (tamanhos, índices, chaves) estão em Mapeamentos.cs.
/// </summary>
public class ConciliadorDbContext(DbContextOptions<ConciliadorDbContext> options) : DbContext(options)
{
    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<ContaBancaria> ContasBancarias => Set<ContaBancaria>();
    public DbSet<Importacao> Importacoes => Set<Importacao>();
    public DbSet<Movimento> Movimentos => Set<Movimento>();
    public DbSet<Lancamento> Lancamentos => Set<Lancamento>();
    public DbSet<Conciliacao> Conciliacoes => Set<Conciliacao>();
    public DbSet<Alerta> Alertas => Set<Alerta>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Dinheiro: numeric(14,2) no PostgreSQL. Nunca float (RNF01).
        configurationBuilder.Properties<decimal>().HavePrecision(14, 2);

        // Enums gravados como texto ("Exato", "Provavel"): legível no banco e no Metabase.
        configurationBuilder.Properties<NivelConciliacao>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<SituacaoConciliacao>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<TipoAlerta>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ConciliadorDbContext).Assembly);
}
