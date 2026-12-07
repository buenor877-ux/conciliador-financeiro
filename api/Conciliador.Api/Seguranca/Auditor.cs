using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Servicos;

namespace Conciliador.Api.Seguranca;

/// <summary>
/// Escreve na trilha de auditoria (RF14). Só ADICIONA a linha ao contexto:
/// quem chama salva junto com a operação, então ou grava as duas coisas ou nenhuma.
/// Quem fez e de qual IP vêm da requisição atual.
/// </summary>
public sealed class Auditor(ConciliadorDbContext banco, IHttpContextAccessor acessoHttp, TimeProvider relogio)
{
    public void Registrar(
        string acao,
        Guid? empresaId = null,
        Guid? entidadeId = null,
        string? detalhes = null,
        Guid? usuarioId = null,
        string? usuarioEmail = null)
    {
        var http = acessoHttp.HttpContext;
        var usuario = http?.User;
        banco.Auditoria.Add(new RegistroDeAuditoria
        {
            Quando = relogio.Agora(),
            UsuarioId = usuarioId ?? usuario?.Id(),
            UsuarioEmail = Cortar(usuarioEmail ?? usuario?.Email(), 256),
            Acao = acao,
            EmpresaId = empresaId,
            EntidadeId = entidadeId,
            Detalhes = Cortar(detalhes, 500),
            Ip = http?.Connection.RemoteIpAddress?.ToString(),
        });
    }

    private static string? Cortar(string? texto, int tamanho) =>
        texto is null || texto.Length <= tamanho ? texto : texto[..tamanho];
}
