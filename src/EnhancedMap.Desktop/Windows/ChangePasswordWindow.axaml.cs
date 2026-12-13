using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using EnhancedMap.Core;
using EnhancedMap.Core.Network;

namespace EnhancedMap.Desktop.Windows
{
    public partial class ChangePasswordWindow : Window
    {
        // The server replies with exactly this message when the password was updated.
        // Anything else is shown to the user as a human readable error.
        private const string SuccessMessage = "PASSWORDCHANGED";

        private readonly DispatcherTimer _timeout;
        private bool _requestPending;

        public ChangePasswordWindow()
        {
            InitializeComponent();

            _timeout = new DispatcherTimer {Interval = TimeSpan.FromSeconds(15)};
            _timeout.Tick += OnTimeout;

            EventSink.ServerResponseMessageEvent += OnServerResponse;

            Opened += (s, e) => Prepare();

            Closing += (s, e) =>
            {
                e.Cancel = true;
                Hide();
            };
        }

        /// <summary>
        ///     Clears the fields and re-reads the current connection state. Called every time
        ///     the window is shown.
        /// </summary>
        public void Prepare()
        {
            _requestPending = false;
            _timeout.Stop();

            CurrentPasswordBox.Text = string.Empty;
            NewPasswordBox.Text = string.Empty;
            ConfirmPasswordBox.Text = string.Empty;

            if (NetworkManager.SocketClient.IsConnected)
            {
                string username = Global.SettingsCollection["username"].ToString();
                AccountText.Text = $"Change the password for '{username}'. Enter the current password to confirm it is you.";
                ChangeButton.IsEnabled = true;
                SetStatus(string.Empty, false);
            }
            else
            {
                AccountText.Text = "You are not connected to the server.";
                ChangeButton.IsEnabled = false;
                SetStatus("Connect to the server before changing your password.", false);
            }
        }

        private void OnChangeClick(object sender, RoutedEventArgs e)
        {
            if (!NetworkManager.SocketClient.IsConnected)
            {
                SetStatus("You are not connected to the server.", false);
                return;
            }

            string current = CurrentPasswordBox.Text ?? string.Empty;
            string password = NewPasswordBox.Text ?? string.Empty;
            string confirm = ConfirmPasswordBox.Text ?? string.Empty;

            if (current.Length == 0 || password.Length == 0)
            {
                SetStatus("Enter your current password and the new password.", false);
                return;
            }

            if (password.Length > 16)
            {
                SetStatus("Max password length is 16 characters.", false);
                return;
            }

            if (password != confirm)
            {
                SetStatus("The new passwords do not match.", false);
                return;
            }

            if (password == current)
            {
                SetStatus("The new password must be different from the current one.", false);
                return;
            }

            _requestPending = true;
            ChangeButton.IsEnabled = false;
            _timeout.Start();
            SetStatus("Changing password...", true);

            NetworkManager.SocketClient.Send(new PRemoteMessage(ServerMessageType.Normal, "changepassword", new List<string> {current, password}));
        }

        private void OnServerResponse(object sender, ResponseServerEntry e)
        {
            if (!_requestPending)
                return;

            Dispatcher.UIThread.Post(() =>
            {
                if (!_requestPending)
                    return;

                _requestPending = false;
                _timeout.Stop();
                ChangeButton.IsEnabled = NetworkManager.SocketClient.IsConnected;

                if (e.Message == SuccessMessage)
                {
                    string password = NewPasswordBox.Text ?? string.Empty;
                    Global.SettingsCollection["password"] = password;

                    if (Global.MainWindow is MainWindow main)
                        main.SettingsWindow.SetPassword(password);

                    CurrentPasswordBox.Text = string.Empty;
                    NewPasswordBox.Text = string.Empty;
                    ConfirmPasswordBox.Text = string.Empty;
                    SetStatus("Password changed.", true);
                }
                else
                {
                    SetStatus(string.IsNullOrWhiteSpace(e.Message) ? "The server rejected the password change." : e.Message, false);
                }
            });
        }

        private void OnTimeout(object sender, EventArgs e)
        {
            if (!_requestPending)
                return;

            _requestPending = false;
            _timeout.Stop();
            ChangeButton.IsEnabled = NetworkManager.SocketClient.IsConnected;
            SetStatus("The server did not respond. It may not support changing passwords; ask an administrator to use 'setpassword'.", false);
        }

        private void SetStatus(string message, bool success)
        {
            StatusText.Text = message;
            StatusText.Foreground = success ? Brush.Parse("#7FB77E") : Brush.Parse("#D9534F");

            if (string.IsNullOrEmpty(message))
                StatusText.Foreground = Brush.Parse("#9AA3B2");
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            _requestPending = false;
            _timeout.Stop();
            Hide();
        }
    }
}
