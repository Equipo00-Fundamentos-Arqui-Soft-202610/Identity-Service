using System.Security.Cryptography;
using System.Text;

namespace MediTrack.IdentityService.API.Infrastructure.Security;

/// Extraído de AuthController para reutilizarlo también en el cambio de
/// contraseña (ProfileController), sin duplicar el algoritmo de hashing.
public static class PasswordHasher
{
    public static string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(bytes);
    }

    public static bool VerifyPassword(string password, string passwordHash)
    {
        return HashPassword(password) == passwordHash;
    }
}
