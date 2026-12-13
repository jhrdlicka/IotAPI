using System;
using System.Security.Cryptography;
using System.Text;

namespace currentweather.Services
{
    public class TuyaSignatureService
    {
        public string BuildSign(string accessId, string accessSecret, string accessToken, string timestamp, string method, string pathWithQuery, string body)
        {
            var tokenPart = accessToken ?? string.Empty;
            var bodyHash = Sha256Hex(body ?? string.Empty);
            var signPayload = string.Concat(
                accessId ?? string.Empty,
                tokenPart,
                timestamp ?? string.Empty,
                method?.ToUpperInvariant() ?? "GET",
                "\n",
                bodyHash,
                "\n\n",
                pathWithQuery ?? string.Empty);

            return HmacSha256Hex(accessSecret ?? string.Empty, signPayload).ToUpperInvariant();
        }

        private static string Sha256Hex(string value)
        {
            using var sha = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(value ?? string.Empty);
            var hash = sha.ComputeHash(bytes);
            return BytesToHex(hash);
        }

        private static string HmacSha256Hex(string secret, string value)
        {
            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret ?? string.Empty));
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(value ?? string.Empty));
            return BytesToHex(hash);
        }

        private static string BytesToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes)
                sb.AppendFormat("{0:x2}", b);
            return sb.ToString();
        }
    }
}
