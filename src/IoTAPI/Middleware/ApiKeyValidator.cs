using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace IotAPI.Middleware
{
    internal static class ApiKeyValidator
    {
        private const string AuthorizationPrefix = "Bearer ";

        public static bool IsConfigured(IConfiguration configuration)
        {
            return GetConfiguredKeys(configuration).Count > 0;
        }

        public static bool IsValid(HttpRequest request, IConfiguration configuration)
        {
            var authorization = request.Headers["Authorization"].ToString();
            if (!authorization.StartsWith(AuthorizationPrefix, StringComparison.OrdinalIgnoreCase))
                return false;

            var suppliedKey = authorization.Substring(AuthorizationPrefix.Length);
            if (string.IsNullOrWhiteSpace(suppliedKey))
                return false;

            var suppliedBytes = Encoding.UTF8.GetBytes(suppliedKey);
            var matched = false;

            foreach (var expectedKey in GetConfiguredKeys(configuration))
            {
                var expectedBytes = Encoding.UTF8.GetBytes(expectedKey);
                matched |= expectedBytes.Length == suppliedBytes.Length
                    && CryptographicOperations.FixedTimeEquals(expectedBytes, suppliedBytes);
            }

            return matched;
        }

        private static List<string> GetConfiguredKeys(IConfiguration configuration)
        {
            var keys = new List<string>();
            var legacyKey = configuration["IotApi:ApiKey"];
            if (!string.IsNullOrWhiteSpace(legacyKey))
                keys.Add(legacyKey.Trim());

            keys.AddRange(configuration
                .GetSection("IotApi:ApiKeys")
                .GetChildren()
                .Select(item => item.Value)
                .Where(key => !string.IsNullOrWhiteSpace(key))
                .Select(key => key.Trim())
                .Distinct(StringComparer.Ordinal));

            return keys;
        }
    }
}
