using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace AuthService.Extensions;

public static class ClaimsPrincipalExtensions
{
    private static readonly HashSet<string> AdminRoles = new(StringComparer.OrdinalIgnoreCase)
    {
        "admin",
        "master",
        "superadmin"
    };

    public static bool TryGetEmpresaId(this ClaimsPrincipal user, out Guid empresaId)
    {
        var raw = user.FindFirstValue("id_empresa");
        return Guid.TryParse(raw, out empresaId);
    }

    public static bool TryGetUsuarioId(this ClaimsPrincipal user, out Guid usuarioId)
    {
        var raw = user.FindFirstValue(JwtRegisteredClaimNames.Sub)
               ?? user.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(raw, out usuarioId);
    }

    public static string? GetRole(this ClaimsPrincipal user)
    {
        return user.FindFirstValue(ClaimTypes.Role)
            ?? user.FindFirstValue("role");
    }

    public static bool IsAdminOrMaster(this ClaimsPrincipal user)
    {
        var role = user.GetRole();
        return !string.IsNullOrWhiteSpace(role) && AdminRoles.Contains(role.Trim());
    }

    public static bool IsSuperAdmin(this ClaimsPrincipal user)
    {
        var role = user.GetRole();
        return string.Equals(role?.Trim(), "superadmin", StringComparison.OrdinalIgnoreCase);
    }
}
