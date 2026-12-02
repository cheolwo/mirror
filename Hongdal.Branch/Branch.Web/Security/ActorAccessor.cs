using System.Security.Claims;
using Hongdal.Branch.Domain;

namespace Hongdal.Branch.Web.Security;

public static class ActorAccessor
{
    public static Actor? From(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true) return null;
        if (!int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) return null;
        if (!Enum.TryParse<Role>(user.FindFirstValue(ClaimTypes.Role), out var role)) return null;
        int? Num(string type) => int.TryParse(user.FindFirstValue(type), out var v) ? v : null;
        return new Actor(id, role, Num("branch"), Num("rider"), user.FindFirstValue(ClaimTypes.Name) ?? "");
    }
}
