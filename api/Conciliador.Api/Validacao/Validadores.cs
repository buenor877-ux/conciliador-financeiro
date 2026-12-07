using Conciliador.Api.Contratos;
using Conciliador.Api.Dominio;
using Conciliador.Api.Servicos;
using FluentValidation;

namespace Conciliador.Api.Validacao;

// FluentValidation: cada regra fica escrita como uma frase.
// Os validadores rodam antes do controller (ver FiltroDeValidacao).

public sealed class NovaEmpresaValidador : AbstractValidator<NovaEmpresa>
{
    public NovaEmpresaValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Cnpj).Must(Cnpj.EhValido).WithMessage("CNPJ inválido.");
    }
}

public sealed class NovaContaValidador : AbstractValidator<NovaConta>
{
    public NovaContaValidador()
    {
        RuleFor(x => x.Banco).Matches(@"^\d{3}$").WithMessage("O banco deve ter 3 dígitos (ex.: 001).");
        RuleFor(x => x.Agencia).NotEmpty().Matches(@"^\d{1,5}(-[\dXx])?$")
            .WithMessage("Agência no formato 1234 ou 1234-5.");
        RuleFor(x => x.Numero).NotEmpty().Matches(@"^\d{1,12}(-[\dXx])?$")
            .WithMessage("Conta no formato 12345 ou 12345-6.");
        RuleFor(x => x.Apelido).MaximumLength(60);
    }
}

public sealed class NovaImportacaoValidador : AbstractValidator<NovaImportacao>
{
    /// <summary>Mesmo limite do motor (10 MB por arquivo).</summary>
    public const long TamanhoMaximo = 10 * 1024 * 1024;

    public NovaImportacaoValidador()
    {
        RuleFor(x => x.Extrato).NotNull().WithMessage("Envie o extrato.")
            .Must(a => Extensao(a, ".ofx", ".csv")).WithMessage("O extrato deve ser .ofx ou .csv.")
            .Must(TamanhoAceito).WithMessage("O extrato deve ter de 1 byte a 10 MB.");
        RuleFor(x => x.Lancamentos).NotNull().WithMessage("Envie os lançamentos.")
            .Must(a => Extensao(a, ".xlsx", ".csv")).WithMessage("Os lançamentos devem ser .xlsx ou .csv.")
            .Must(TamanhoAceito).WithMessage("Os lançamentos devem ter de 1 byte a 10 MB.");
        RuleFor(x => x.DiasTolerancia).InclusiveBetween(0, 15);
        RuleFor(x => x.SimilaridadeMinima).InclusiveBetween(0, 100);
    }

    private static bool Extensao(IFormFile? arquivo, params string[] aceitas) =>
        arquivo is null || aceitas.Contains(Path.GetExtension(arquivo.FileName).ToLowerInvariant());

    private static bool TamanhoAceito(IFormFile? arquivo) =>
        arquivo is null || arquivo.Length is > 0 and <= TamanhoMaximo;
}

public sealed class PedidoLoginValidador : AbstractValidator<PedidoLogin>
{
    public PedidoLoginValidador()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(256);
        RuleFor(x => x.Senha).NotEmpty().MaximumLength(200);
    }
}

public sealed class NovaConciliacaoManualValidador : AbstractValidator<NovaConciliacaoManual>
{
    public NovaConciliacaoManualValidador()
    {
        RuleFor(x => x.MovimentoId).NotEmpty().WithMessage("Escolha o movimento do extrato.");
        RuleFor(x => x.LancamentoId).NotEmpty().WithMessage("Escolha o lançamento do financeiro.");
    }
}

public sealed class NovaCategoriaValidador : AbstractValidator<NovaCategoria>
{
    public NovaCategoriaValidador() => RuleFor(x => x.Nome).NotEmpty().MaximumLength(60);
}

public sealed class NovaRegraValidador : AbstractValidator<NovaRegra>
{
    public NovaRegraValidador()
    {
        RuleFor(x => x.Texto).NotEmpty().MaximumLength(100)
            .Must(t => t is not null && TextoDeRegra.Normalizar(t).Length >= 3)
            .WithMessage("Escreva pelo menos 3 letras ou números.");
        RuleFor(x => x.CategoriaId).NotEmpty().WithMessage("Escolha a categoria.");
    }
}

public sealed class CategoriaEscolhidaValidador : AbstractValidator<CategoriaEscolhida>
{
    public CategoriaEscolhidaValidador() => RuleFor(x => x.CategoriaId).NotEmpty().WithMessage("Escolha a categoria.");
}

public sealed class TrocaDeSenhaValidador : AbstractValidator<TrocaDeSenha>
{
    public TrocaDeSenhaValidador()
    {
        RuleFor(x => x.SenhaAtual).NotEmpty().MaximumLength(200);
        RuleFor(x => x.NovaSenha).NotEmpty().MaximumLength(200)
            .NotEqual(x => x.SenhaAtual).WithMessage("A senha nova deve ser diferente da atual.");
    }
}

public sealed class NovoUsuarioValidador : AbstractValidator<NovoUsuario>
{
    public NovoUsuarioValidador()
    {
        RuleFor(x => x.Nome).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);

        // As regras de força da senha ficam no Identity (ConfiguracaoDeSeguranca); aqui só o básico.
        RuleFor(x => x.Senha).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Perfil).Must(p => Perfis.Todos.Contains(p))
            .WithMessage($"Perfil deve ser {string.Join(", ", Perfis.Todos)}.");
    }
}
