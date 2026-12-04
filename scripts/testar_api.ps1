# Roda os testes do C# dentro de um container Linux com o .NET SDK.
# Motivo: o Controle Inteligente de Aplicativos (Smart App Control) do Windows
# bloqueia DLLs recém-compiladas e impede os testes de rodarem direto no Windows.
# Uso (na pasta do projeto):  .\scripts\testar_api.ps1

$raiz = Split-Path -Parent $PSScriptRoot
docker run --rm -v "${raiz}:/src:ro" mcr.microsoft.com/dotnet/sdk:10.0 sh -c @'
mkdir /work && cd /src &&
tar --exclude=bin --exclude=obj --exclude=.venv --exclude=.git -cf - Conciliador.slnx api | tar -xf - -C /work &&
cd /work && dotnet test Conciliador.slnx
'@
