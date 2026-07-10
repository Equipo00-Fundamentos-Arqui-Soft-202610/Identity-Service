using System.Security.Claims;
using MediTrack.IdentityService.API.Domain.Model;
using MediTrack.IdentityService.API.Infrastructure.Security;
using MediTrack.IdentityService.API.Interfaces.REST.Resources;
using Microsoft.AspNetCore.Mvc;

namespace MediTrack.IdentityService.API.Controllers;

[ApiController]
[Route("api/v1/auth")]
public class AuthController : ControllerBase
{
    private readonly IUserRepository _userRepository;
    private readonly JwtTokenService _jwtTokenService;

    public AuthController(IUserRepository userRepository, JwtTokenService jwtTokenService)
    {
        _userRepository = userRepository;
        _jwtTokenService = jwtTokenService;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login([FromBody] LoginRequest request)
    {
        var user = await _userRepository.FindByEmailAsync(request.Email);
        if (user == null || !PasswordHasher.VerifyPassword(request.Password, user.PasswordHash))
            return Unauthorized(new { message = "Credenciales inválidas." });

        var token = _jwtTokenService.GenerateToken(user);

        return Ok(new AuthResponse(
            token,
            new UserProfileResource(user.Id, user.Nombre, user.Email, user.Rol, user.Institucion, user.PhoneNumber, user.ProfilePhotoUrl)
        ));
    }

    private static readonly HashSet<string> AllowedRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "paciente", "patient", "Doctor", "TechnicalStaff", "Admin"
    };

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterRequest request)
    {
        var existing = await _userRepository.FindByEmailAsync(request.Email);
        if (existing != null)
            return Conflict(new { message = "El email ya está registrado." });

        var role = request.Rol;
        if (string.IsNullOrWhiteSpace(role) || !AllowedRoles.Contains(role))
            role = "paciente";

        var user = new User
        {
            Nombre = request.Nombre,
            Email = request.Email,
            PasswordHash = PasswordHasher.HashPassword(request.Password),
            Rol = role,
            Institucion = request.Institucion,
            CreatedAt = DateTime.UtcNow
        };

        await _userRepository.CreateAsync(user);

        var token = _jwtTokenService.GenerateToken(user);

        return CreatedAtAction(nameof(Register), new AuthResponse(
            token,
            new UserProfileResource(user.Id, user.Nombre, user.Email, user.Rol, user.Institucion, user.PhoneNumber, user.ProfilePhotoUrl)
        ));
    }
}
