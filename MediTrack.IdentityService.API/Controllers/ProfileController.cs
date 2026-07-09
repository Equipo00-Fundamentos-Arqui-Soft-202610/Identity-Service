using System.Security.Claims;
using MediTrack.IdentityService.API.Domain.Model;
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

        return Ok(new UserProfileResource(user.Id, user.Nombre, user.Email, user.Rol, user.Institucion));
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

        await _userRepository.UpdateAsync(user);

        return Ok(new UserProfileResource(user.Id, user.Nombre, user.Email, user.Rol, user.Institucion));
    }

    private int? GetUserId()
    {
        var sub = User.FindFirst(ClaimTypes.NameIdentifier)?.Value
                  ?? User.FindFirst("sub")?.Value;
        return int.TryParse(sub, out var id) ? id : null;
    }
}
