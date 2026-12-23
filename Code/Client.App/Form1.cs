using Client.Core;
using Shared.Config;
using Shared.Protocol;

namespace Client.App;

public partial class Form1 : Form
{
    private readonly TextBox _input = new() { Left = 20, Top = 20, Width = 600, Text = "xin chao", MaxLength = 1024 };
    private readonly Button _send = new() { Left = 640, Top = 18, Width = 140, Height = 30, Text = "Gui ECHO" };
    private readonly TextBox _output = new()
    {
        Left = 20, Top = 70, Width = 760, Height = 360,
        Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical
    };
    private LbClient? _client;

    public Form1()
    {
        InitializeComponent();
        Text = "Client";
        Controls.AddRange(new Control[] { _input, _send, _output });
        _send.Click += async (_, _) => await SendAsync();
    }

    private async Task SendAsync()
    {
        _send.Enabled = false;
        try
        {
            if (_client is null)
            {
                var config = ConfigLoader.Load<ClientConfig>("client");
                config.Validate();
                _client = new LbClient(config);
            }

            var reply = await _client.EchoAsync(_input.Text);
            var line = reply switch
            {
                ResponseMessage r => $"{r.Id} OK tu {r.Backend}: {r.Result.GetProperty("text").GetString()} ({r.ElapsedMs} ms)",
                ErrorMessage e => $"{e.Id} LOI {e.Code}: {e.Message}",
                _ => "Tra loi khong dung loai: " + reply.Type
            };
            _output.AppendText(line + Environment.NewLine);
        }
        catch (Exception ex)    // lỗi mạng hoặc config: hiện lên màn hình, không sập
        {
            _output.AppendText("LOI: " + ex.Message + Environment.NewLine);
        }
        finally
        {
            _send.Enabled = true;
        }
    }
}
