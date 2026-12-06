# ============================================================================
# Dockerfile - Class Room Intelligence API
# ============================================================================
# Multi-stage: SDK compila e publica, runtime roda. A imagem final nao carrega
# o SDK (corta ~700 MB).
#
# O projeto mira net10.0 (o template do workspace e o SDK instalado sao 10).
# ============================================================================

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copia so os csproj primeiro: o `restore` fica em cache enquanto o codigo muda.
COPY class-room-Intelligence.Domain/*.csproj class-room-Intelligence.Domain/
COPY class-room-Intelligence.Application/*.csproj class-room-Intelligence.Application/
COPY class-room-Intelligence.Infrastructure/*.csproj class-room-Intelligence.Infrastructure/
COPY class-room-Intelligence-api/*.csproj class-room-Intelligence-api/
RUN dotnet restore class-room-Intelligence-api/class-room-Intelligence-api.csproj

# Agora o codigo.
COPY class-room-Intelligence.Domain/ class-room-Intelligence.Domain/
COPY class-room-Intelligence.Application/ class-room-Intelligence.Application/
COPY class-room-Intelligence.Infrastructure/ class-room-Intelligence.Infrastructure/
COPY class-room-Intelligence-api/ class-room-Intelligence-api/

RUN dotnet publish class-room-Intelligence-api/class-room-Intelligence-api.csproj \
    -c Release -o /app/publish /p:UseAppHost=false

# ---------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

# tzdata: sem ele o fuso America/Sao_Paulo nao resolve e o horario da aula
# aparece em UTC (o professor marca 19h e o aluno ve 22h).
RUN apt-get update \
    && apt-get install -y --no-install-recommends tzdata \
    && rm -rf /var/lib/apt/lists/*

ENV TZ=America/Sao_Paulo \
    ASPNETCORE_URLS=http://+:8090 \
    DOTNET_RUNNING_IN_CONTAINER=true

COPY --from=build /app/publish .

EXPOSE 8090
ENTRYPOINT ["dotnet", "class-room-Intelligence-api.dll"]
