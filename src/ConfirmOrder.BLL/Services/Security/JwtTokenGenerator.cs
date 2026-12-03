using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ConfirmOrder.BLL.Interfaces;
using ConfirmOrder.DAL.Entities;
using ConfirmOrder.Shared.Constants;
using ConfirmOrder.Shared.DTOs.Auth;
using ConfirmOrder.Shared.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace ConfirmOrder.BLL.Services.Security;

public class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly JwtOptions _jwtOptions;

    public JwtTokenGenerator(IOptions<JwtOptions> jwtOptions)
    {
        _jwtOptions = jwtOptions.Value;
    }

    public AuthResponse GenerateToken(User user)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(_jwtOptions.ExpirationMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(AuthClaimTypes.FullName, user.FullName)
        };

        if (user.TenantId.HasValue)
            claims.Add(new Claim(AuthClaimTypes.TenantId, user.TenantId.Value.ToString()));

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            expires: expiresAt,
            signingCredentials: credentials);

        return new AuthResponse(
            Token: new JwtSecurityTokenHandler().WriteToken(token),
            ExpiresAt: expiresAt,
            UserId: user.Id,
            TenantId: user.TenantId,
            FullName: user.FullName,
            Email: user.Email,
            Role: user.Role);
    }
}
