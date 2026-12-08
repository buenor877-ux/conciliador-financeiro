namespace Conciliador.Api.Dominio;

/// <summary>
/// Uma linha da trilha de auditoria (RF14): quem fez o quê, quando, em qual empresa e de qual IP.
/// Não tem chave estrangeira de propósito: o registro precisa sobreviver mesmo se o usuário
/// ou a empresa sumirem. O banco só aceita INSERT nesta tabela (gatilho na migration Seguranca).
/// </summary>
public class RegistroDeAuditoria
{
    public Guid Id { get; init; } = Guid.CreateVersion7();
    public DateTimeOffset Quando { get; init; }
    public Guid? UsuarioId { get; init; }

    /// <summary>Guardado junto porque o usuário pode mudar de e-mail ou ser apagado depois.</summary>
    public string? UsuarioEmail { get; init; }

    public required string Acao { get; init; }
    public Guid? EmpresaId { get; init; }
    public Guid? EntidadeId { get; init; }
    public string? Detalhes { get; init; }
    public string? Ip { get; init; }
}

/// <summary>Nomes fixos das ações auditadas. Texto curto, fácil de filtrar no banco e no Metabase.</summary>
public static class AcoesDeAuditoria
{
    public const string LoginSucesso = "login.sucesso";
    public const string LoginFalha = "login.falha";
    public const string UsuarioCriado = "usuario.criado";
    public const string AcessoConcedido = "acesso.concedido";
    public const string AcessoRemovido = "acesso.removido";
    public const string EmpresaCriada = "empresa.criada";
    public const string ContaCriada = "conta.criada";
    public const string ImportacaoCriada = "importacao.criada";
    public const string AssistenteConsultado = "assistente.consultado";
    public const string ConciliacaoConfirmada = "conciliacao.confirmada";
    public const string ConciliacaoDesfeita = "conciliacao.desfeita";
    public const string ConciliacaoManual = "conciliacao.manual";
    public const string SenhaTrocada = "senha.trocada";
    public const string CategoriaCriada = "categoria.criada";
    public const string CategoriaCorrigida = "categoria.corrigida";
    public const string RegraCriada = "regra.criada";
    public const string RegraRemovida = "regra.removida";
}
