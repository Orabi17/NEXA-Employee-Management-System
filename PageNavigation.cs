using System;
using System.Windows.Forms;

namespace NEXA
{
    /// <summary>
    /// Modeless single-active-page navigation. Old pages are disposed after
    /// navigation so hidden forms do not accumulate and slow application exit.
    /// </summary>
    internal static class PageNavigation
    {
        private static LoginForm loginForm;
        private static Form activePage;
        private static bool exiting;

        public static void RegisterLogin(LoginForm login)
        {
            loginForm = login;
        }

        public static void StartSession(LoginForm login, Form firstPage)
        {
            loginForm = login;
            Open(null, firstPage);
            login.Hide();
        }

        public static bool Open(Form current, Form next)
        {
            if (next == null || exiting)
                return false;

            if (current != null && current.GetType() == next.GetType())
            {
                next.Dispose();
                current.Activate();
                return false;
            }

            next.StartPosition = FormStartPosition.CenterScreen;
            next.WindowState = FormWindowState.Maximized;
            next.FormClosing += ActivePage_FormClosing;

            activePage = next;
            next.Show();
            next.Activate();

            if (current != null && !current.IsDisposed)
            {
                // Dispose the previous page after its click event has returned.
                current.Hide();
                current.BeginInvoke(new Action(() =>
                {
                    if (!current.IsDisposed)
                        current.Dispose();
                }));
            }

            return false;
        }

        public static void Logout()
        {
            if (exiting)
                return;

            Form oldPage = activePage;
            activePage = null;
            Session.End();

            if (oldPage != null && !oldPage.IsDisposed)
            {
                oldPage.Hide();
                oldPage.Dispose();
            }

            if (loginForm != null && !loginForm.IsDisposed)
            {
                loginForm.ResetAfterLogout();
                loginForm.Show();
                loginForm.WindowState = FormWindowState.Maximized;
                loginForm.Activate();
            }
        }

        private static void ActivePage_FormClosing(object sender, FormClosingEventArgs e)
        {
            if (exiting)
                return;

            if (e.CloseReason == CloseReason.UserClosing)
            {
                exiting = true;
                // LoginForm is the application's main message-loop form.
                Application.Exit();
            }
        }
    }
}
