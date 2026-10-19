# ============================================================
# DOCKERFILE — Backend RRPL (Build Simplificado)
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
WORKDIR /app
COPY --from=build /out .

ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENTRYPOINT ["dotnet", "VotingSystem.Api.dll"]