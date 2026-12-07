# Roda os testes do C# (API e tela) dentro de um container Linux com o .NET SDK.
# Motivo: o Controle Inteligente de Aplicativos (Smart App Control) do Windows
# bloqueia DLLs recém-compiladas e impede os testes de rodarem direto no Windows.
#
# Os testes de integração usam Testcontainers, que cria um PostgreSQL em outro container.
# Por isso o container de teste recebe acesso ao Docker (docker.sock) e usa
# host.docker.internal para alcançar o banco criado.
#
# Uso (na pasta do projeto):  .\scripts\testar_api.ps1

$raiz = Split-Path -Parent $PSScriptRoot
# O Git pode gravar este arquivo com quebra de linha do Windows; o sh do container não aceita.
$comandos = @'
mkdir /work && cd /src &&
tar --exclude=bin --exclude=obj --exclude=.venv --exclude=.git -cf - Conciliador.slnx api tela | tar -xf - -C /work &&
cd /work && dotnet test Conciliador.slnx
'@ -replace "`r", ""

docker run --rm `
    -v "${raiz}:/src:ro" `
    -v //var/run/docker.sock:/var/run/docker.sock `
    -v conciliador-nuget:/root/.nuget/packages `
    -e TESTCONTAINERS_HOST_OVERRIDE=host.docker.internal `
    mcr.microsoft.com/dotnet/sdk:10.0 sh -c $comandos
