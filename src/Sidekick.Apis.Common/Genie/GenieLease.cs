namespace Sidekick.Apis.Common.Genie;

/// <summary>
/// Genie's permission to send one request.
/// </summary>
public class GenieLease
{
    internal GenieLease(string id, Uri address, string token)
    {
        Id = id;
        Address = address;
        Token = token;
    }

    internal string Id { get; }

    internal Uri Address { get; }

    internal string Token { get; }
}
