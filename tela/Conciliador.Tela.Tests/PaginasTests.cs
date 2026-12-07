using System.Net;
using Conciliador.Tela.Acesso;
using Conciliador.Tela.Cliente;
using Conciliador.Tela.Components.Layout;
using Conciliador.Tela.Components.Pages;
using Conciliador.Tela.Tests.Apoio;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace Conciliador.Tela.Tests;

/// <summary>Login, cabeçalho, empresas e página da empresa.</summary>
public class PaginasTests : TesteDeTela
{
    [Fact]
    public void Login_certo_guarda_a_sessao_e_volta_para_a_pagina_pedida()
    {
        Navegacao.NavigateTo($"/login?volta=/empresas/{ApiFalsa.EmpresaId}");
        var login = Render<Login>();

        login.Find("#email").Change("ana@teste.local");
        login.Find("#senha").Change(Api.SenhaCerta);
        login.Find("form").Submit();

        Assert.True(Sessao.EstaLogado);
        Assert.Equal("Ana Teste", Armazenamento.Guardada!.Nome);
        Assert.EndsWith($"/empresas/{ApiFalsa.EmpresaId}", Navegacao.Uri);
    }

    [Fact]
    public void Login_errado_mostra_a_mensagem_e_limpa_a_senha()
    {
        var login = Render<Login>();

        login.Find("#email").Change("ana@teste.local");
        login.Find("#senha").Change("errada");
        login.Find("form").Submit();

        Assert.Equal("E-mail ou senha incorretos.", login.Find(".mensagem.erro").TextContent);
        Assert.Equal(string.Empty, login.Find("#senha").GetAttribute("value"));
        Assert.False(Sessao.EstaLogado);
    }

    [Theory]
    [InlineData("/empresas/1", "/empresas/1")]
    [InlineData(null, "/")]
    [InlineData("https://site-falso.com", "/")]
    [InlineData("//site-falso.com", "/")]
    [InlineData("/\\site-falso.com", "/")]
    [InlineData("/javascript:alert(1)", "/")]
    public void Depois_do_login_so_volta_para_paginas_deste_site(string? volta, string esperado) =>
        Assert.Equal(esperado, Destino.Seguro(volta));

    [Fact]
    public void Sem_sessao_o_layout_manda_para_o_login_lembrando_a_pagina()
    {
        Navegacao.NavigateTo("/empresas/123");

        var layout = Render<LayoutPrincipal>(p => p.Add(x => x.Body, (RenderFragment)(b => b.AddContent(0, "conteúdo"))));

        Assert.EndsWith("/login?volta=%2Fempresas%2F123", Navegacao.Uri);
        Assert.DoesNotContain("conteúdo", layout.Markup);
    }

    [Fact]
    public async Task Com_sessao_o_layout_mostra_a_pagina_nome_e_perfil_e_deixa_sair()
    {
        await Logar(Perfis.Leitor);

        var layout = Render<LayoutPrincipal>(p => p.Add(x => x.Body, (RenderFragment)(b => b.AddContent(0, "conteúdo"))));

        Assert.Contains("conteúdo", layout.Markup);
        Assert.Contains("Pessoa Leitor", layout.Find(".usuario").TextContent);
        layout.Find(".usuario button").Click();
        Assert.False(Sessao.EstaLogado);
        Assert.EndsWith("/login", Navegacao.Uri);
    }

    [Fact]
    public async Task Sessao_vencida_nao_conta_como_logada()
    {
        await Sessao.EntrarAsync(new Sessao("t", DateTimeOffset.UtcNow.AddMinutes(-1), Perfis.Administrador, "Velha"));

        Assert.False(Sessao.EstaLogado);
        Assert.Null(Sessao.Token);
    }

    [Fact]
    public async Task Leitor_ve_as_empresas_mas_nao_o_cadastro()
    {
        await Logar(Perfis.Leitor);

        var pagina = Render<Empresas>();

        Assert.Contains("Padaria Aurora", pagina.Markup);
        Assert.Contains("11.444.777/0001-61", pagina.Markup);
        Assert.DoesNotContain("Nova empresa", pagina.Markup);
    }

    [Fact]
    public async Task Administrador_cadastra_empresa()
    {
        await Logar(Perfis.Administrador);
        var pagina = Render<Empresas>();

        pagina.Find("#nome-empresa").Change("Mercado Sol");
        pagina.Find("#cnpj").Change("11.222.333/0001-81");
        pagina.Find("form").Submit();

        Assert.Contains("criar empresa Mercado Sol 11.222.333/0001-81", Api.Chamadas);
        Assert.Contains("Empresa Mercado Sol cadastrada.", pagina.Markup);
        Assert.Contains("Mercado Sol", pagina.Find(".lista-empresas").TextContent);
    }

    [Fact]
    public async Task Leitor_nao_ve_envio_de_arquivos_nem_cadastro_de_conta()
    {
        await Logar(Perfis.Leitor);

        var pagina = Render<EmpresaPagina>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));

        Assert.Contains("Conciliações feitas", pagina.Markup);
        Assert.Empty(pagina.FindAll("#importar"));
        Assert.Empty(pagina.FindAll("form"));
    }

    [Fact]
    public async Task Analista_envia_os_dois_arquivos_e_vai_para_o_painel()
    {
        await Logar(Perfis.Analista);
        var pagina = Render<EmpresaPagina>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));
        var arquivos = pagina.FindComponents<InputFile>();

        arquivos[0].UploadFiles(InputFileContent.CreateFromText("OFX DE TESTE", "extrato.ofx"));
        arquivos[1].UploadFiles(InputFileContent.CreateFromText("data;valor", "lancamentos.csv"));
        pagina.Find("#dias").Change("5");
        pagina.Find("#importar").Click();

        Assert.Contains($"importar {ApiFalsa.ContaId} extrato.ofx(OFX DE TESTE) lancamentos.csv 5 60", Api.Chamadas);
        Assert.EndsWith($"/empresas/{ApiFalsa.EmpresaId}/importacoes/{ApiFalsa.ImportacaoId}", Navegacao.Uri);
    }

    [Fact]
    public async Task Arquivo_maior_que_8_MB_nem_sai_da_tela()
    {
        await Logar(Perfis.Analista);
        var pagina = Render<EmpresaPagina>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));
        var arquivos = pagina.FindComponents<InputFile>();

        arquivos[0].UploadFiles(InputFileContent.CreateFromBinary(new byte[(8 * 1024 * 1024) + 1], "extrato.ofx"));
        arquivos[1].UploadFiles(InputFileContent.CreateFromText("data;valor", "lancamentos.csv"));
        pagina.Find("#importar").Click();

        Assert.Contains("no máximo 8 MB", pagina.Find(".mensagem.erro").TextContent);
        Assert.DoesNotContain(Api.Chamadas, c => c.StartsWith("importar"));
    }

    [Fact]
    public async Task Empresa_mostra_o_que_esta_na_fila_o_que_falhou_e_os_relatorios()
    {
        await Logar(Perfis.Leitor);
        var pronta = Api.Importacoes[0];
        Api.Importacoes.Add(pronta with { Id = Guid.NewGuid(), Estado = EstadoImportacao.NaFila });
        Api.Importacoes.Add(pronta with { Id = Guid.NewGuid(), Estado = EstadoImportacao.Falhou, Erro = "OFX vazio." });
        Api.Relatorios.Add(new RelatorioDiario(new DateOnly(2026, 11, 5), 3, 1, 7, 8, 9, DateTimeOffset.UnixEpoch));

        var pagina = Render<EmpresaPagina>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));

        Assert.Contains("processando", pagina.Markup);
        Assert.Equal("OFX vazio.", pagina.Find(".selo.duplicidade").GetAttribute("title"));
        Assert.Contains("05/11/2026", pagina.Find("#relatorios").TextContent);
    }

    [Fact]
    public async Task Analista_cadastra_conta()
    {
        await Logar(Perfis.Analista);
        var pagina = Render<EmpresaPagina>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));

        pagina.Find("#banco").Change("237");
        pagina.Find("#agencia").Change("4321");
        pagina.Find("#numero").Change("998877-1");
        pagina.Find("form").Submit();

        Assert.Contains("criar conta 237 4321 998877-1", Api.Chamadas);
        Assert.Contains("Conta cadastrada.", pagina.Markup);
    }

    [Fact]
    public async Task Motor_fora_do_ar_mostra_mensagem_sem_sair_da_pagina()
    {
        await Logar(Perfis.Analista);
        var pagina = Render<EmpresaPagina>(p => p.Add(x => x.EmpresaId, ApiFalsa.EmpresaId));
        var arquivos = pagina.FindComponents<InputFile>();
        arquivos[0].UploadFiles(InputFileContent.CreateFromText("OFX", "extrato.ofx"));
        arquivos[1].UploadFiles(InputFileContent.CreateFromText("csv", "lancamentos.csv"));
        Api.FalharCom = Erro(HttpStatusCode.ServiceUnavailable, "Motor de conciliação indisponível");

        pagina.Find("#importar").Click();

        Assert.Contains("Motor de conciliação indisponível", pagina.Find(".mensagem.erro").TextContent);
        Assert.DoesNotContain("/importacoes/", Navegacao.Uri);
    }

    [Fact]
    public async Task Trocar_senha_manda_a_atual_e_a_nova()
    {
        await Logar(Perfis.Leitor);
        var pagina = Render<TrocarSenha>();

        pagina.Find("#atual").Change("Antiga12345");
        pagina.Find("#nova").Change("NovaSenha123");
        pagina.Find("#repetida").Change("NovaSenha123");
        pagina.Find("form").Submit();

        Assert.Contains("senha Antiga12345->NovaSenha123", Api.Chamadas);
        Assert.Contains("Senha trocada", pagina.Markup);
    }

    [Fact]
    public async Task Trocar_senha_recusa_repeticao_diferente_sem_chamar_a_api()
    {
        await Logar(Perfis.Leitor);
        var pagina = Render<TrocarSenha>();

        pagina.Find("#atual").Change("Antiga12345");
        pagina.Find("#nova").Change("NovaSenha123");
        pagina.Find("#repetida").Change("OutraSenha123");
        pagina.Find("form").Submit();

        Assert.Contains("As duas senhas novas são diferentes.", pagina.Markup);
        Assert.DoesNotContain(Api.Chamadas, c => c.StartsWith("senha"));
    }
}
