using System.Diagnostics;
using Client.Core;
using Shared.Config;
using Shared.Protocol;

namespace Client.App;

public partial class Form1 : Form
{
    private readonly TextBox _input = new() { Left = 180, Top = 20, Width = 440, Text = "xin chao", MaxLength = 1024 };
    private readonly Button _send = new() { Left = 640, Top = 18, Width = 140, Height = 30, Text = "Gui" };
    private readonly ComboBox _op = new() { Left = 20, Top = 20, Width = 140, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Label _status = new()
    {
        Left = 20, Top = 55, Width = 760, Height = 24,
        Text = "Backend: - | Thoi gian: - | Ma loi: -"
    };
    private readonly TextBox _output = new()
    {
        Left = 20, Top = 85, Width = 760, Height = 345,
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
        Controls.AddRange(new Control[] { _op, _input, _send, _status, _output });
        _send.Click += async (_, _) => await SendAsync();
    }

    private async Task SendAsync()
    {
        _send.Enabled = false;
        var watch = Stopwatch.StartNew();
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
                _status.Text = "Backend: - | Thoi gian: 0 ms | Ma loi: INVALID_INPUT";
                _status.ForeColor = Color.Firebrick;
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
            watch.Stop();

            switch (reply)
            {
                case ResponseMessage r:
                    _status.Text = $"Backend: {r.Backend} | Thoi gian: {r.ElapsedMs} ms | Ma loi: Khong (OK)";
                    _status.ForeColor = Color.DarkGreen;
                    _output.AppendText($"{r.Id} {op} OK | Backend: {r.Backend} | {r.ElapsedMs} ms | {r.Result.GetRawText()}" + Environment.NewLine);
                    break;

                case ErrorMessage e:
                    _status.Text = $"Backend: - | Thoi gian: {watch.ElapsedMilliseconds} ms | Ma loi: {e.Code}";
                    _status.ForeColor = Color.Firebrick;
                    _output.AppendText($"{e.Id} LOI | Ma loi: {e.Code} | {watch.ElapsedMilliseconds} ms | {e.Message}" + Environment.NewLine);
                    break;

                default:
                    _status.Text = $"Backend: - | Thoi gian: {watch.ElapsedMilliseconds} ms | Ma loi: UNKNOWN_REPLY";
                    _status.ForeColor = Color.Firebrick;
                    _output.AppendText("Tra loi khong dung loai: " + reply.Type + Environment.NewLine);
                    break;
            }
        }
        catch (Exception ex)    // lỗi mạng hoặc config: hiện lên màn hình, không sập
        {
            watch.Stop();
            _status.Text = $"Backend: - | Thoi gian: {watch.ElapsedMilliseconds} ms | Ma loi: {ex.GetType().Name}";
            _status.ForeColor = Color.Firebrick;
            _output.AppendText($"LOI ({watch.ElapsedMilliseconds} ms): {ex.Message}" + Environment.NewLine);
        }
        finally
        {
            _send.Enabled = true;
        }
    }
}