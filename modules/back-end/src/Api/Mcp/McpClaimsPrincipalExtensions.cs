using System.Security.Claims;

namespace Api.Mcp;

internal static class McpClaimsPrincipalExtensions
{
    public static bool IsFromMcpToken(this ClaimsPrincipal? principal)
        => principal?.FindFirst(McpClaimTypes.TokenType)?.Value == McpClaimTypes.McpTokenType;
}
