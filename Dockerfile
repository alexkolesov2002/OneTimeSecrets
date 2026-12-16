# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src


COPY Directory.Build.props .editorconfig ./
COPY src/OneTimeSecrets.Domain/OneTimeSecrets.Domain.csproj src/OneTimeSecrets.Domain/
COPY src/OneTimeSecrets.Application/OneTimeSecrets.Application.csproj src/OneTimeSecrets.Application/
COPY src/OneTimeSecrets.Infrastructure/OneTimeSecrets.Infrastructure.csproj src/OneTimeSecrets.Infrastructure/
COPY src/OneTimeSecrets.Api/OneTimeSecrets.Api.csproj src/OneTimeSecrets.Api/
RUN dotnet restore src/OneTimeSecrets.Api/OneTimeSecrets.Api.csproj

COPY src/ src/
COPY sql/ sql/
RUN dotnet publish src/OneTimeSecrets.Api/OneTimeSecrets.Api.csproj -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Запуск ----------
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build --chown=app:app /app/publish .

USER app

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080

ENTRYPOINT ["dotnet", "OneTimeSecrets.Api.dll"]
