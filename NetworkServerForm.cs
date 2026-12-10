using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NEXA
{
    /// <summary>
    /// NEXA SERVER (HR Head Office) – Lab 12 / Lab 13.
    /// Department terminals (NetworkClientForm) connect over TCP to:
    ///   - send employee update notices  (UPDATE|text)  → server confirms + broadcasts
    ///   - look up an employee            (LOOKUP|text)  → server searches the database
    /// The server can also broadcast HR announcements, and every saved change in
    /// the Employees / Departments pages is sent to all clients automatically.
    ///
    /// Message format: one line per message → "TYPE|text\n"
    /// </summary>
    internal sealed class NetworkServerForm : Form
    {
        // ===================== Server fields (Lab 13) =====================
        private TcpListener _listener;
        private CancellationTokenSource _serverCts;

        // Shared by all client Tasks → always used inside lock (_clientsLock)
        private readonly List<ConnectedClient> _clients = new List<ConnectedClient>();
        private readonly object _clientsLock = new object();

        /// <summary>One connected department terminal.</summary>
        private sealed class ConnectedClient
        {
            public TcpClient Tcp;
            public string Name;
            public string Address;

            public override string ToString()
            {
                return Name + "   (" + Address + ")";
            }
        }

        // ===================== Controls =====================
        private TextBox txtPort;
        private CheckBox chkAllowLan;
        private Button btnStartServer;
        private Button btnStopServer;
        private Label lblServerStatus;
        private Label lblClientCount;
        private ListBox lstClients;
        private ListBox lstServerLog;
        private TextBox txtServerMessage;
        private Button btnBroadcast;
        private Button btnDisconnectClient;

        // Only one server window is open at a time
        private static NetworkServerForm _instance;

        public static void ShowServerWindow()
        {
            if (_instance == null || _instance.IsDisposed)
            {
                _instance = new NetworkServerForm();
                _instance.Show();
            }
            else
            {
                _instance.WindowState = FormWindowState.Normal;
                _instance.Activate();
            }
        }

        /// <summary>
        /// Called by EmployeesForm / DepartmentsForm after a change is saved
        /// in the database. Sends the change to every connected client.
        /// </summary>
        public static void NotifyClients(string message)
        {
            NetworkServerForm server = _instance;
            if (server == null || server.IsDisposed || server._serverCts == null)
                return; // server is not running

            server.LogServer("Database change sent to clients: " + message);
            _ = server.BroadcastAsync("ANNOUNCE|NEXA Database: " + message, server._serverCts.Token);
        }

        private NetworkServerForm()
        {
            BuildScreen();
            SetServerState(false);
            FormClosing += NetworkServerForm_FormClosing;
        }

        // ===================== Step 1 — Start the server =====================

        private async void btnStartServer_Click(object sender, EventArgs e)
        {
            if (_listener != null)
            {
                MessageBox.Show("The server is already running.");
                return;
            }

            int port;
            if (!int.TryParse(txtPort.Text.Trim(), out port) || port < 1024 || port > 65535)
            {
                MessageBox.Show("Enter a port number between 1024 and 65535.", "Invalid Port");
                return;
            }

            // Loopback = this PC only.  Any = other PCs on the network too.
            IPAddress address = chkAllowLan.Checked ? IPAddress.Any : IPAddress.Loopback;
            TcpListener listener = new TcpListener(address, port);

            try
            {
                listener.Start();
            }
            catch (SocketException ex)
            {
                LogServer("Server start failed: " + ex.Message);
                MessageBox.Show("Could not start the server. Port " + port +
                                " may already be in use.\n\n" + ex.Message, "Server Error");
                return;
            }

            _listener = listener;
            _serverCts = new CancellationTokenSource();
            SetServerState(true);
            LogServer("Server started. Listening on " + address + ":" + port);

            // await keeps the window responsive while waiting for clients
            await AcceptClientsLoopAsync(listener, _serverCts.Token);
        }

        // ===================== Step 2 — Accept loop =====================

        private async Task AcceptClientsLoopAsync(TcpListener listener, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    TcpClient tcp = await listener.AcceptTcpClientAsync();

                    ConnectedClient client = AddClient(tcp);

                    // Each client gets its own Task, so the loop can accept the next client
                    _ = Task.Run(() => HandleClientAsync(client, token));
                }
            }
            catch (ObjectDisposedException)
            {
                // Listener stopped (Stop server).
            }
            catch (SocketException)
            {
                // Can occur during shutdown.
            }
        }

        // ===================== Step 3 — Add client safely =====================

        private ConnectedClient AddClient(TcpClient tcp)
        {
            ConnectedClient client = new ConnectedClient
            {
                Tcp = tcp,
                Name = "New client",
                Address = tcp.Client.RemoteEndPoint.ToString()
            };

            lock (_clientsLock)
            {
                _clients.Add(client);
            }

            LogServer("Client connected from " + client.Address);
            RefreshClientList();
            return client;
        }

        // ===================== Step 4 — Handle one client =====================

        private async Task HandleClientAsync(ConnectedClient client, CancellationToken token)
        {
            try
            {
                NetworkStream stream = client.Tcp.GetStream();
                byte[] buffer = new byte[2048];
                string received = ""; // text that is not a complete message yet

                while (!token.IsCancellationRequested)
                {
                    int bytesRead = await stream.ReadAsync(buffer, 0, buffer.Length, token);

                    if (bytesRead == 0)
                        break; // the client closed the connection

                    received += Encoding.UTF8.GetString(buffer, 0, bytesRead);

                    // Message framing: every message ends with '\n'
                    int end;
                    while ((end = received.IndexOf('\n')) >= 0)
                    {
                        string message = received.Substring(0, end).TrimEnd('\r');
                        received = received.Substring(end + 1);

                        await ProcessMessageAsync(client, stream, message, token);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Server is stopping.
            }
            catch (IOException ex)
            {
                if (!token.IsCancellationRequested)
                    LogServer(client.Name + ": connection lost (" + ex.Message + ")");
            }
            catch (ObjectDisposedException)
            {
                // Connection was closed by the server.
            }
            finally
            {
                RemoveClient(client);
            }
        }

        /// <summary>Reads "TYPE|text" and answers the client.</summary>
        private async Task ProcessMessageAsync(
            ConnectedClient client, NetworkStream stream, string message, CancellationToken token)
        {
            string[] parts = message.Split(new[] { '|' }, 2);
            string type = parts[0];
            string text = parts.Length > 1 ? parts[1].Trim() : "";

            switch (type)
            {
                case "HELLO": // the client tells us its name
                    lock (_clientsLock)
                    {
                        client.Name = text.Length == 0 ? "Unnamed terminal" : text;
                    }
                    LogServer(client.Name + " joined (" + client.Address + ")");
                    RefreshClientList();
                    await SendTextAsync(stream, "INFO|Welcome " + client.Name + "! You are connected to NEXA HR.", token);
                    break;

                case "UPDATE": // employee update notice
                    if (text.Length == 0)
                    {
                        await SendTextAsync(stream, "ERROR|The update is empty.", token);
                        break;
                    }
                    LogServer("Update from " + client.Name + ": " + text);
                    await SendTextAsync(stream, "INFO|Server received your update.", token); // confirmation
                    await BroadcastAsync("NOTICE|" + client.Name + ": " + text, token);    // to everyone
                    break;

                case "LOOKUP": // search an employee in the database
                    LogServer(client.Name + " looked up: " + text);
                    try
                    {
                        string result = await Database.LookupEmployeeAsync(text, token);
                        foreach (string line in result.Split('\n'))
                            await SendTextAsync(stream, "RESULT|" + line.TrimEnd('\r'), token);
                    }
                    catch (Exception ex) when (!(ex is OperationCanceledException) && !(ex is IOException))
                    {
                        LogServer("Lookup failed: " + ex.Message);
                        await SendTextAsync(stream, "ERROR|Lookup failed: " + ex.Message, token);
                    }
                    break;

                default:
                    await SendTextAsync(stream, "ERROR|Unknown request: " + type, token);
                    break;
            }
        }

        // ===================== Step 5 — Send helper =====================

        private async Task SendTextAsync(NetworkStream stream, string text, CancellationToken token)
        {
            // One line = one message, so remove any line breaks inside the text
            text = text.Replace("\r", " ").Replace("\n", " ");

            byte[] data = Encoding.UTF8.GetBytes(text + "\n");
            await stream.WriteAsync(data, 0, data.Length, token);
        }

        // ===================== Broadcast =====================

        private List<ConnectedClient> GetClientsSnapshot()
        {
            lock (_clientsLock)
            {
                return _clients.ToList(); // copy, so we do not hold the lock while sending
            }
        }

        private async Task BroadcastAsync(string message, CancellationToken token)
        {
            foreach (ConnectedClient client in GetClientsSnapshot())
            {
                try
                {
                    await SendTextAsync(client.Tcp.GetStream(), message, token);
                }
                catch (Exception ex)
                {
                    // This client may have just disconnected; the others still get the message.
                    LogServer("Could not send to " + client.Name + ": " + ex.Message);
                }
            }
        }

        private async void btnBroadcast_Click(object sender, EventArgs e)
        {
            if (_serverCts == null)
            {
                MessageBox.Show("Start the server first.");
                return;
            }

            string message = txtServerMessage.Text.Trim();
            if (message.Length == 0)
            {
                MessageBox.Show("Type an announcement first.");
                return;
            }

            await BroadcastAsync("ANNOUNCE|HR Head Office: " + message, _serverCts.Token);
            LogServer("Broadcast sent: " + message);
            txtServerMessage.Clear();
        }

        // ===================== Remove client safely =====================

        private void RemoveClient(ConnectedClient client)
        {
            bool removed;
            lock (_clientsLock)
            {
                removed = _clients.Remove(client);
            }

            client.Tcp.Close();

            if (removed)
            {
                LogServer(client.Name + " disconnected.");
                RefreshClientList();
            }
        }

        private void btnDisconnectClient_Click(object sender, EventArgs e)
        {
            ConnectedClient selected = lstClients.SelectedItem as ConnectedClient;
            if (selected == null)
            {
                MessageBox.Show("Select a client in the list first.");
                return;
            }

            selected.Tcp.Close(); // its HandleClientAsync ends and removes it
        }

        // ===================== Stop the server =====================

        private async void btnStopServer_Click(object sender, EventArgs e)
        {
            if (_serverCts == null)
                return;

            btnStopServer.Enabled = false;

            // Tell the clients first, so they can close their side
            await BroadcastAsync("SHUTDOWN|The server is shutting down.", _serverCts.Token);
            await Task.Delay(500);

            StopServer();
        }

        private void StopServer()
        {
            if (_listener == null)
                return;

            _serverCts.Cancel();   // stops the loops
            _listener.Stop();      // stops accepting clients
            CloseAllClients();     // closes every connection

            _serverCts.Dispose();
            _serverCts = null;
            _listener = null;

            LogServer("Server stopped.");
            SetServerState(false);
            RefreshClientList();
        }

        private void CloseAllClients()
        {
            lock (_clientsLock)
            {
                foreach (ConnectedClient client in _clients)
                    client.Tcp.Close();

                _clients.Clear();
            }
        }

        private void NetworkServerForm_FormClosing(object sender, FormClosingEventArgs e)
        {
            StopServer(); // never leave the port or connections open
        }

        // ===================== Thread-safe UI updates =====================

        /// <summary>Lab 13 "UI-safe log helper". Can be called from any thread.</summary>
        private void LogServer(string message)
        {
            if (IsDisposed)
                return;

            if (lstServerLog.InvokeRequired)
            {
                try
                {
                    lstServerLog.Invoke(new Action(() => LogServer(message)));
                }
                catch (ObjectDisposedException) { }   // window was closed
                catch (InvalidOperationException) { }
                return;
            }

            lstServerLog.Items.Add(DateTime.Now.ToString("HH:mm:ss") + "  " + message);
            lstServerLog.TopIndex = lstServerLog.Items.Count - 1; // scroll to the newest line
        }

        private void RefreshClientList()
        {
            if (IsDisposed)
                return;

            if (lstClients.InvokeRequired)
            {
                try
                {
                    lstClients.Invoke(new Action(RefreshClientList));
                }
                catch (ObjectDisposedException) { }
                catch (InvalidOperationException) { }
                return;
            }

            List<ConnectedClient> clients = GetClientsSnapshot();
            lstClients.Items.Clear();
            foreach (ConnectedClient client in clients)
                lstClients.Items.Add(client);

            lblClientCount.Text = "Connected clients: " + clients.Count;
        }

        private void SetServerState(bool running)
        {
            btnStartServer.Enabled = !running;
            btnStopServer.Enabled = running;
            btnBroadcast.Enabled = running;
            btnDisconnectClient.Enabled = running;
            txtPort.Enabled = !running;
            chkAllowLan.Enabled = !running;

            if (running)
            {
                lblServerStatus.Text = chkAllowLan.Checked
                    ? "● Listening – clients connect to " + NetworkUi.LocalIPv4Addresses() + " : " + txtPort.Text.Trim()
                    : "● Listening – clients connect to 127.0.0.1 : " + txtPort.Text.Trim();
                lblServerStatus.ForeColor = NetworkUi.Green;
            }
            else
            {
                lblServerStatus.Text = "● Stopped";
                lblServerStatus.ForeColor = NetworkUi.Muted;
            }
        }

        // ===================== Screen design (controls only) =====================

        private void BuildScreen()
        {
            Text = "NEXA Server – HR Head Office";
            BackColor = NetworkUi.Pale;
            Font = new Font("Segoe UI", 9F);
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1100, 700);
            MinimumSize = new Size(900, 560);

            // Settings row
            FlowLayoutPanel settings = NetworkUi.MakeRow();
            txtPort = NetworkUi.MakeTextBox("5055", 70);
            chkAllowLan = new CheckBox
            {
                Text = "Allow LAN clients",
                AutoSize = true,
                ForeColor = NetworkUi.Navy,
                Margin = new Padding(6, 10, 12, 0)
            };
            btnStartServer = NetworkUi.MakeButton("Start server", NetworkUi.Green, 115);
            btnStopServer = NetworkUi.MakeButton("Stop server", NetworkUi.Red, 115);
            btnStartServer.Click += btnStartServer_Click;
            btnStopServer.Click += btnStopServer_Click;
            settings.Controls.AddRange(new Control[]
            {
                NetworkUi.MakeLabel("Port:"), txtPort, chkAllowLan, btnStartServer, btnStopServer
            });

            // Status row
            lblServerStatus = NetworkUi.MakeLabel("");
            Panel status = new Panel { Dock = DockStyle.Top, Height = 30 };
            lblServerStatus.Location = new Point(16, 6);
            status.Controls.Add(lblServerStatus);

            // Left: connected clients
            lstClients = NetworkUi.MakeListBox();
            lblClientCount = new Label { Dock = DockStyle.Top, Height = 22, Text = "Connected clients: 0" };
            btnDisconnectClient = NetworkUi.MakeButton("Disconnect selected client", NetworkUi.Muted, 200);
            btnDisconnectClient.Dock = DockStyle.Bottom;
            btnDisconnectClient.Click += btnDisconnectClient_Click;
            Panel clientsPanel = new Panel { Dock = DockStyle.Fill };
            clientsPanel.Controls.Add(lstClients);
            clientsPanel.Controls.Add(btnDisconnectClient);
            clientsPanel.Controls.Add(lblClientCount);

            // Right: server log
            lstServerLog = NetworkUi.MakeListBox();

            TableLayoutPanel middle = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                Padding = new Padding(10, 4, 10, 4)
            };
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 38));
            middle.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 62));
            middle.Controls.Add(NetworkUi.MakeGroup("Connected department terminals", clientsPanel), 0, 0);
            middle.Controls.Add(NetworkUi.MakeGroup("Server log", lstServerLog), 1, 0);

            // Bottom: broadcast + open clients
            FlowLayoutPanel bottom = NetworkUi.MakeRow();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = 50;
            txtServerMessage = NetworkUi.MakeTextBox("", 380);
            btnBroadcast = NetworkUi.MakeButton("Broadcast to all", NetworkUi.Purple, 140);
            btnBroadcast.Click += btnBroadcast_Click;
            Button btnOpenClient = NetworkUi.MakeButton("Open client window", NetworkUi.Blue, 160);
            btnOpenClient.Click += (s, e) => new NetworkClientForm().Show();
            Button btnLaunchClient = NetworkUi.MakeButton("Launch client app", NetworkUi.Blue, 150);
            btnLaunchClient.Click += (s, e) => Process.Start(Application.ExecutablePath, "/client");
            bottom.Controls.AddRange(new Control[]
            {
                NetworkUi.MakeLabel("Announcement:"), txtServerMessage, btnBroadcast, btnOpenClient, btnLaunchClient
            });

            // The control added LAST is placed at the very top.
            Controls.Add(middle);
            Controls.Add(bottom);
            Controls.Add(status);
            Controls.Add(settings);
            Controls.Add(NetworkUi.MakeHeader("NEXA Server – HR Head Office",
                "Receives employee updates and lookups from department terminals and broadcasts HR announcements."));
        }
    }
}
