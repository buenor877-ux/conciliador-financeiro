# Imagem da tela (Blazor Server).
# Construída pelo docker-compose.yml da raiz: docker compose up -d --build

# Etapa 1: compila com o SDK completo.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Conciliador.Tela.Cliente/Conciliador.Tela.Cliente.csproj Conciliador.Tela.Cliente/
COPY Conciliador.Tela/Conciliador.Tela.csproj Conciliador.Tela/
RUN dotnet restore Conciliador.Tela/Conciliador.Tela.csproj
COPY Conciliador.Tela.Cliente/ Conciliador.Tela.Cliente/
COPY Conciliador.Tela/ Conciliador.Tela/
RUN dotnet publish Conciliador.Tela/Conciliador.Tela.csproj -c Release -o /app --no-restore

# Etapa 2: só o runtime, imagem menor e sem compilador.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=5200
EXPOSE 5200
# Usuário sem privilégios que já vem na imagem oficial.
USER $APP_UID
ENTRYPOINT ["dotnet", "Conciliador.Tela.dll"]
