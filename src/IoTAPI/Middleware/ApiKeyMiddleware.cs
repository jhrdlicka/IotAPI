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
    public sealed class ApiKeyAttribute : Attribute, IAsyncAuthorizationFilter, IAllowAnonymous
    {
        public Task OnAuthorizationAsync(AuthorizationFilterContext context)
        {
            var configuration = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>();
            if (!ApiKeyValidator.IsConfigured(configuration))
            {
                context.Result = new ObjectResult("API key is not configured.")
                {
                    StatusCode = 500
                };
                return Task.CompletedTask;
            }

            if (!ApiKeyValidator.IsValid(context.HttpContext.Request, configuration))
                context.Result = new UnauthorizedResult();

            return Task.CompletedTask;
        }
    }
}
