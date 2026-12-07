using Conciliador.Api.Dados;
using Conciliador.Api.Dominio;
using Conciliador.Api.Servicos;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Conciliador.Api.Seguranca;

/// <summary>Liga Identity, JWT, perfis e filtro multiempresa. Chamado pelo Program.cs.</summary>
public static class ConfiguracaoDeSeguranca
{
    public static IServiceCollection AddSeguranca(this IServiceCollection servicos, IConfiguration configuracao)
    {
        servicos.AddOptions<OpcoesJwt>()
            .Bind(configuracao.GetSection(OpcoesJwt.Secao))
            .Validate(OpcoesJwt.EhValida,
                "Configuração Jwt inválida: defina Jwt__Chave com pelo menos 32 caracteres e validade de 1 a 1440 minutos.")
            .ValidateOnStart();

        // Identity: guarda usuários e perfis no banco, faz o hash da senha e o bloqueio.
        servicos.AddIdentityCore<Usuario>(opcoes =>
            {
                opcoes.User.RequireUniqueEmail = true;
                opcoes.Password.RequiredLength = 10;
                opcoes.Password.RequireDigit = true;
                opcoes.Password.RequireLowercase = true;
                opcoes.Password.RequireUppercase = true;
                opcoes.Password.RequireNonAlphanumeric = false;
                opcoes.Lockout.MaxFailedAccessAttempts = 5;
                opcoes.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                opcoes.Lockout.AllowedForNewUsers = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ConciliadorDbContext>()
            .AddErrorDescriber<ErrosDoIdentityEmPortugues>();

        // JWT: a API confere a assinatura, o emissor, o público e a validade de cada token.
        servicos.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        servicos.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<OpcoesJwt>>((bearer, jwt) =>
            {
                bearer.MapInboundClaims = false;
                bearer.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = jwt.Value.Emissor,
                    ValidAudience = jwt.Value.Publico,
                    IssuerSigningKey = jwt.Value.ChaveDeAssinatura(),
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
                    NameClaimType = Reivindicacoes.Nome,
                    RoleClaimType = Reivindicacoes.Perfil,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };
            });

        // Autorização: por padrão TODA rota exige login. Só /saude, /auth/login e a documentação são abertas.
        servicos.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build())
            .AddPolicy(Perfis.PoliticaPodeEditar, p => p.RequireRole(Perfis.Administrador, Perfis.Analista));

        servicos.AddHttpContextAccessor();
        servicos.AddSingleton<GeradorDeToken>();
        servicos.AddScoped<AcessoAEmpresas>();
        servicos.AddScoped<FiltroDeEmpresa>();
        servicos.AddScoped<Auditor>();
        return servicos;
    }

    /// <summary>
    /// Cria os três perfis e, se o banco não tem nenhum usuário, o primeiro Administrador
    /// (Seguranca:AdminInicial:Email/Senha/Nome, vindos do .env). Roda a cada partida, sem repetir nada.
    /// </summary>
    public static async Task InicializarSegurancaAsync(this IServiceProvider raiz)
    {
        await using var escopo = raiz.CreateAsyncScope();
        var servicos = escopo.ServiceProvider;
        var perfis = servicos.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var nome in Perfis.Todos)
        {
            if (!await perfis.RoleExistsAsync(nome))
            {
                Garantir(await perfis.CreateAsync(new IdentityRole<Guid>(nome) { Id = Guid.CreateVersion7() }));
            }
        }

        var usuarios = servicos.GetRequiredService<UserManager<Usuario>>();
        if (usuarios.Users.Any())
        {
            return;
        }

        var config = servicos.GetRequiredService<IConfiguration>().GetSection("Seguranca:AdminInicial");
        var email = config["Email"];
        var senha = config["Senha"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(senha))
        {
            servicos.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ConfiguracaoDeSeguranca))
                .LogWarning("Nenhum usuário no banco e Seguranca:AdminInicial não definido: ninguém conseguirá entrar.");
            return;
        }

        var admin = new Usuario
        {
            Nome = config["Nome"] ?? "Administrador",
            Email = email,
            UserName = email,
            CriadoEm = servicos.GetRequiredService<TimeProvider>().Agora(),
        };
        Garantir(await usuarios.CreateAsync(admin, senha));
        Garantir(await usuarios.AddToRoleAsync(admin, Perfis.Administrador));
    }

    private static void Garantir(IdentityResult resultado)
    {
        if (!resultado.Succeeded)
        {
            throw new InvalidOperationException(
                "Falha ao preparar a segurança: " + string.Join(" ", resultado.Errors.Select(e => e.Description)));
        }
    }
}
