using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using MediTrack.IdentityService.API.Domain.Model;
using Microsoft.IdentityModel.Tokens;

namespace MediTrack.IdentityService.API.Infrastructure.Security;

public sealed class JwtTokenService
{
    private readonly string _issuer;
    private readonly string _audience;
    private readonly string _signingKey;
    private readonly int _expirationMinutes;

    public JwtTokenService(IConfiguration configuration)
    {
        var jwtSection = configuration.GetSection("Jwt");
        _issuer = jwtSection["Issuer"] ?? "meditrack-gateway";
        _audience = jwtSection["Audience"] ?? "meditrack-services";
        _signingKey = jwtSection["Key"]
            ?? throw new InvalidOperationException("Falta la clave de firma JWT en 'Jwt:Key'.");
        _expirationMinutes = int.Parse(jwtSection["ExpirationMinutes"] ?? "60");
    }

    public string GenerateToken(User user)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new("nombre", user.Nombre),
            new("role", user.Rol),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        if (user.PatientId.HasValue)
            claims.Add(new Claim("patientId", user.PatientId.Value.ToString()));

        if (!string.IsNullOrEmpty(user.Institucion))
            claims.Add(new Claim("institucion", user.Institucion));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_signingKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _issuer,
            audience: _audience,
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(_expirationMinutes),
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
