using Conciliador.Api.Dominio;
using Microsoft.AspNetCore.Identity;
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

        e.Property(x => x.Estado).HasDefaultValue(EstadoImportacao.Concluida);
        e.Property(x => x.Erro).HasMaxLength(500);

        // RF06: o mesmo extrato não pode ser importado duas vezes na mesma conta.
        // Uma importação que falhou não conta: o arquivo pode ser enviado de novo.
        e.HasIndex(x => new { x.ContaBancariaId, x.HashExtrato }).IsUnique().HasFilter("estado <> 'Falhou'");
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

internal sealed class RelatorioDiarioMapeamento : IEntityTypeConfiguration<RelatorioDiario>
{
    public void Configure(EntityTypeBuilder<RelatorioDiario> e)
    {
        e.ToTable("relatorios_diarios");
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Cascade);
        // Um relatório por empresa por dia: rodar a tarefa de novo atualiza, não duplica.
        e.HasIndex(x => new { x.EmpresaId, x.Dia }).IsUnique();
    }
}

// ---------- Categorias (Marco 7) ----------

internal sealed class CategoriaMapeamento : IEntityTypeConfiguration<Categoria>
{
    public void Configure(EntityTypeBuilder<Categoria> e)
    {
        e.ToTable("categorias");
        e.Property(x => x.Nome).HasMaxLength(60);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => new { x.EmpresaId, x.Nome }).IsUnique();
    }
}

internal sealed class RegraDeCategoriaMapeamento : IEntityTypeConfiguration<RegraDeCategoria>
{
    public void Configure(EntityTypeBuilder<RegraDeCategoria> e)
    {
        e.ToTable("regras_categoria");
        e.Property(x => x.Texto).HasMaxLength(100);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => new { x.EmpresaId, x.Texto }).IsUnique();
    }
}

internal sealed class CategorizacaoMapeamento : IEntityTypeConfiguration<Categorizacao>
{
    public void Configure(EntityTypeBuilder<Categorizacao> e)
    {
        e.ToTable("categorizacoes");
        e.HasKey(x => x.MovimentoId);
        e.Property(x => x.Confianca).HasPrecision(5, 1);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Restrict);
        e.HasOne<Importacao>().WithMany().HasForeignKey(x => x.ImportacaoId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Movimento>().WithOne().HasForeignKey<Categorizacao>(x => x.MovimentoId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Categoria>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Cascade);
        // Os exemplos do aprendizado: as escolhas manuais de uma empresa.
        e.HasIndex(x => new { x.EmpresaId, x.Origem });
    }
}

// ---------- Segurança (Marco 4) ----------
// As tabelas do Identity ganham nomes em português; o resto (colunas, índices) é o padrão dele.

internal sealed class UsuarioMapeamento : IEntityTypeConfiguration<Usuario>
{
    public void Configure(EntityTypeBuilder<Usuario> e)
    {
        e.ToTable("usuarios");
        e.Property(x => x.Nome).HasMaxLength(150);
    }
}

internal sealed class PerfilMapeamento : IEntityTypeConfiguration<IdentityRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRole<Guid>> e) => e.ToTable("perfis");
}

internal sealed class UsuarioPerfilMapeamento : IEntityTypeConfiguration<IdentityUserRole<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserRole<Guid>> e) => e.ToTable("usuarios_perfis");
}

internal sealed class UsuarioClaimMapeamento : IEntityTypeConfiguration<IdentityUserClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserClaim<Guid>> e) => e.ToTable("usuarios_claims");
}

internal sealed class UsuarioLoginMapeamento : IEntityTypeConfiguration<IdentityUserLogin<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserLogin<Guid>> e) => e.ToTable("usuarios_logins");
}

internal sealed class UsuarioTokenMapeamento : IEntityTypeConfiguration<IdentityUserToken<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityUserToken<Guid>> e) => e.ToTable("usuarios_tokens");
}

internal sealed class PerfilClaimMapeamento : IEntityTypeConfiguration<IdentityRoleClaim<Guid>>
{
    public void Configure(EntityTypeBuilder<IdentityRoleClaim<Guid>> e) => e.ToTable("perfis_claims");
}

internal sealed class AcessoEmpresaMapeamento : IEntityTypeConfiguration<AcessoEmpresa>
{
    public void Configure(EntityTypeBuilder<AcessoEmpresa> e)
    {
        e.ToTable("acessos_empresas");
        e.HasKey(x => new { x.UsuarioId, x.EmpresaId });
        e.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        e.HasOne<Empresa>().WithMany().HasForeignKey(x => x.EmpresaId).OnDelete(DeleteBehavior.Cascade);
        e.HasIndex(x => x.EmpresaId);
    }
}

internal sealed class RegistroDeAuditoriaMapeamento : IEntityTypeConfiguration<RegistroDeAuditoria>
{
    public void Configure(EntityTypeBuilder<RegistroDeAuditoria> e)
    {
        // Sem chave estrangeira: o registro sobrevive se o usuário ou a empresa forem apagados.
        e.ToTable("auditoria");
        e.Property(x => x.UsuarioEmail).HasMaxLength(256);
        e.Property(x => x.Acao).HasMaxLength(40);
        e.Property(x => x.Detalhes).HasMaxLength(500);
        e.Property(x => x.Ip).HasMaxLength(45);
        e.HasIndex(x => x.Quando);
        e.HasIndex(x => new { x.EmpresaId, x.Quando });
    }
}
