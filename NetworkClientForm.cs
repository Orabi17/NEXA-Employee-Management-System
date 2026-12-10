using System;
using System.Drawing;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NEXA
{
    /// <summary>
    /// NEXA CLIENT (Department Terminal) – Lab 12 / Lab 13.
    /// Connects to the NEXA server, sends employee update notices and employee
    /// lookups, and shows everything the server sends back.
    /// Opens from the server window, or on its own with:  NEXA.exe /client
    /// </summary>
    internal sealed class NetworkClientForm : Form
    {
        // ===================== Client fields (Lab 13) =====================
        private TcpClient _client;
        private NetworkStream _stream;
        private CancellationTokenSource _receiveCts;

        // ===================== Controls =====================
        private TextBox txtName;
        private TextBox txtHost;
        private TextBox txtPort;
        private Button btnConnect;
        private Button btnDisconnect;
        private Label lblConnectionStatus;
        private ListBox lstMessages;
        private ComboBox cmbRequest;
        private TextBox txtMessage;
        private Button btnSend;

        public NetworkClientForm()
        {
            BuildScreen();
            SetConnectedState(false);
            FormClosing += (s, e) => DisconnectClient(); // never leave the connection open
        }

        // ===================== Step 7 — Connect =====================

        private async void btnConnect_Click(object sender, EventArgs e)
        {
            if (_client != null)
            {
                MessageBox.Show("You are already connected.");
                return;
            }

            // Input validation
            string name = txtName.Text.Trim();
            string host = txtHost.Text.Trim();
            int port;

            if (name.Length == 0)
            {
                MessageBox.Show("Enter a terminal name, for example \"Finance Desk\".");
                return;
            }
            if (host.Length == 0)
            {
                MessageBox.Show("Enter the server address (127.0.0.1 if the server is on this PC).");
                return;
            }
            if (!int.TryParse(txtPort.Text.Trim(), out port) || port < 1024 || port > 65535)
            {
                MessageBox.Show("Enter a port number between 1024 and 65535.", "Invalid Port");
                return;
            }

            btnConnect.Enabled = false;
            lblConnectionStatus.Text = "● Connecting…";

            try
            {
                _client = new TcpClient();
                await _client.ConnectAsync(host, port); // the window stays responsive while connecting

                _stream = _client.GetStream();
                _receiveCts = new CancellationTokenSource();
                SetConnectedState(true);
                AddClientMessage("Connected to " + host + ":" + port);

                await SendTextAsync("HELLO|" + name); // tell the server who we are

                // Receive loop runs in the background for the whole connection
                NetworkStream stream = _stream;
                CancellationToken token = _receiveCts.Token;
                _ = Task.Run(() => ReceiveLoopAsync(stream, token));
            }
            catch (Exception ex) when (ex is SocketException || ex is IOException)
            {
                DisconnectClient();
                AddClientMessage("Connection failed: " + ex.Message);
                MessageBox.Show("Could not connect. Make sure the server is running and the " +
                                "address and port are correct.\n\n" + ex.Message, "Connection Failed");
            }
        }

        // ===================== Step 8 — Receive loop =====================

        private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken token)
        {
            byte[] buffer = new byte[2048];
            string received = ""; // text that is not a complete message yet

            try
            {
                while (!token.IsCancellationRequested)
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, token);

                    if (bytesRead == 0)
                    {
                        AddClientMessage("The server closed the connection.");
                        break;
                    }

                    received += Encoding.UTF8.GetString(buffer, 0, bytesRead);

                    // Message framing: every message ends with '\n'
                    int end;
                    while ((end = received.IndexOf('\n')) >= 0)
                    {
                        string message = received.Substring(0, end).TrimEnd('\r');
                        received = received.Substring(end + 1);

                        ShowServerMessage(message);

                        if (message.StartsWith("SHUTDOWN|"))
                            return; // finally → disconnect
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // We pressed Disconnect.
            }
            catch (ObjectDisposedException)
            {
                // The connection was closed.
            }
            catch (IOException ex)
            {
                if (!token.IsCancellationRequested)
                    AddClientMessage("Connection lost: " + ex.Message);
            }
            finally
            {
                // The server ended the connection → restore the screen
                if (!token.IsCancellationRequested)
                    DisconnectClient();
            }
        }

        /// <summary>Turns "TYPE|text" into a readable line.</summary>
        private void ShowServerMessage(string message)
        {
            string[] parts = message.Split(new[] { '|' }, 2);
            string type = parts[0];
            string text = parts.Length > 1 ? parts[1] : "";

            switch (type)
            {
                case "INFO": AddClientMessage("Server: " + text); break;
                case "NOTICE": AddClientMessage("[Update] " + text); break;
                case "ANNOUNCE": AddClientMessage("[Announcement] " + text); break;
                case "RESULT": AddClientMessage("   " + text); break;
                case "ERROR": AddClientMessage("Error: " + text); break;
                case "SHUTDOWN": AddClientMessage("Server: " + text); break;
                default: AddClientMessage(message); break;
            }
        }

        // ===================== Step 9 — Send =====================

        private async void btnSend_Click(object sender, EventArgs e)
        {
            if (_stream == null)
            {
                MessageBox.Show("Connect to the server first.");
                return;
            }

            string text = txtMessage.Text.Trim();
            if (text.Length == 0)
            {
                MessageBox.Show("Type a message first.");
                return;
            }

            // 0 = employee update notice, 1 = employee lookup
            string type = cmbRequest.SelectedIndex == 0 ? "UPDATE" : "LOOKUP";

            try
            {
                await SendTextAsync(type + "|" + text);
                AddClientMessage(type == "UPDATE" ? "Me: " + text : "Me (lookup): " + text);
                txtMessage.Clear();
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException)
            {
                AddClientMessage("Send failed: " + ex.Message);
                DisconnectClient();
            }
        }

        private async Task SendTextAsync(string text)
        {
            byte[] data = Encoding.UTF8.GetBytes(text.Replace("\n", " ") + "\n");
            await _stream.WriteAsync(data, 0, data.Length);
        }

        // ===================== Step 10 — Disconnect =====================

        private void btnDisconnect_Click(object sender, EventArgs e)
        {
            DisconnectClient();
        }

        /// <summary>Lab 13 "client cleanup helper". Can be called from any thread.</summary>
        private void DisconnectClient()
        {
            if (IsDisposed)
                return;

            if (InvokeRequired)
            {
                try
                {
                    Invoke(new Action(DisconnectClient));
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                return;
            }

            bool wasConnected = _stream != null;

            if (_receiveCts != null)
            {
                _receiveCts.Cancel(); // stops the receive loop
                _receiveCts.Dispose();
                _receiveCts = null;
            }
            if (_stream != null)
            {
                _stream.Dispose();
                _stream = null;
            }
            if (_client != null)
            {
                _client.Close();
                _client = null;
            }

            if (wasConnected)
                AddClientMessage("Disconnected.");

            SetConnectedState(false);
        }

        // ===================== Thread-safe UI update =====================

        /// <summary>Lab 13 "client UI-safe message helper". Can be called from any thread.</summary>
        private void AddClientMessage(string message)
        {
            if (IsDisposed)
                return;

            if (lstMessages.InvokeRequired)
            {
                try
                {
                    lstMessages.Invoke(new Action(() => AddClientMessage(message)));
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                return;
            }

            lstMessages.Items.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
            lstMessages.TopIndex = lstMessages.Items.Count - 1; // scroll to the newest line
        }

        private void SetConnectedState(bool connected)
        {
            btnConnect.Enabled = !connected;
            btnDisconnect.Enabled = connected;
            btnSend.Enabled = connected;
            txtName.Enabled = !connected;
            txtHost.Enabled = !connected;
            txtPort.Enabled = !connected;

            lblConnectionStatus.Text = connected ? "● Connected as " + txtName.Text.Trim() : "● Disconnected";
            lblConnectionStatus.ForeColor = connected ? NetworkUi.Green : NetworkUi.Muted;
        }

        // ===================== Screen design (controls only) =====================

        private static int _windowNumber;

        private void BuildScreen()
        {
            _windowNumber++;
            Text = "NEXA Client – Department Terminal";
            BackColor = NetworkUi.Pale;
            Font = new Font("Segoe UI", 9F);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(860, 620);
            MinimumSize = new Size(760, 480);

            // Connection row
            FlowLayoutPanel connection = NetworkUi.MakeRow();
            txtName = NetworkUi.MakeTextBox("Department " + _windowNumber, 150);
            txtHost = NetworkUi.MakeTextBox("127.0.0.1", 115);
            txtPort = NetworkUi.MakeTextBox("5055", 60);
            btnConnect = NetworkUi.MakeButton("Connect", NetworkUi.Green, 95);
            btnDisconnect = NetworkUi.MakeButton("Disconnect", NetworkUi.Red, 105);
            btnConnect.Click += btnConnect_Click;
            btnDisconnect.Click += btnDisconnect_Click;
            connection.Controls.AddRange(new Control[]
            {
                NetworkUi.MakeLabel("Name:"), txtName,
                NetworkUi.MakeLabel("Server:"), txtHost,
                NetworkUi.MakeLabel("Port:"), txtPort,
                btnConnect, btnDisconnect
            });

            // Status row
            lblConnectionStatus = NetworkUi.MakeLabel("");
            Panel status = new Panel { Dock = DockStyle.Top, Height = 30 };
            lblConnectionStatus.Location = new Point(16, 6);
            status.Controls.Add(lblConnectionStatus);

            // Messages
            lstMessages = NetworkUi.MakeListBox();
            Panel middle = new Panel { Dock = DockStyle.Fill, Padding = new Padding(10, 4, 10, 4) };
            middle.Controls.Add(NetworkUi.MakeGroup("Messages", lstMessages));

            // Bottom: send
            TableLayoutPanel bottom = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 52,
                ColumnCount = 3,
                BackColor = Color.White,
                Padding = new Padding(10, 8, 10, 6)
            };
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            cmbRequest = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Dock = DockStyle.Fill,
                Margin = new Padding(3, 6, 8, 3)
            };
            cmbRequest.Items.Add("Employee update notice");
            cmbRequest.Items.Add("Employee lookup (ID or name)");
            cmbRequest.SelectedIndex = 0;
            txtMessage = NetworkUi.MakeTextBox("", 300);
            txtMessage.Dock = DockStyle.Fill;
            btnSend = NetworkUi.MakeButton("Send", NetworkUi.Blue, 100);
            btnSend.Click += btnSend_Click;
            AcceptButton = btnSend; // Enter = Send
            bottom.Controls.Add(cmbRequest, 0, 0);
            bottom.Controls.Add(txtMessage, 1, 0);
            bottom.Controls.Add(btnSend, 2, 0);

            // The control added LAST is placed at the very top.
            Controls.Add(middle);
            Controls.Add(bottom);
            Controls.Add(status);
            Controls.Add(connection);
            Controls.Add(NetworkUi.MakeHeader("NEXA Client – Department Terminal",
                "Send employee updates, look up employees and receive HR announcements."));
        }
    }
}
