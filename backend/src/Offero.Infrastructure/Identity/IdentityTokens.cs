using System.Text;
using Microsoft.AspNetCore.WebUtilities;

namespace Offero.Infrastructure.Identity;

/// <summary>Identity tokens (e-mail confirmation, password reset) contain '+', '/' and '='; links carry them base64url-encoded.</summary>
public static class IdentityTokens
{
    public static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    public static string? Decode(string encoded)
    {
        try
        {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
