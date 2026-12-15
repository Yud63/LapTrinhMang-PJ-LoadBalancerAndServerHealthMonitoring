
using System;
using System.Drawing;
using System.Windows.Forms;

namespace LoadBalancer.App
{
    public partial class Form1 : Form
    {
        private DataGridView dgvBackends = new DataGridView();
        private RichTextBox txtLogs = new RichTextBox();

        public Form1()
        {
            InitializeComponent();
            BuildInterface();
            LoadMockData();
        }

        // 1. Thiet ke giao dien
        private void BuildInterface()
        {
            Text = "Load Balancer Management";
            Size = new Size(1000, 650);
            MinimumSize = new Size(700, 450);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.WhiteSmoke;

            TableLayoutPanel layout = new TableLayoutPanel();
            layout.Dock = DockStyle.Fill;
            layout.Padding = new Padding(15);
            layout.ColumnCount = 1;
            layout.RowCount = 5;

            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 65));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40));

            // Tieu de chinh
            Label title = new Label();
            title.Text = "LOAD BALANCER MANAGEMENT - MOCK DATA";
            title.Font = new Font("Segoe UI", 16, FontStyle.Bold);
            title.BackColor = Color.FromArgb(23, 37, 84);
            title.ForeColor = Color.White;
            title.TextAlign = ContentAlignment.MiddleCenter;
            title.Dock = DockStyle.Fill;

            // Tieu de bang Server
            Label lblBackends = new Label();
            lblBackends.Text = "Backend Servers";
            lblBackends.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            lblBackends.Dock = DockStyle.Fill;

            // Bang danh sach Server
            dgvBackends.Dock = DockStyle.Fill;
            dgvBackends.ReadOnly = true;
            dgvBackends.AllowUserToAddRows = false;
            dgvBackends.AllowUserToDeleteRows = false;
            dgvBackends.RowHeadersVisible = false;
            dgvBackends.BackgroundColor = Color.White;
            dgvBackends.AutoSizeColumnsMode =
                DataGridViewAutoSizeColumnsMode.Fill;

            dgvBackends.Columns.Add("Name", "Server");
            dgvBackends.Columns.Add("IP", "IP Address");
            dgvBackends.Columns.Add("Port", "Port");
            dgvBackends.Columns.Add("Status", "Status");
            dgvBackends.Columns.Add("Active", "Active Connections");

            // Tieu de log
            Label lblLogs = new Label();
            lblLogs.Text = "System Logs";
            lblLogs.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            lblLogs.Dock = DockStyle.Fill;

            // Khu vuc hien thi log
            txtLogs.Dock = DockStyle.Fill;
            txtLogs.ReadOnly = true;
            txtLogs.BackColor = Color.FromArgb(21, 26, 34);
            txtLogs.ForeColor = Color.White;
            txtLogs.Font = new Font("Consolas", 10);
            txtLogs.WordWrap = false;

            layout.Controls.Add(title, 0, 0);
            layout.Controls.Add(lblBackends, 0, 1);
            layout.Controls.Add(dgvBackends, 0, 2);
            layout.Controls.Add(lblLogs, 0, 3);
            layout.Controls.Add(txtLogs, 0, 4);

            Controls.Add(layout);
        }

        // 2. Du lieu gia
        private void LoadMockData()
        {
            AddBackend("B1", "127.0.0.1", 9001, "UP", 3);
            AddBackend("B2", "127.0.0.1", 9002, "UP", 2);
            AddBackend("B3", "127.0.0.1", 9003, "DOWN", 0);
            AddBackend("B4", "127.0.0.1", 9004, "DISABLED", 0);

            AddLog("INFO", "GUI", "mode=mock");
            AddLog("INFO", "LB", "backend=B1 status=UP");
            AddLog("INFO", "LB", "backend=B2 status=UP");
            AddLog("WARN", "LB", "backend=B3 status=DOWN");
            AddLog("INFO", "LB", "backend=B4 status=DISABLED");
        }

        // 3. Them Server va to mau trang thai
        private void AddBackend(string name, string ip,
            int port, string status, int active)
        {
            int index = dgvBackends.Rows.Add(
                name, ip, port, status, active);

            DataGridViewCell cell =
                dgvBackends.Rows[index].Cells["Status"];

            if (status == "UP")
                cell.Style.ForeColor = Color.Green;
            else if (status == "DOWN")
                cell.Style.ForeColor = Color.Red;
            else if (status == "DISABLED")
                cell.Style.ForeColor = Color.Gray;

            cell.Style.SelectionForeColor = cell.Style.ForeColor;
            cell.Style.SelectionBackColor = Color.WhiteSmoke;
        }

        // 4. Hien thi log
        private void AddLog(string level,
            string component, string message)
        {
            string time = DateTimeOffset.Now.ToString(
                "yyyy-MM-ddTHH:mm:ss.fffzzz");

            txtLogs.AppendText(
                $"{time} | {level} | {component} | {message}"
                + Environment.NewLine);
        }
    }
}
