using Microsoft.AspNetCore.Authorization;
using System;

namespace IotAPI.Middleware
{
    public static class UserRoles
    {
        public const string SystemAdministrator = "SystemAdministrator";
        public const string BasicUser = "BasicUser";
    }

    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    public sealed class UserRoleAttribute : AuthorizeAttribute
    {
        public UserRoleAttribute(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
                throw new ArgumentException("Role name is required.", nameof(roleName));

            RoleName = roleName;
            Roles = roleName;
        }

        public string RoleName { get; }
    }
}
