using System.Text;
using LoadBalancer.Core;

namespace LoadBalancer.App;

public partial class Form1 : Form
{
    private readonly DataGridView table = new DataGridView();
    private readonly RichTextBox logs = new RichTextBox();
    private readonly ComboBox algorithms = new ComboBox();
    private readonly Label summary = new Label();
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    private readonly Dashboard dashboard;
    private int refreshPending;

    public Form1(ILoadBalancerControl control, string logDir, string mode)
    {
        InitializeComponent();
        dashboard = new Dashboard(control, logDir, mode);
        BuildInterface(mode);

        dashboard.Changed += ScheduleRefresh;
        // Timer vẫn cần để hiện số kết nối khi request đang xử lý.
        RefreshDashboard();
        timer.Interval = 500;
        timer.Tick += Timer_Tick;
        timer.Start();
        Disposed += Form1_Disposed;
    }

    // 1. Các thao tác của người quản trị
    private void Table_CellContentClick(object? sender, DataGridViewCellEventArgs e)
    {
        // Bỏ qua tiêu đề và các ô không phải nút Bật/Tắt.
        if (e.RowIndex < 0 || e.ColumnIndex < 0)
            return;
        if (table.Columns[e.ColumnIndex].Name != "Toggle")
            return;

        DataGridViewRow row = table.Rows[e.RowIndex];
        BackendInfo? server = row.Tag as BackendInfo;
        if (server == null)
            return;

        // DISABLED nghĩa là quản trị viên đã tắt server nên lần bấm này sẽ bật lại.
        bool enable = server.State == BackendState.Disabled;
        bool success = dashboard.Toggle(server.Name, enable);
        ShowResult(success);
    }

    private void Algorithms_SelectionChangeCommitted(object? sender, EventArgs e)
    {
        string selected;
        if (algorithms.SelectedIndex == 0)
            selected = Algorithms.RoundRobin;
        else
            selected = Algorithms.LeastConnections;

        if (selected == dashboard.Algorithm)
            return;

        bool success = dashboard.ChangeAlgorithm(selected);
        ShowResult(success);
    }

    private void ShowResult(bool success)
    {
        RefreshDashboard();
        if (!success)
            MessageBox.Show(this, "Không thực hiện được. Xem nhật ký để biết lý do.");
    }

    // 2. Đọc dữ liệu từ Dashboard để cập nhật giao diện
    private void ScheduleRefresh()
    {
        // Sự kiện có thể đến trước khi form hiện hoặc trong lúc đóng.
        if (!IsHandleCreated || Disposing || IsDisposed)
            return;

        // Nhiều sự kiện đến cùng lúc chỉ cần xếp một lần cập nhật.
        if (Interlocked.Exchange(ref refreshPending, 1) != 0)
            return;

        try
        {
            BeginInvoke((Action)RefreshFromServer);
        }
        catch (InvalidOperationException) when (!IsHandleCreated || Disposing || IsDisposed)
        {
            // Cửa sổ vừa đóng sau khi kiểm tra ở trên.
            Interlocked.Exchange(ref refreshPending, 0);
        }
    }

    private void RefreshFromServer()
    {
        if (IsHandleCreated && !Disposing && !IsDisposed)
            RefreshDashboard();
        Interlocked.Exchange(ref refreshPending, 0);
    }

    private void Timer_Tick(object? sender, EventArgs e)
    {
        RefreshDashboard();
    }

    private void RefreshDashboard()
    {
        IReadOnlyList<BackendInfo> servers = dashboard.GetBackends();
        int up = 0;
        int connections = 0;
        table.RowCount = servers.Count;

        for (int i = 0; i < servers.Count; i++)
        {
            BackendInfo server = servers[i];
            if (server.State == BackendState.Up)
                up++;

            connections += server.ActiveConnections;
            UpdateRow(table.Rows[i], server);
        }

        summary.Text = $"{up}/{servers.Count} backend UP     •     {connections} kết nối";

        // Giữ nguyên danh sách khi người dùng đang mở để chọn.
        if (!algorithms.DroppedDown)
        {
            if (dashboard.Algorithm == Algorithms.RoundRobin)
                algorithms.SelectedIndex = 0;
            else
                algorithms.SelectedIndex = 1;
        }

        ShowNewLogs();
    }

    private void UpdateRow(DataGridViewRow row, BackendInfo server)
    {
        // Tag lưu dữ liệu của dòng. Không vẽ lại nếu các giá trị vẫn như cũ.
        BackendInfo? old = row.Tag as BackendInfo;
        if (old == server)
            return;
        row.Tag = server;

        string buttonText = "Tắt";
        Color color;
        if (server.State == BackendState.Up)
            color = Color.SeaGreen;
        else if (server.State == BackendState.Down)
            color = Color.Firebrick;
        else
        {
            color = Color.DimGray;
            buttonText = "Bật";
        }

        row.SetValues(server.Name, server.Host, server.Port, server.State.ToString().ToUpperInvariant(),
            server.ActiveConnections, server.TotalRequests, buttonText);
        row.Cells["State"].Style.ForeColor = color;
        row.Cells["State"].Style.SelectionForeColor = color;
    }

    private void ShowNewLogs()
    {
        // Gom nhiều dòng rồi hiển thị một lần để giao diện vẫn phản hồi khi có nhiều request.
        StringBuilder text = new StringBuilder();
        for (int i = 0; i < 250; i++)
        {
            if (!dashboard.TryRead(out string line))
                break;
            text.AppendLine(line);
        }

        if (text.Length == 0)
            return;
        if (logs.TextLength > 100000)
            logs.Clear();

        logs.AppendText(text.ToString());
        logs.SelectionStart = logs.TextLength;
        logs.ScrollToCaret();
    }

    // 3. Bố trí và định dạng các thành phần trên cửa sổ
    private void BuildInterface(string mode)
    {
        Text = "Load Balancer Management";
        Font = new Font("Segoe UI", 10);
        ClientSize = new Size(1030, 650);
        MinimumSize = new Size(860, 530);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(242, 246, 251);

        TableLayoutPanel layout = new TableLayoutPanel();
        layout.Dock = DockStyle.Fill;
        layout.Padding = new Padding(16);
        layout.ColumnCount = 1;
        layout.RowCount = 5;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 46));

        Label title = Heading("   LOAD BALANCER     /     " + mode);
        title.BackColor = Color.FromArgb(22, 43, 76);
        title.ForeColor = Color.White;
        BuildTable();

        logs.Dock = DockStyle.Fill;
        logs.ReadOnly = true;
        logs.DetectUrls = false;
        logs.WordWrap = false;
        logs.BorderStyle = BorderStyle.None;
        logs.BackColor = Color.FromArgb(18, 32, 53);
        logs.ForeColor = Color.FromArgb(212, 240, 232);
        logs.Font = new Font("Consolas", 10);

        layout.Controls.Add(title, 0, 0);
        layout.Controls.Add(BuildToolbar(), 0, 1);
        layout.Controls.Add(table, 0, 2);
        layout.Controls.Add(Heading("Nhật ký hệ thống"), 0, 3);
        layout.Controls.Add(logs, 0, 4);
        Controls.Add(layout);
    }

    private Label Heading(string text)
    {
        Label label = new Label();
        label.Text = text;
        label.Font = new Font("Segoe UI", 11, FontStyle.Bold);
        label.ForeColor = Color.FromArgb(26, 46, 76);
        label.TextAlign = ContentAlignment.MiddleLeft;
        label.Dock = DockStyle.Fill;
        return label;
    }

    private TableLayoutPanel BuildToolbar()
    {
        TableLayoutPanel tools = new TableLayoutPanel();
        tools.Dock = DockStyle.Fill;
        tools.ColumnCount = 3;
        tools.RowCount = 1;
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        tools.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 203));
        summary.Dock = DockStyle.Fill;
        summary.TextAlign = ContentAlignment.MiddleLeft;
        algorithms.DropDownStyle = ComboBoxStyle.DropDownList;
        algorithms.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        algorithms.Items.Add("Round Robin");
        algorithms.Items.Add("Least Connections");

        // Sự kiện này chỉ chạy khi người dùng chọn, tránh ghi log do Timer.
        algorithms.SelectionChangeCommitted += Algorithms_SelectionChangeCommitted;
        tools.Controls.Add(summary, 0, 0);
        tools.Controls.Add(Heading("Thuật toán"), 1, 0);
        tools.Controls.Add(algorithms, 2, 0);
        return tools;
    }

    private void BuildTable()
    {
        table.Dock = DockStyle.Fill;
        table.ReadOnly = true;
        table.AllowUserToAddRows = false;
        table.AllowUserToDeleteRows = false;
        table.AllowUserToResizeRows = false;
        table.RowHeadersVisible = false;
        table.MultiSelect = false;
        table.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        table.BackgroundColor = Color.White;
        table.BorderStyle = BorderStyle.None;
        table.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
        table.GridColor = Color.FromArgb(225, 232, 241);
        table.DefaultCellStyle.SelectionBackColor = Color.FromArgb(226, 240, 255);
        table.DefaultCellStyle.SelectionForeColor = Color.Black;
        table.EnableHeadersVisualStyles = false;
        table.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(218, 230, 244);
        table.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        table.RowTemplate.Height = Math.Max(40, Font.Height + 14);
        table.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

        table.Columns.Add("Name", "Backend");
        int host = table.Columns.Add("Host", "Địa chỉ");
        int port = table.Columns.Add("Port", "Cổng");
        table.Columns.Add("State", "Trạng thái");
        table.Columns.Add("Active", "Kết nối");
        int total = table.Columns.Add("Total", "Tổng request");
        table.Columns[host].FillWeight = 150;
        table.Columns[port].FillWeight = 70;
        table.Columns[total].ToolTipText = "Số request xử lý thành công";

        DataGridViewButtonColumn button = new DataGridViewButtonColumn();
        button.Name = "Toggle";
        button.HeaderText = "Thao tác";
        table.Columns.Add(button);
        foreach (DataGridViewColumn column in table.Columns)
            column.SortMode = DataGridViewColumnSortMode.NotSortable;

        table.CellContentClick += Table_CellContentClick;
    }

    private void Form1_Disposed(object? sender, EventArgs e)
    {
        dashboard.Changed -= ScheduleRefresh;
        timer.Dispose();
        dashboard.Dispose();
    }
}
