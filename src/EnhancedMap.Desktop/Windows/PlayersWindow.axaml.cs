using System;
using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using EnhancedMap.Core;
using EnhancedMap.Core.MapObjects;

namespace EnhancedMap.Desktop.Windows
{
    /// <summary>
    ///     Live list of the users connected to the current room (see <see cref="RoomUsers" />).
    ///     A user can be followed (the map keeps centering on them) or centered on once.
    /// </summary>
    public partial class PlayersWindow : Window
    {
        private readonly List<string> _names = new List<string>();
        private readonly DispatcherTimer _refreshTimer;
        private bool _refreshing;

        public PlayersWindow()
        {
            InitializeComponent();

            RoomUsers.UserConnected += (s, e) => OnRoomUsersChanged();
            RoomUsers.UserDisconnected += (s, e) => OnRoomUsersChanged();
            RoomUsers.Cleared += (s, e) => OnRoomUsersChanged();

            _refreshTimer = new DispatcherTimer {Interval = TimeSpan.FromSeconds(1)};
            _refreshTimer.Tick += (s, e) =>
            {
                if (IsVisible)
                    Refresh();
            };

            Opened += (s, e) =>
            {
                _refreshTimer.Start();
                Refresh();
            };

            Closing += (s, e) =>
            {
                e.Cancel = true;
                Hide();
            };
        }

        /// <summary>Rebuilds the list, keeping the current selection.</summary>
        public void Refresh()
        {
            if (_refreshing || !IsVisible)
                return;

            _refreshing = true;

            string selected = SelectedName();

            _names.Clear();
            PlayersList.Items.Clear();

            UserObject[] users = RoomUsers.All;
            for (int i = 0; i < users.Length; i++)
            {
                _names.Add(users[i].Name);
                PlayersList.Items.Add(Describe(users[i]));
            }

            if (!string.IsNullOrEmpty(selected))
            {
                int index = _names.IndexOf(selected);
                if (index >= 0)
                    PlayersList.SelectedIndex = index;
            }

            StatusText.Text = users.Length == 0 ? "No other users in this room." : $"{users.Length} user(s) in this room.";
            UpdateState();

            _refreshing = false;
        }

        private static string Describe(UserObject user)
        {
            string position = user.InGame ? $"({user.Position.X}, {user.Position.Y})  map {user.Map}" : "position unknown";
            bool following = Global.TrackedUser != null && string.Equals(Global.TrackedUser.Name, user.Name, StringComparison.OrdinalIgnoreCase);
            return following ? $"{user.Name}  —  {position}  (following)" : $"{user.Name}  —  {position}";
        }

        private string SelectedName()
        {
            int index = PlayersList.SelectedIndex;
            return index >= 0 && index < _names.Count ? _names[index] : null;
        }

        private UserObject SelectedUser()
        {
            return RoomUsers.Get(SelectedName());
        }

        private void UpdateState()
        {
            UserObject user = SelectedUser();
            bool following = Global.TrackedUser != null;

            FollowButton.IsEnabled = user != null;
            CenterButton.IsEnabled = user != null && user.InGame;
            StopButton.IsEnabled = following;

            FollowingText.Text = following ? $"Following: {Global.TrackedUser.Name}" : "Not following anyone.";
        }

        private void OnRoomUsersChanged()
        {
            Dispatcher.UIThread.Post(Refresh);
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_refreshing)
                UpdateState();
        }

        private void OnPlayersDoubleTapped(object sender, TappedEventArgs e)
        {
            FollowSelected();
        }

        private void OnFollowClick(object sender, RoutedEventArgs e)
        {
            FollowSelected();
        }

        private void FollowSelected()
        {
            UserObject user = SelectedUser();
            if (user == null)
                return;

            Global.CenterOn(user);
            RequestMainRefresh();
            Refresh();
        }

        private void OnCenterClick(object sender, RoutedEventArgs e)
        {
            UserObject user = SelectedUser();
            if (user == null || !user.InGame)
                return;

            // Center once: stop following, then jump the view to the user's last known position.
            Global.CenterOnce(user);
            RequestMainRefresh();
            Refresh();
        }

        private void OnStopClick(object sender, RoutedEventArgs e)
        {
            Global.CenterOn(null);
            Refresh();
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private static void RequestMainRefresh()
        {
            if (Global.MainWindow is MainWindow main)
                main.RequestRefresh();
        }
    }
}
