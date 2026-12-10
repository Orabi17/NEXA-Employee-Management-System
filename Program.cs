using System;
using System.Windows.Forms;

namespace NEXA
{
    internal static class Program
    {
        /// <summary>
        /// NEXA.exe          → full NEXA application (login, database pages,
        ///                     Network Center = TCP server)
        /// NEXA.exe /client  → stand-alone NEXA department terminal (TCP client
        ///                     application, no database login needed)
        /// </summary>
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            // "NEXA.exe /client" opens only the client window
            if (args.Length > 0 && args[0].ToLower() == "/client")
                Application.Run(new NetworkClientForm());
            else
                Application.Run(new LoginForm());
        }
    }
}
