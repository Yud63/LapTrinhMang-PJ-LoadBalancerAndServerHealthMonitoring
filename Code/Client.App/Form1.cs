using Client.Core;
using Shared.Config;
using Shared.Protocol;

namespace Client.App;

public partial class Form1 : Form
{
    private readonly TextBox _input = new() { Left = 180, Top = 20, Width = 440, Text = "xin chao", MaxLength = 1024 };
    private readonly Button _send = new() { Left = 640, Top = 18, Width = 140, Height = 30, Text = "Gui" };
    private readonly ComboBox _op = new() { Left = 20, Top = 20, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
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
        _op.Items.AddRange(new object[] { Ops.Echo, Ops.Compute, Ops.Delay, Ops.Info });
        _op.SelectedIndexChanged += (_, _) =>
        {
            _input.Enabled = _op.Text != Ops.Info;
            _input.Text = _op.Text switch
            {
                Ops.Compute => "100000",
                Ops.Delay => "1000",
                Ops.Info => "",
                _ => "xin chao"
            };
        };
        _op.SelectedIndex = 0;
        Controls.AddRange(new Control[] { _op, _input, _send, _output });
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

            var op = _op.Text;
            var number = 0;
            if ((op == Ops.Compute || op == Ops.Delay) && !int.TryParse(_input.Text, out number))
            {
                _output.AppendText("Nhap mot so nguyen" + Environment.NewLine);
                return;
            }

            var reply = op switch
            {
                Ops.Compute => await _client.ComputeAsync(number),
                Ops.Delay => await _client.DelayAsync(number),
                Ops.Info => await _client.InfoAsync(),
                _ => await _client.EchoAsync(_input.Text)
            };
            var line = reply switch
            {
                ResponseMessage r => $"{r.Id} {op} OK tu {r.Backend}: {r.Result.GetRawText()} ({r.ElapsedMs} ms)",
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
