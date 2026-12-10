using System;
using System.Drawing;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Windows.Forms;

namespace NEXA
{
    /// <summary>Small helpers that only build the look of the network windows.</summary>
    internal static class NetworkUi
    {
        public static readonly Color Navy = Color.FromArgb(6, 40, 62);
        public static readonly Color Blue = Color.FromArgb(35, 105, 145);
        public static readonly Color Green = Color.FromArgb(35, 125, 75);
        public static readonly Color Red = Color.FromArgb(180, 55, 55);
        public static readonly Color Muted = Color.FromArgb(100, 115, 130);
        public static readonly Color Purple = Color.FromArgb(110, 70, 150);
        public static readonly Color Pale = Color.FromArgb(245, 247, 250);

        public static Button MakeButton(string text, Color color, int width)
        {
            Button button = new Button
            {
                Text = text,
                Width = width,
                Height = 32,
                BackColor = color,
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                Margin = new Padding(3)
            };
            button.FlatAppearance.BorderSize = 0;
            return button;
        }

        public static Label MakeLabel(string text)
        {
            return new Label
            {
                Text = text,
                AutoSize = true,
                ForeColor = Navy,
                Font = new Font("Segoe UI", 9F, FontStyle.Bold),
                Margin = new Padding(3, 10, 3, 0)
            };
        }

        public static TextBox MakeTextBox(string text, int width)
        {
            return new TextBox
            {
                Text = text,
                Width = width,
                Font = new Font("Segoe UI", 9.5F),
                Margin = new Padding(3, 6, 8, 3)
            };
        }

        public static ListBox MakeListBox()
        {
            return new ListBox
            {
                Dock = DockStyle.Fill,
                Font = new Font("Consolas", 9F),
                IntegralHeight = false,
                HorizontalScrollbar = true,
                BorderStyle = BorderStyle.FixedSingle
            };
        }

        public static GroupBox MakeGroup(string title, Control content)
        {
            GroupBox group = new GroupBox
            {
                Text = title,
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                ForeColor = Navy,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold),
                Padding = new Padding(10)
            };
            group.Controls.Add(content);
            return group;
        }

        public static Panel MakeHeader(string title, string subtitle)
        {
            Panel header = new Panel { Dock = DockStyle.Top, Height = 74, BackColor = Color.White };
            header.Controls.Add(new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                ForeColor = Navy,
                AutoSize = true,
                Location = new Point(18, 8)
            });
            header.Controls.Add(new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 9F),
                ForeColor = Muted,
                AutoSize = true,
                Location = new Point(20, 45)
            });
            return header;
        }

        public static FlowLayoutPanel MakeRow()
        {
            return new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                Height = 46,
                BackColor = Color.White,
                Padding = new Padding(12, 4, 12, 0),
                WrapContents = false
            };
        }

        /// <summary>The IPv4 addresses of this PC, so LAN clients know where to connect.</summary>
        public static string LocalIPv4Addresses()
        {
            try
            {
                string[] addresses = Dns.GetHostAddresses(Dns.GetHostName())
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a))
                    .Select(a => a.ToString())
                    .ToArray();

                return addresses.Length == 0 ? "127.0.0.1" : string.Join(", ", addresses);
            }
            catch (SocketException)
            {
                return "127.0.0.1";
            }
        }
    }
}
