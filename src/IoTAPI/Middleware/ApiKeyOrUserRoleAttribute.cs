using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Threading.Tasks;

namespace IotAPI.Middleware
{
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
    public sealed class ApiKeyOrUserRoleAttribute : Attribute, IAsyncAuthorizationFilter, IAllowAnonymous
    {
        public ApiKeyOrUserRoleAttribute(string roleName)
        {
            if (string.IsNullOrWhiteSpace(roleName))
                throw new ArgumentException("Role name is required.", nameof(roleName));

            RoleName = roleName;
        }

        public string RoleName { get; }

        public Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            if (context.HttpContext.User.Identity?.IsAuthenticated == true
                && context.HttpContext.User.IsInRole(RoleName))
            {
                return Task.CompletedTask;
            }

            var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            if (!ApiKeyValidator.IsConfigured(configuration)
                || !ApiKeyValidator.IsValid(context.HttpContext.Request, configuration))
            {
                context.Result = new UnauthorizedResult();
            }

            return Task.CompletedTask;
        }
    }
}
