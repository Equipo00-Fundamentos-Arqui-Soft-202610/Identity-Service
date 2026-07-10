namespace MediTrack.IdentityService.API.Interfaces.REST.Resources;

public sealed record LoginRequest(string Email, string Password);
public sealed record RegisterRequest(string Nombre, string Email, string Password, string Rol, string? Institucion);
public sealed record AuthResponse(string AccessToken, UserProfileResource Usuario);
public sealed record UserProfileResource(int Id, string Nombre, string Email, string Rol, string? Institucion, string? PhoneNumber, string? ProfilePhotoUrl);
public sealed record ProfileUpdateRequest(string? Nombre, string? Email, string? Institucion, string? PhoneNumber, string? ProfilePhotoUrl);
public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);
