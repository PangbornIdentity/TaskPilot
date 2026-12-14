using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using OpenIddict.Server;
using TaskPilot.Constants;

namespace TaskPilot.Controllers;

/// <summary>
/// Emits RFC 9728 Protected Resource Metadata at GET /.well-known/oauth-protected-resource.
/// This endpoint is anonymous and lets MCP clients (e.g. ChatGPT) discover the authorization
/// server and supported scopes before initiating OAuth 2.1 + PKCE.
/// Note: the AS discovery document (RFC 8414) is emitted automatically by OpenIddict at
/// GET /.well-known/oauth-authorization-server.
/// </summary>
[AllowAnonymous]
[ApiController]
public class OAuthMetadataController(
    IConfiguration configuration,
    IOptions<OpenIddictServerOptions> serverOptions) : ControllerBase
{
    [HttpGet(AuthConstants.McpResourceMetadataPath)]
    [HttpGet(AuthConstants.McpResourceMetadataPath + AuthConstants.McpPath)]
    public IActionResult GetProtectedResourceMetadata()
    {
        var issuer = serverOptions.Value.Issuer ?? new Uri(GetBaseUrl());

        var metadata = new
        {
            resource = new Uri(issuer, AuthConstants.McpPath).AbsoluteUri,
            authorization_servers = new[] { issuer.AbsoluteUri },
            scopes_supported = new[] { AuthConstants.McpScope },
            bearer_methods_supported = new[] { "header" }
        };

        return Ok(metadata);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private string GetBaseUrl()
    {
        var configured = configuration[AuthConstants.OAuthBaseUrlConfigKey];
        if (!string.IsNullOrWhiteSpace(configured))
            return configured;

        // Derive from the current request when config is absent (dev convenience).
        var req = HttpContext.Request;
        return $"{req.Scheme}://{req.Host}";
    }
}
