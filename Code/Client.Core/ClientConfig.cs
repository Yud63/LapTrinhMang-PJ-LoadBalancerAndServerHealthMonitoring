using Shared.Config;
using Shared.Protocol;
namespace Client.Core;
public sealed class ClientConfig
{
    public string ClientId { get; set; } = "";
    public string LbHost { get; set; } = "";
    public int LbPort { get; set; }
    public int ConnectMs { get; set; } = 2000;
    public int ReadTimeoutMs { get; set; } = 15000;
    public int MaxMessageBytes { get; set; } = ProtocolLimits.DefaultMaxMessageBytes;

    public void Validate()
    {
        ConfigCheck.RequireNotEmpty("clientId", ClientId);
        ConfigCheck.RequireNotEmpty("lbHost", LbHost);
        ConfigCheck.RequirePort("lbPort", LbPort);
        ConfigCheck.RequirePositive("connectMs", ConnectMs);
        ConfigCheck.RequirePositive("readTimeoutMs", ReadTimeoutMs);
        ConfigCheck.RequirePositive("maxMessageBytes", MaxMessageBytes);
    }
}
