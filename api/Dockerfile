# Imagem da API (C# ASP.NET Core).
# Construída pelo docker-compose.yml da raiz: docker compose up -d --build

# Etapa 1: compila com o SDK completo.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Conciliador.Api/Conciliador.Api.csproj Conciliador.Api/
RUN dotnet restore Conciliador.Api/Conciliador.Api.csproj
COPY Conciliador.Api/ Conciliador.Api/
RUN dotnet publish Conciliador.Api/Conciliador.Api.csproj -c Release -o /app --no-restore

# Etapa 2: só o runtime, imagem bem menor e sem compilador.
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=5100
EXPOSE 5100
# Usuário sem privilégios que já vem na imagem oficial.
USER $APP_UID
ENTRYPOINT ["dotnet", "Conciliador.Api.dll"]
