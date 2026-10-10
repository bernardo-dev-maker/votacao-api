using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VotingSystem.Application.DTOs;
using VotingSystem.Application.Interfaces;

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
        return CreatedAtAction(nameof(Create), new { id = userId }, new { id = userId, dto.Name, dto.Email, dto.Role });
    }

    // 1b. Auto-cadastro público de Eleitores
    [HttpPost("CadastroEleitor")]
    [AllowAnonymous]
    public async Task<IActionResult> CadastrarEleitor([FromBody] RegistroEleitorDto dto)
    {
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
        // Executa a reativação (IsActive = 1) na tabela Users
        bool success = await _userRepository.ActivateAsync(id);

        if (!success)
        {
            return NotFound(new { messsage = "Usuário não encontrado." });
        }

        return Ok(new { message = "Acesso do usuário reativado com sucesso." });
    }



    // GET: api/User - Lista todos os usuários (com filtro opcional por role)
    // Exemplo: GET /api/User                → todos
    // Exemplo: GET /api/User?role=Caixa     → só caixas
    // Exemplo: GET /api/User?role=Admin     → só admins
    [HttpGet]
    [Authorize(Roles = "Admin, Plataforma")]
    public async Task<IActionResult> GetAll([FromQuery] string? role)
    {
        var users = await _userRepository.GetAllUsersAsync(role);
        return Ok(users);
    }
}

