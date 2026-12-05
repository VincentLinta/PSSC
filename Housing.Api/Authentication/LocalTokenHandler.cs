using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace Housing.Api.Authentication;

internal sealed class LocalTokenHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger,
    UrlEncoder encoder, IOptions<LocalAccessOptions> access) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "LocalBearer";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (Context.Connection.RemoteIpAddress is not { } address || !IPAddress.IsLoopback(address))
        {
            return Task.FromResult(AuthenticateResult.Fail("Local credentials are accepted only from loopback."));
        }

        if (!Request.Headers.TryGetValue("Authorization", out var header))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        if (!AuthenticationHeaderValue.TryParse(header.ToString(), out var authorization)
            || !authorization.Scheme.Equals("Bearer", StringComparison.OrdinalIgnoreCase)
            || authorization.Parameter is not { Length: >= 32 } token)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid local credentials."));
        }

        byte[] presented = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        var identity = access.Value.Identities.FirstOrDefault(entry => CryptographicOperations.FixedTimeEquals(
            presented, SHA256.HashData(Encoding.UTF8.GetBytes(entry.Token))));
        if (identity is null)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid local credentials."));
        }

        Claim[] claims = [new(ClaimTypes.NameIdentifier, identity.Id.ToString("D")), new(ClaimTypes.Role, identity.Role)];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    protected override async Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = "Bearer";
        await base.HandleChallengeAsync(properties);
    }
}
