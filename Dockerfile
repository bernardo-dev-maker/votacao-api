# ============================================================
# DOCKERFILE — Backend RRPL (Correção TLS para SQL Server)
# ============================================================

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /app

COPY VotingSystem.slnx ./
COPY VotingSystem.Api/VotingSystem.Api.csproj ./VotingSystem.Api/
COPY VotingSystem.Application/VotingSystem.Application.csproj ./VotingSystem.Application/
COPY VotingSystem.Domain/VotingSystem.Domain.csproj ./VotingSystem.Domain/
COPY VotingSystem.Infraestructure/VotingSystem.Infraestructure.csproj ./VotingSystem.Infraestructure/

RUN dotnet restore

COPY . .
RUN dotnet publish VotingSystem.Api/VotingSystem.Api.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime

# Correção do OpenSSL para aceitar o TLS do SQL Server do Railway
# Em vez de editar o ficheiro, adicionamos as configurações necessárias no fim
RUN printf "\n[openssl_init]\nssl_conf = ssl_sect\n\n[ssl_sect]\nsystem_default = system_default_sect\n\n[system_default_sect]\nMinProtocol = TLSv1\nCipherString = DEFAULT@SECLEVEL=0\n" >> /etc/ssl/openssl.cnf

WORKDIR /app
COPY --from=build /out .

ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV TZ=Africa/Luanda
ENTRYPOINT ["dotnet", "VotingSystem.Api.dll"]