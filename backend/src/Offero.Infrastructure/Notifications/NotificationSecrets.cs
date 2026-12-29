using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Offero.Application.Notifications;

namespace Offero.Infrastructure.Notifications;

/// <summary>
/// HMAC-signed unsubscribe tokens and salted IP hashes, both keyed by Notifications:TokenSigningKey.
/// Unlike ASP.NET Data Protection this works across the API and the worker without a shared key ring.
/// </summary>
public sealed class NotificationSecrets(IOptions<NotificationOptions> options)
{
    private const int MacBytes = 16;

    private byte[] Key(string purpose) =>
        SHA256.HashData(Encoding.UTF8.GetBytes($"{options.Value.TokenSigningKey}|{purpose}"));

    public string CreateUnsubscribeToken(Guid userId)
    {
        var id = userId.ToByteArray();
        var mac = HMACSHA256.HashData(Key("unsubscribe"), id)[..MacBytes];
        return WebEncoders.Base64UrlEncode(id) + "." + WebEncoders.Base64UrlEncode(mac);
    }

    public bool TryReadUnsubscribeToken(string? token, out Guid userId)
    {
        userId = Guid.Empty;
        if (string.IsNullOrEmpty(token) || token.Length > 100 || token.Split('.') is not [var idPart, var macPart])
        {
            return false;
        }
        try
        {
            var id = WebEncoders.Base64UrlDecode(idPart);
            var mac = WebEncoders.Base64UrlDecode(macPart);
            if (id.Length != 16 || mac.Length != MacBytes)
            {
                return false;
            }
            var expected = HMACSHA256.HashData(Key("unsubscribe"), id)[..MacBytes];
            if (!CryptographicOperations.FixedTimeEquals(expected, mac))
            {
                return false;
            }
            userId = new Guid(id);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>Salted, keyed hash of an IP address; null stays null. The IP itself is never stored.</summary>
    public string? HashIp(string? ip) =>
        string.IsNullOrWhiteSpace(ip)
            ? null
            : Convert.ToHexStringLower(HMACSHA256.HashData(Key("ip"), Encoding.UTF8.GetBytes(ip)));

    /// <summary>Random single-use token (for the opt-in link) and the hash that is stored.</summary>
    public static (string Token, string Hash) NewOneTimeToken()
    {
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        return (token, HashOneTimeToken(token));
    }

    public static string HashOneTimeToken(string token) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
