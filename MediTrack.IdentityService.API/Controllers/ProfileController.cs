using System.Security.Claims;
using MediTrack.IdentityService.API.Domain.Model;
using MediTrack.IdentityService.API.Infrastructure.Security;
using MediTrack.IdentityService.API.Infrastructure.Storage;
using MediTrack.IdentityService.API.Interfaces.REST.Resources;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediTrack.IdentityService.API.Controllers;

[ApiController]
[Route("api/v1/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private static readonly HashSet<string> AllowedPhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".webp"
    };

    private static readonly HashSet<string> AllowedPhotoContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/jpg", "image/png", "image/webp"
    };

    private const long MaxPhotoSizeBytes = 5 * 1024 * 1024;

    private readonly IUserRepository _userRepository;
    private readonly IProfilePhotoStorage _photoStorage;

    public ProfileController(IUserRepository userRepository, IProfilePhotoStorage photoStorage)
    {
        _userRepository = userRepository;
        _photoStorage = photoStorage;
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

    /// Sube o reemplaza la foto de perfil del usuario autenticado (resuelto
    /// solo desde el JWT, nunca desde un id que mande el cliente). Guarda el
    /// archivo en disco local con un nombre GUID seguro y borra el archivo
    /// anterior (si existía) tras confirmar el reemplazo.
    [HttpPost("photo")]
    [RequestSizeLimit(MaxPhotoSizeBytes + 1024)]
    public async Task<IActionResult> UploadPhoto(IFormFile? photo)
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        if (photo == null || photo.Length == 0)
            return BadRequest(new { message = "Debes adjuntar una imagen." });

        if (photo.Length > MaxPhotoSizeBytes)
            return BadRequest(new { message = "La imagen no debe superar 5MB." });

        var extension = Path.GetExtension(photo.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedPhotoExtensions.Contains(extension))
            return BadRequest(new { message = "Formato no soportado. Usa JPG, PNG o WEBP." });

        if (string.IsNullOrWhiteSpace(photo.ContentType) || !AllowedPhotoContentTypes.Contains(photo.ContentType))
            return BadRequest(new { message = "El archivo no parece ser una imagen válida." });

        var user = await _userRepository.FindByIdAsync(userId.Value);
        if (user == null) return NotFound();

        var previousFileName = user.ProfilePhotoUrl;

        string fileName;
        await using (var stream = photo.OpenReadStream())
        {
            fileName = await _photoStorage.SaveAsync(stream, extension.ToLowerInvariant());
        }

        user.ProfilePhotoUrl = fileName;
        await _userRepository.UpdateAsync(user);

        if (!string.IsNullOrWhiteSpace(previousFileName))
            _photoStorage.Delete(previousFileName);

        return Ok(ToResource(user));
    }

    /// Devuelve la foto de perfil del usuario autenticado. No sirve el
    /// contenido como estático público: solo el dueño del JWT puede pedirla.
    [HttpGet("photo")]
    public async Task<IActionResult> GetPhoto()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var user = await _userRepository.FindByIdAsync(userId.Value);
        if (user == null || string.IsNullOrWhiteSpace(user.ProfilePhotoUrl)) return NotFound();

        var stream = _photoStorage.OpenRead(user.ProfilePhotoUrl);
        if (stream == null) return NotFound();

        return File(stream, _photoStorage.GetContentType(user.ProfilePhotoUrl));
    }

    [HttpDelete("photo")]
    public async Task<IActionResult> DeletePhoto()
    {
        var userId = GetUserId();
        if (userId == null) return Unauthorized();

        var user = await _userRepository.FindByIdAsync(userId.Value);
        if (user == null) return NotFound();

        if (!string.IsNullOrWhiteSpace(user.ProfilePhotoUrl))
        {
            _photoStorage.Delete(user.ProfilePhotoUrl);
            user.ProfilePhotoUrl = null;
            await _userRepository.UpdateAsync(user);
        }

        return Ok(ToResource(user));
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
