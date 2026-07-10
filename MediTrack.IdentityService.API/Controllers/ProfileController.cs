using System.Security.Claims;
using MediTrack.IdentityService.API.Domain.Model;
using MediTrack.IdentityService.API.Infrastructure.Security;
using MediTrack.IdentityService.API.Interfaces.REST.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediTrack.IdentityService.API.Controllers;

[ApiController]
[Route("api/v1/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly IUserRepository _userRepository;

    public ProfileController(IUserRepository userRepository)
    {
        _userRepository = userRepository;
    }

    [HttpGet]
    public async Task<IActionResult> GetProfile()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var user = await _userRepository.FindByIdAsync(userId.Value);
        if (user == null) return NotFound();

        return Ok(ToResource(user));
    }

    [HttpPut]
    public async Task<IActionResult> UpdateProfile([FromBody] ProfileUpdateRequest request)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var user = await _userRepository.FindByIdAsync(userId.Value);
        if (user == null) return NotFound();

        if (request.Nombre != null) user.Nombre = request.Nombre;
        if (request.Email != null) user.Email = request.Email;
        if (request.Institucion != null) user.Institucion = request.Institucion;
        if (request.PhoneNumber != null) user.PhoneNumber = request.PhoneNumber;
        if (request.ProfilePhotoUrl != null) user.ProfilePhotoUrl = request.ProfilePhotoUrl;

        await _userRepository.UpdateAsync(user);

        return Ok(ToResource(user));
    }

    [HttpPut("password")]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var user = await _userRepository.FindByIdAsync(userId.Value);
        if (user == null) return NotFound();

        if (!PasswordHasher.VerifyPassword(request.CurrentPassword, user.PasswordHash))
            return BadRequest(new { message = "La contraseña actual es incorrecta." });

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            return BadRequest(new { message = "La nueva contraseña debe tener al menos 6 caracteres." });

        user.PasswordHash = PasswordHasher.HashPassword(request.NewPassword);
        await _userRepository.UpdateAsync(user);

        return Ok(new { message = "Contraseña actualizada correctamente." });
    }

    private static UserProfileResource ToResource(User user) =>
        new(user.Id, user.Nombre, user.Email, user.Rol, user.Institucion, user.PhoneNumber, user.ProfilePhotoUrl);

    private int? GetUserId()
    {
        var sub = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                  ?? User.FindFirst("sub")?.Value;
        return int.TryParse(sub, out var id) ? id : null;
    }
}
