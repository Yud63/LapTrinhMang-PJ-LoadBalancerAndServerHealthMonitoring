using Shared.Config;
using Shared.Protocol;
namespace Backend;
public sealed class BackendConfig
{
    public string Name { get; set; } = "";
    public int ListenPort { get; set; }
    public int MaxMessageBytes { get; set; } = ProtocolLimits.DefaultMaxMessageBytes;
    public int ReadMs { get; set; } = 5000;
    public string LogDir { get; set; } = "logs";

    public void Validate()
    {
        ConfigCheck.RequireNotEmpty("name", Name);
        ConfigCheck.RequirePort("listenPort", ListenPort);
        ConfigCheck.RequirePositive("maxMessageBytes", MaxMessageBytes);
        ConfigCheck.RequirePositive("readMs", ReadMs);
    }
}
