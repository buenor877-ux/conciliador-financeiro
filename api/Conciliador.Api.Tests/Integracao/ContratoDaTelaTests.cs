using System.Net;
using System.Text;
using Conciliador.Api.Tests.Apoio;
using DaTela = Conciliador.Tela.Cliente;

namespace Conciliador.Api.Tests.Integracao;

/// <summary>
/// Teste de contrato: o MESMO cliente que a tela usa (Conciliador.Tela.Cliente) chama a API de verdade.
/// Se a API mudar o nome ou o tipo de um campo, este teste quebra antes da tela quebrar em produção.
/// É a "conciliação completa só pela tela" do Marco 5, feita pelo código da tela.
/// </summary>
[Collection("api")]
public class ContratoDaTelaTests(FabricaDaApi fabrica) : IDisposable
{
    private readonly TokenDoTeste _token = new();

    public void Dispose()
    {
        fabrica.Motor.Restaurar();
        GC.SuppressFinalize(this);
    }

    [Fact]
    public async Task Conciliacao_completa_pelo_cliente_da_tela()
    {
        fabrica.Motor.Restaurar();
        var api = Cliente();

        // 1. Login e cadastro
        var sessao = await api.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin);
        _token.Token = sessao.Token;
        Assert.Equal(DaTela.Perfis.Administrador, sessao.Perfil);
        var empresa = await api.CriarEmpresaAsync("Contrato Ltda", DadosDeTeste.NovoCnpj());
        var conta = await api.CriarContaAsync(empresa.Id, new DaTela.NovaConta("341", "1234", "11111-1", "Movimento"));
        Assert.Contains(await api.EmpresasAsync(), e => e.Id == empresa.Id);
        Assert.Equal(conta, Assert.Single(await api.ContasAsync(empresa.Id)));

        // 2. Envio dos arquivos
        var importacao = await api.ImportarAsync(
            empresa.Id, conta.Id,
            Arquivo("extrato.ofx", "OFX " + Guid.NewGuid()), Arquivo("lancamentos.csv", "data;valor"), 3, 60);
        Assert.Equal(3, importacao.Resumo.Movimentos);
        Assert.Equal(importacao, await api.ImportacaoAsync(empresa.Id, importacao.Id));
        Assert.Contains(await api.ImportacoesAsync(empresa.Id), i => i.Id == importacao.Id);

        // 3. Painel: confirmar o provável e conciliar à mão os pendentes
        Assert.Equal(DaTela.EstadoImportacao.Concluida, importacao.Estado);
        Assert.Empty(await api.RelatoriosAsync(empresa.Id));
        var pares = await api.ParesAsync(empresa.Id, importacao.Id);
        var provavel = Assert.Single(pares, p => p.Situacao == DaTela.Situacao.Sugerida);
        Assert.Equal(DaTela.Nivel.Provavel, provavel.Nivel);
        await api.ConfirmarAsync(empresa.Id, importacao.Id, provavel.Id);
        Assert.Equal(0, (await api.ConfirmarTodasAsync(empresa.Id, importacao.Id)).Confirmadas);

        var pendencias = await api.PendenciasAsync(empresa.Id, importacao.Id);
        var movimento = Assert.Single(pendencias, p => p.EhDoExtrato);
        var lancamento = Assert.Single(pendencias, p => !p.EhDoExtrato);
        var manual = await api.ConciliarAMaoAsync(empresa.Id, importacao.Id, movimento.Id, lancamento.Id);
        Assert.Equal(DaTela.Nivel.Manual, manual.Nivel);
        Assert.Equal(-849.90m, manual.Diferenca);

        // 4. Resultado: tudo conciliado, nada pendente, alertas resolvidos
        Assert.All(await api.ParesAsync(empresa.Id, importacao.Id), p => Assert.Equal(DaTela.Situacao.Conciliada, p.Situacao));
        Assert.Empty(await api.PendenciasAsync(empresa.Id, importacao.Id));
        var alertas = await api.AlertasAsync(empresa.Id, importacao.Id);
        Assert.Contains(alertas, a => a.Tipo == DaTela.TipoAlerta.SemLancamento);
        Assert.All(alertas, a => Assert.True(a.Resolvido));

        // 5. Desfazer devolve as linhas
        await api.DesfazerAsync(empresa.Id, importacao.Id, manual.Id);
        Assert.Equal(2, (await api.PendenciasAsync(empresa.Id, importacao.Id)).Count);
    }

    [Fact]
    public async Task Fechamento_e_painel_pelo_cliente_da_tela()
    {
        fabrica.Motor.Restaurar();
        var api = Cliente();
        _token.Token = (await api.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin)).Token;
        var empresa = await api.CriarEmpresaAsync("Fechamento Ltda", DadosDeTeste.NovoCnpj());
        var conta = await api.CriarContaAsync(empresa.Id, new DaTela.NovaConta("341", "1234", "33333-3", null));
        await api.ImportarAsync(
            empresa.Id, conta.Id,
            Arquivo("extrato.ofx", "OFX " + Guid.NewGuid()), Arquivo("lancamentos.csv", "data;valor"), 3, 60);

        var mes = Assert.Single(await api.MesesDoFechamentoAsync(empresa.Id));
        var fechamento = await api.FechamentoAsync(empresa.Id, mes);

        Assert.Equal(("2026-11", -543.04m), (fechamento.Mes, fechamento.Resumo.Resultado));
        Assert.Equal(3, Assert.Single(fechamento.Contas).Linhas);
        Assert.NotEmpty(fechamento.Categorias);
        Assert.Equal(MotorFalso.Planilha, await api.BaixarFechamentoAsync(empresa.Id, mes, "excel"));
        Assert.Equal("%PDF"u8.ToArray(), (await api.BaixarFechamentoAsync(empresa.Id, mes, "pdf"))[..4]);
        Assert.Null((await api.PainelAsync(empresa.Id)).Endereco); // sem Metabase nos testes
    }

    [Fact]
    public async Task Explicacao_da_ia_pelo_cliente_da_tela()
    {
        fabrica.Motor.Restaurar();
        var api = Cliente();
        _token.Token = (await api.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin)).Token;
        var empresa = await api.CriarEmpresaAsync("Assistente Ltda", DadosDeTeste.NovoCnpj());
        var conta = await api.CriarContaAsync(empresa.Id, new DaTela.NovaConta("341", "1234", "44444-4", null));
        var importacao = await api.ImportarAsync(
            empresa.Id, conta.Id,
            Arquivo("extrato.ofx", "OFX " + Guid.NewGuid()), Arquivo("lancamentos.csv", "data;valor"), 3, 60);
        var alerta = (await api.AlertasAsync(empresa.Id, importacao.Id))[0];

        var explicacao = await api.ExplicarAlertaAsync(empresa.Id, importacao.Id, alerta.Id);

        Assert.Equal("Confira a tarifa no banco.", explicacao.Explicacao);
        Assert.False(explicacao.EtiquetaAlterada);
    }

    [Fact]
    public async Task Categorias_e_regras_pelo_cliente_da_tela()
    {
        fabrica.Motor.Restaurar();
        var api = Cliente();
        _token.Token = (await api.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin)).Token;
        var empresa = await api.CriarEmpresaAsync("Categorias Ltda", DadosDeTeste.NovoCnpj());
        var conta = await api.CriarContaAsync(empresa.Id, new DaTela.NovaConta("341", "1234", "22222-2", null));

        var nova = await api.CriarCategoriaAsync(empresa.Id, "Viagens");
        Assert.Contains(await api.CategoriasAsync(empresa.Id), c => c == nova);
        var regra = await api.CriarRegraAsync(empresa.Id, "tarifa", nova.Id);
        Assert.Equal(regra, Assert.Single(await api.RegrasAsync(empresa.Id)));

        var importacao = await api.ImportarAsync(
            empresa.Id, conta.Id,
            Arquivo("extrato.ofx", "OFX " + Guid.NewGuid()), Arquivo("lancamentos.csv", "data;valor"), 3, 60);
        var linhas = await api.MovimentosAsync(empresa.Id, importacao.Id);
        var tarifa = Assert.Single(linhas, l => l.Origem == DaTela.OrigemCategoria.Regra);
        var outra = linhas.First(l => l.CategoriaId is null);

        var corrigida = await api.DefinirCategoriaAsync(empresa.Id, importacao.Id, outra.MovimentoId, nova.Id);
        Assert.Equal(1, corrigida.PorRegra);
        Assert.Equal(
            DaTela.OrigemCategoria.Manual,
            (await api.MovimentosAsync(empresa.Id, importacao.Id)).Single(l => l.MovimentoId == outra.MovimentoId).Origem);
        await api.LimparCategoriaAsync(empresa.Id, importacao.Id, outra.MovimentoId);
        await api.RemoverRegraAsync(empresa.Id, regra.Id);
        Assert.Equal(
            new DaTela.ResultadoDaCategorizacao(0, 0, false), await api.CategorizarAsync(empresa.Id, importacao.Id));
        Assert.Null((await api.MovimentosAsync(empresa.Id, importacao.Id)).Single(l => l.MovimentoId == tarifa.MovimentoId).Categoria);
    }

    [Fact]
    public async Task Erros_da_api_chegam_a_tela_com_status_e_mensagem()
    {
        var api = Cliente();

        var login = await Assert.ThrowsAsync<DaTela.ErroDaApi>(() => api.EntrarAsync("ninguem@teste.local", "Errada12345"));
        Assert.Equal(HttpStatusCode.Unauthorized, login.Status);
        Assert.StartsWith("E-mail ou senha incorretos", login.Titulo);

        var semToken = await Assert.ThrowsAsync<DaTela.ErroDaApi>(() => api.EmpresasAsync());
        Assert.True(semToken.SessaoAcabou);

        _token.Token = (await api.EntrarAsync(FabricaDaApi.EmailAdmin, fabrica.SenhaAdmin)).Token;
        var empresa = await api.CriarEmpresaAsync("Erros Ltda", DadosDeTeste.NovoCnpj());
        var validacao = await Assert.ThrowsAsync<DaTela.ErroDaApi>(
            () => api.CriarContaAsync(empresa.Id, new DaTela.NovaConta("1", "1234", "1-1", null)));
        Assert.Equal(HttpStatusCode.BadRequest, validacao.Status);
        Assert.Contains("O banco deve ter 3 dígitos (ex.: 001).", validacao.ParaMostrar());
    }

    [Fact]
    public async Task Trocar_a_propria_senha_pela_tela()
    {
        var leitor = await fabrica.NovoUsuarioAsync(DaTela.Perfis.Leitor);
        var api = Cliente();
        _token.Token = (await api.EntrarAsync(leitor.Email, leitor.Senha)).Token;
        var nova = DadosDeTeste.SenhaForte();

        var errada = await Assert.ThrowsAsync<DaTela.ErroDaApi>(() => api.TrocarSenhaAsync("SenhaErrada123", nova));
        await api.TrocarSenhaAsync(leitor.Senha, nova);

        Assert.Contains("A senha atual está errada.", errada.ParaMostrar());
        await Assert.ThrowsAsync<DaTela.ErroDaApi>(() => api.EntrarAsync(leitor.Email, leitor.Senha));
        Assert.Equal("Pessoa Leitor", (await api.EntrarAsync(leitor.Email, nova)).Nome);
    }

    private DaTela.ClienteDaApi Cliente() => new(fabrica.CreateClient(), _token);

    private static DaTela.ArquivoParaEnvio Arquivo(string nome, string conteudo) =>
        new(nome, new MemoryStream(Encoding.UTF8.GetBytes(conteudo)));

    private sealed class TokenDoTeste : DaTela.IFornecedorDeToken
    {
        public string? Token { get; set; }
    }
}
