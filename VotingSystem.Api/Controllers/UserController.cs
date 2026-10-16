using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;


namespace VotingSystem.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UserController : ControllerBase
{
    private readonly IUserRepository _userRepository;
    private readonly IAuthService _authService;

    public UserController(IUserRepository userRepository, IAuthService authService)
    {
        _userRepository = userRepository;
        _authService = authService;
    }

    // 1. Cadastra um novo usuário (Admin ou Caixa)
    [HttpPost]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Create([FromBody] CreateUserDto dto)
    {

        // Lê o role de quem está logado
        var loggedRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";

        // Regra 1: NINGUÉM cria Eleitor por aqui
        // (Eleitor só existe via autocadastro público)
        if (dto.Role == "Eleitor")
        {
            return StatusCode(403, new
            {
                message = "Eleitores não podem ser criados manualmente. Eles devem se cadastrar pelo app."
            });
        }

        // Regra 2: Admin NÃO pode criar Plataforma e nem Eleitor
        if (loggedRole == "Admin" && dto.Role == "Plataforma" || dto.Role == "Eleitor")
        {
            return StatusCode(403, new { message = "Você não tem permissão para criar usuários deste tipo." });
        }


        // Regra 3: Senha precisa ter no mínimo 8 caracteres
        if (!_authService.IsPasswordValid(dto.Password))
        {
            return BadRequest(new { message = "A senha deve ter no mínimo 8 caracteres." });
        }

        // Verifica se o e-mail informado já está cadastrado no banco
        var existingUser = await _userRepository.GetByEmailAsync(dto.Email);
        if (existingUser != null)
        {
            return BadRequest(new { message = "Este e-mail já está cadastrado." });
        }

        // Criptografa a senha inicial informada no DTO
        string passwordHash = _authService.HashPassword(dto.Password);

        // Cria o registro na tabela Users e recebe o ID gerado
        var userId = await _userRepository.CreateAsync(dto, passwordHash);

        // Retorna status 201 Created com o ID do usuário criado
        return CreatedAtAction(nameof(Create), new 
        {
            id = userId }, new { id = userId, dto.Name, dto.Email, dto.Role 
        });
    }

    // 1b. Auto-cadastro público de Eleitores
    [HttpPost("CadastroEleitor")]
    [AllowAnonymous]
    public async Task<IActionResult> CadastrarEleitor([FromBody] RegistroEleitorDto dto)
    {
        // Senha precisa ter no mínimo 8 caracteres
        if (!_authService.IsPasswordValid(dto.Password))
        {
            return BadRequest(new { message = "A senha deve ter no mínimo 8 caracteres." });
        }

        // 2. Verifica se o e-mail informado já está cadastrado
        var existingUser = await _userRepository.GetByEmailAsync(dto.Email);
        if (existingUser != null)
        {
            return BadRequest(new { message = "Este e-mail já está cadastrado" });
        } 

        // 3. Criptografa a senha do eleitor
        string passwordHash = _authService.HashPassword(dto.Password);

        // Mapeia os dados do RegisterEleitorDto para o CreateUserDto atribuindo "Eleitor" automaticamente
        var userToCreate = new CreateUserDto
        {
            Name = dto.Name,
            Email = dto.Email,
            Password = dto.Password,
            Role = "Eleitor" // <--- O sistema define sozinho, o utilizador nem sabe que esse campo existe
        };

        // 4. Slava no banco de dados do eleitor
        var userId = await _userRepository.CreateAsync(userToCreate, passwordHash);

        return CreatedAtAction(nameof(CadastrarEleitor), new { id = userId }, new { id = userId, dto.Name, dto.Email, Role = "Eleitor" });
    }

    // 2. Inativa o acesso de um caixa/operador
    [HttpPut("{id:guid}/inactivate")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Inactivate(Guid id)
    {
        // Lê o role de quem está logado
        var loggedRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";

        // Descobre o role do alvo
        var targetRole = await _userRepository.GetRoleByIdAsync(id);
        
        if (targetRole == null)
        {
            return NotFound(new { message = "Usuário não encontrado."});
        }

        // Regra de hierarquia:
        //   Admin NÃO pode mexer em Plataforma nem Eleitor
        //   Plataforma pode mexer em qualquer um
        if (loggedRole == "Admin" && (targetRole == "Plataforma" || targetRole == "Eleitor"))
        {
            return StatusCode(403, new
            {
                message = "Você não tem permissão para inativar este usuário."
            });
        }

        // Executa o soft delete (IsActive = 0) na tabela Users
        bool success = await _userRepository.InactivateAsync(id);

        if (!success)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        return Ok(new { message = "Acesso do usuário inativado com sucesso." });
    }

    // Reativa o acesso de um Caixa/operador
    [HttpPut("{id:guid}/active")]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> Activate(Guid id)
    {
        var loggedRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
        var targetRole = await _userRepository.GetRoleByIdAsync(id);

        if (targetRole == null)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        if (loggedRole == "Admin" && (targetRole == "Plataforma" || targetRole == "Eleitor"))
        {
            return StatusCode(403, new { message = "Você não tem permissão para ativar este usuário." });
        }

        // Executa a reativação (IsActive = 1) na tabela Users
        bool success = await _userRepository.ActivateAsync(id);

        if (!success)
        {
            return NotFound(new { messsage = "Usuário não encontrado." });
        }

        return Ok(new { message = "Acesso do usuário reativado com sucesso." });
    }

    // Edita o nome de um usuário (respeitando a hierarquia de permissões)
    [HttpPut("{id:guid}/name")]
    [Authorize]
    public async Task<IActionResult> UpdateName(Guid id, [FromBody] UpdateNameDto dto)
    {
        // Lê o role e o id de quem está logado
        var loggedRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";
        var loggedIdRaw = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(loggedIdRaw, out var loggedId))
        {
            return Unauthorized(new { message = "Token inválido." });
        }

        // Descobre o role do alvo
        var targetRole = await _userRepository.GetRoleByIdAsync(id);
        if (targetRole == null)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        // Regras de permissão (matriz)
        bool isSelf = id == loggedId;

        bool podeEditar = loggedRole switch
        {
            // Admin: edita a si próprio e Caixas
            "Admin" => isSelf || targetRole == "Caixa",

            // Plataforma: edita a si própria, Admins e Caixas
            "Plataforma" => isSelf || targetRole == "Admin" || targetRole == "Caixa",

            // Eleitor: só edita a si próprio
            "Eleitor" => isSelf,

            _ => false
        };

        if (!podeEditar)
        {
            return StatusCode(403, new
            {
                message = "Você não tem permissão para editar este usuário."
            });
        }

        // Executa a atualização
        bool success = await _userRepository.UpdateNameAsync(id, dto.Name);

        if (!success)
        {
            return NotFound(new { message = "Usuário não encontrado." });
        }

        return Ok(new { message = "Nome atualizado com sucesso." });
    }

    // GET: api/User - Lista todos os usuários (com filtro opcional por role)
    // Exemplo: GET /api/User                → todos
    // Exemplo: GET /api/User?role=Caixa     → só caixas
    // Exemplo: GET /api/User?role=Admin     → só admins
    [HttpGet]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> GetAll([FromQuery] string? role)
    {
        // Lê o role de quem está logado a partir do token JWT
        var loggedRole = User.FindFirst(ClaimTypes.Role)?.Value ?? "";


        var users = await _userRepository.GetAllUsersAsync(role, loggedRole);
        return Ok(users);
    }
}

