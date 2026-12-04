using Conciliador.Api.Dominio;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Conciliador.Api.Dados;

// Um mapeamento por tabela. Os nomes de tabela e coluna viram snake_case
// (empresa_id, conta_bancaria_id) pela convenção configurada no Program.cs.

internal sealed class EmpresaMapeamento : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> e)
    {
        e.Property(x => x.Nome).HasMaxLength(150);
        e.Property(x => x.Cnpj).HasMaxLength(14).IsFixedLength();
        e.HasIndex(x => x.Cnpj).IsUnique();
    }
}

internal sealed class ContaBancariaMapeamento : IEntityTypeConfiguration<ContaBancaria>
{
    public void Configure(EntityTypeBuilder<ContaBancaria> e)
    {
        e.Property(x => x.Banco).HasMaxLength(3).IsFixedLength();
        e.Property(x => x.Agencia).HasMaxLength(10);
        e.Property(x => x.Numero).HasMaxLength(20);
        e.Property(x => x.Apelido).HasMaxLength(60);
        e.HasOne(x => x.Empresa).WithMany(x => x.Contas)
            .HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasIndex(x => new { x.EmpresaId, x.Banco, x.Agencia, x.Numero }).IsUnique();
    }
}

internal sealed class ImportacaoMapeamento : IEntityTypeConfiguration<Importacao>
{
    public void Configure(EntityTypeBuilder<Importacao> e)
    {
        e.Property(x => x.ArquivoExtrato).HasMaxLength(255);
        e.Property(x => x.ArquivoLancamentos).HasMaxLength(255);
        e.Property(x => x.HashExtrato).HasMaxLength(64).IsFixedLength();
        e.Property(x => x.HashLancamentos).HasMaxLength(64).IsFixedLength();
        e.Property(x => x.SimilaridadeMinima).HasPrecision(5, 2);
        e.Property(x => x.TaxaAutomatica).HasPrecision(5, 4);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne(x => x.ContaBancaria).WithMany()
            .HasForeignKey(x => x.ContaBancariaId).OnDelete(DeleteBehavior.Restrict);

        // RF06: o mesmo extrato não pode ser importado duas vezes na mesma conta.
        e.HasIndex(x => new { x.ContaBancariaId, x.HashExtrato }).IsUnique();
        e.HasIndex(x => new { x.EmpresaId, x.CriadaEm });
    }
}

internal sealed class MovimentoMapeamento : IEntityTypeConfiguration<Movimento>
{
    public void Configure(EntityTypeBuilder<Movimento> e)
    {
        e.Property(x => x.IdExterno).HasMaxLength(100);
        e.Property(x => x.Descricao).HasMaxLength(500);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Importacao>().WithMany(x => x.Movimentos)
            .HasForeignKey(x => x.ImportacaoId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => new { x.ImportacaoId, x.IdExterno }).IsUnique();
    }
}

internal sealed class LancamentoMapeamento : IEntityTypeConfiguration<Lancamento>
{
    public void Configure(EntityTypeBuilder<Lancamento> e)
    {
        e.Property(x => x.IdExterno).HasMaxLength(100);
        e.Property(x => x.Descricao).HasMaxLength(500);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Importacao>().WithMany(x => x.Lancamentos)
            .HasForeignKey(x => x.ImportacaoId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => new { x.ImportacaoId, x.IdExterno }).IsUnique();
    }
}

internal sealed class ConciliacaoMapeamento : IEntityTypeConfiguration<Conciliacao>
{
    public void Configure(EntityTypeBuilder<Conciliacao> e)
    {
        e.Property(x => x.Similaridade).HasPrecision(5, 1);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Importacao>().WithMany(x => x.Conciliacoes)
            .HasForeignKey(x => x.ImportacaoId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Movimento).WithMany()
            .HasForeignKey(x => x.MovimentoId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne(x => x.Lancamento).WithMany()
            .HasForeignKey(x => x.LancamentoId).OnDelete(DeleteBehavior.Cascade);

        // RF07 um-para-um: o banco recusa usar o mesmo movimento ou lançamento duas vezes.
        e.HasIndex(x => x.MovimentoId).IsUnique();
        e.HasIndex(x => x.LancamentoId).IsUnique();
    }
}

internal sealed class AlertaMapeamento : IEntityTypeConfiguration<Alerta>
{
    public void Configure(EntityTypeBuilder<Alerta> e)
    {
        e.Property(x => x.Mensagem).HasMaxLength(300);
        e.Property(x => x.Descricao).HasMaxLength(500);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Importacao>().WithMany(x => x.Alertas)
            .HasForeignKey(x => x.ImportacaoId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Movimento>().WithMany().HasForeignKey(x => x.MovimentoId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Lancamento>().WithMany().HasForeignKey(x => x.LancamentoId).OnDelete(DeleteBehavior.Cascade);
    }
}
