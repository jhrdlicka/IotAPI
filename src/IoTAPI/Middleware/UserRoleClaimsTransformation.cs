using Microsoft.AspNetCore.Authentication;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

namespace IotAPI.Middleware
{
    public class UserRoleClaimsTransformation : IClaimsTransformation
    {
        public Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
        {
            if (principal?.Identity?.IsAuthenticated != true)
                return Task.FromResult(principal);

            var email = principal.FindFirst(ClaimTypes.Email)?.Value;
            if (string.IsNullOrWhiteSpace(email))
                return Task.FromResult(principal);

            var roles = email.Equals("hrdlicka.jan@gmail.com", StringComparison.OrdinalIgnoreCase)
                ? new[] { UserRoles.SystemAdministrator, UserRoles.BasicUser }
                : email.Equals("mgr.barborahrdlickova@gmail.com", StringComparison.OrdinalIgnoreCase)
                    ? new[] { UserRoles.BasicUser }
                    : Array.Empty<string>();

            var missingRoles = roles
                .Where(role => !principal.IsInRole(role))
                .Select(role => new Claim(ClaimTypes.Role, role))
                .ToArray();

            if (missingRoles.Length > 0)
                principal.AddIdentity(new ClaimsIdentity(missingRoles, "UserRoles"));

            return Task.FromResult(principal);
        }
    }
}
