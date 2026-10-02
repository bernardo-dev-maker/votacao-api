# RRPL - Backend do Sistema de Votação

API .NET responsável por toda a lógica do sistema de votação dos **Reis do Rompimento Primeira Liga (RRPL)**.

## 🎯 Sobre

Backend central que atende as 3 aplicações do sistema:
- **Eleitor** — vota nos gladiadores usando tokens
- **Caixa** — vende tokens com votos
- **Admin** — gerencia eventos, gladiadores, caixas e limites

## 🛠️ Tecnologias

- .NET 10
- C#
- Dapper (acesso a dados)
- SQL Server
- JWT (autenticação)
- Swagger (documentação)

## 🏗️ Arquitetura

O projeto segue uma arquitetura em camadas:

## 📋 Funcionalidades

### Autenticação
- Login com JWT
- Recuperação de senha (forgot/reset)
- Roles: `Eleitor`, `Caixa`, `Admin`, `Urna`

### Eventos
- Criar, ativar e encerrar batalhas
- Cálculo automático do vencedor ao encerrar
- Listagem de eventos ativos e encerrados

### Gladiadores
- Cadastro vinculado a eventos
- Cadastro com `stageName` e foto

### Tokens (votos)
- Geração de tokens com N votos
- Hash SHA-256 + token em claro (para recuperação)
- Validação atômica via Stored Procedure

### Votos
- Registro de voto vinculado a eleitor + gladiador
- Placar parcial em tempo real
- Rastreabilidade completa (cadeia de custódia)

### Financeiro
- Preço unitário do voto (configurável pelo admin)
- Resumo diário por caixa
- Controle de limite diário

## 🚀 Como rodar

### Pré-requisitos
- .NET 10 SDK
- SQL Server
- Visual Studio 2026 ou VS Code

### Passos

1. Clonar o repositório:
   ```bash
   git clone https://github.com/bernardo-dev-maker/votacao-api.git

2.Restaurar pacotes:
   dotnet restore

3. Configurar a string de conexão em appsettings.Development.json: {
  "ConnectionStrings": {
    "DefaultConnection": "Server=SEU_SERVIDOR;Database=LigaRompimento;..."
  }
}
4. Rodar as migrations/scripts SQL do banco:dotnet run --project VotingSystem.Api
5. Acessar o Swagger:https://localhost:44381/swagger



📌 Projetos relacionados
eleitor-votacao — frontend do eleitor

caixa-votacao — frontend do caixa

🔒 Segurança
Autenticação via JWT Bearer

Senhas armazenadas com hash

Tokens públicos armazenados como hash SHA-256

CORS restrito aos frontends autorizados

Endpoints protegidos por [Authorize] e roles
