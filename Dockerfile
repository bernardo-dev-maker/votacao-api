# ============================================================
# DOCKERFILE — Backend RRPL (Otimizado para Railway)
# ============================================================

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

COPY VotingSystem.sln ./
COPY VotingSystem.Api/VotingSystem.Api.csproj ./VotingSystem.Api/
COPY VotingSystem.Application/VotingSystem.Application.csproj ./VotingSystem.Application/
COPY VotingSystem.Domain/VotingSystem.Domain.csproj ./VotingSystem.Domain/
COPY VotingSystem.Infraestructure/VotingSystem.Infraestructure.csproj ./VotingSystem.Infraestructure/

RUN dotnet restore

COPY . .
RUN dotnet publish VotingSystem.Api/VotingSystem.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# Correção do OpenSSL para aceitar TLS do Railway
RUN apt-get update && apt-get install -y openssl && rm -rf /var/lib/apt/lists/*
RUN sed -i 's/TLSv1.2/TLSv1/g' /etc/ssl/openssl.cnf && \
    sed -i 's/SECLEVEL=2/SECLEVEL=1/g' /etc/ssl/openssl.cnf

WORKDIR /app
COPY --from=build /out .

ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENTRYPOINT ["dotnet", "VotingSystem.Api.dll"]