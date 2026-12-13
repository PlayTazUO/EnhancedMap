using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using EnhancedMap.Core;
using EnhancedMap.Core.Network;

namespace EnhancedMap.Desktop.Windows
{
    public partial class RoomManagerWindow : Window
    {
        private const string RoomPrefix = "LSTROM|";
        private const string RoomsEnd = "LSTROM_END";
        private const string MemberPrefix = "LSTRMU|";
        private const string MembersEnd = "LSTRMU_END";

        private static readonly string[] PrivilegeOptions = {"Normal", "Room admin", "Server admin"};

        private sealed class RoomEntry
        {
            public string Name;
            public int Accounts;
            public int Online;
            public bool HasPassword;
        }

        private sealed class MemberEntry
        {
            public string Name;
            public int Level;
            public bool Banned;
            public bool Online;
        }

        private readonly List<RoomEntry> _rooms = new List<RoomEntry>();
        private readonly List<MemberEntry> _members = new List<MemberEntry>();
        private RoomEntry _selected;
        private bool _loadingRooms;
        private bool _awaitingMembers;
        private string _awaitingPasswordFor;
        private bool _confirmingDelete;
        private string _pendingSelectName;

        public RoomManagerWindow()
        {
            InitializeComponent();

            EventSink.ServerResponseMessageEvent += OnServerResponse;

            Closing += (s, e) =>
            {
                e.Cancel = true;
                Hide();
            };

            SetMode(true);
            ApplyAccessLevel();
        }

        private bool IsRoomAdmin => NetworkManager.SocketClient.IsConnected &&
                                    NetworkManager.SocketClient.AccessLevel >= AccessLevel.RoomAdmin;

        private bool IsServerAdmin => NetworkManager.SocketClient.IsConnected &&
                                      NetworkManager.SocketClient.AccessLevel >= AccessLevel.ServerAdmin;

        // ---------------------------------------------------------------- server commands

        private void SendCommand(string keyword, params string[] args)
        {
            if (!NetworkManager.SocketClient.IsConnected)
            {
                AppendOutput("Not connected to the server.");
                return;
            }

            NetworkManager.SocketClient.Send(new PRemoteMessage(ServerMessageType.Normal, keyword, args.ToList()));
        }

        public void Refresh()
        {
            ApplyAccessLevel();

            _pendingSelectName = _selected?.Name;

            RoomList.Items.Clear();
            _rooms.Clear();
            _members.Clear();
            MemberList.Items.Clear();
            _selected = null;
            _loadingRooms = false;
            _awaitingMembers = false;
            _awaitingPasswordFor = null;
            SetMode(true);

            if (!NetworkManager.SocketClient.IsConnected)
            {
                StatusText.Text = "Not connected.";
                return;
            }

            if (!IsRoomAdmin)
            {
                StatusText.Text = "Room admin access required.";
                return;
            }

            StatusText.Text = "Loading...";
            _loadingRooms = true;
            SendCommand("listrooms");
        }

        private void OnServerResponse(object sender, ResponseServerEntry e)
        {
            Dispatcher.UIThread.Post(() => HandleResponse(e.Message));
        }

        private void HandleResponse(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;

            if (message.StartsWith(RoomPrefix, StringComparison.Ordinal))
            {
                HandleRoomLine(message);
                return;
            }

            if (message == RoomsEnd)
            {
                HandleRoomsEnd();
                return;
            }

            if (message.StartsWith(MemberPrefix, StringComparison.Ordinal))
            {
                HandleMemberLine(message);
                return;
            }

            if (message == MembersEnd)
            {
                HandleMembersEnd();
                return;
            }

            // Other managers share the same response stream.
            if (message.StartsWith("LSTUSR|", StringComparison.Ordinal) || message == "LSTUSR_END")
                return;

            if (HandlePasswordResponse(message))
                return;

            AppendOutput(message);
        }

        private void HandleRoomLine(string message)
        {
            if (!_loadingRooms)
                return;

            string[] parts = message.Split('|');
            if (parts.Length < 2 || string.IsNullOrEmpty(parts[1]))
                return;

            if (_rooms.Any(r => r.Name == parts[1]))
                return;

            var entry = new RoomEntry {Name = parts[1]};
            if (parts.Length >= 5)
            {
                entry.Accounts = int.TryParse(parts[2], out int accounts) ? accounts : 0;
                entry.Online = int.TryParse(parts[3], out int online) ? online : 0;
                entry.HasPassword = parts[4].Equals("true", StringComparison.OrdinalIgnoreCase);
            }

            _rooms.Add(entry);
            RoomList.Items.Add(CreateRoomRow(entry));
        }

        private void HandleRoomsEnd()
        {
            if (!_loadingRooms)
                return;

            _loadingRooms = false;
            StatusText.Text = _rooms.Count == 1 ? "1 room" : $"{_rooms.Count} rooms";

            if (_pendingSelectName == null)
                return;

            RoomEntry match = _rooms.FirstOrDefault(r => r.Name == _pendingSelectName);
            _pendingSelectName = null;
            if (match == null)
                return;

            foreach (object item in RoomList.Items)
            {
                if (item is ListBoxItem row && row.Tag == match)
                {
                    RoomList.SelectedItem = row;
                    break;
                }
            }
        }

        private void HandleMemberLine(string message)
        {
            if (!_awaitingMembers)
                return;

            string[] parts = message.Split('|');
            if (parts.Length < 3 || string.IsNullOrEmpty(parts[1]))
                return;

            if (_members.Any(m => m.Name == parts[1]))
                return;

            var entry = new MemberEntry
            {
                Name = parts[1],
                Level = int.TryParse(parts[2], out int level) ? level : 0
            };

            if (parts.Length >= 4)
                entry.Banned = parts[3].Equals("true", StringComparison.OrdinalIgnoreCase);
            if (parts.Length >= 5)
                entry.Online = parts[4].Equals("true", StringComparison.OrdinalIgnoreCase);

            _members.Add(entry);
            MemberList.Items.Add(CreateMemberRow(entry));
        }

        private void HandleMembersEnd()
        {
            if (!_awaitingMembers)
                return;

            _awaitingMembers = false;
            if (_members.Count == 0)
                AppendOutput("No accounts are assigned to this room.");
        }

        private bool HandlePasswordResponse(string message)
        {
            if (_awaitingPasswordFor == null)
                return false;

            if (message.StartsWith("Password: ", StringComparison.Ordinal))
            {
                PasswordBox.Text = message.Substring("Password: ".Length);
                PasswordBox.PasswordChar = '\0';
                _awaitingPasswordFor = null;
                return true;
            }

            if (message == "Password not exists for this room")
            {
                PasswordBox.Text = string.Empty;
                PasswordBox.PasswordChar = '*';
                _awaitingPasswordFor = null;
                AppendOutput(message);
                return true;
            }

            if (message == "You haven't right privileges." || message == "Room not exists.")
            {
                _awaitingPasswordFor = null;
                AppendOutput(message);
                return true;
            }

            return false;
        }

        // ---------------------------------------------------------------- list / form

        private static ListBoxItem CreateRoomRow(RoomEntry entry)
        {
            var grid = new Grid {ColumnDefinitions = new ColumnDefinitions("180,80,70,*")};
            AddCell(grid, 0, entry.Name);
            AddCell(grid, 1, entry.Accounts.ToString());
            AddCell(grid, 2, entry.Online.ToString());
            AddCell(grid, 3, entry.HasPassword ? "Password set" : "Open");
            return new ListBoxItem {Content = grid, Tag = entry};
        }

        private static ListBoxItem CreateMemberRow(MemberEntry entry)
        {
            var grid = new Grid {ColumnDefinitions = new ColumnDefinitions("160,110,*")};
            AddCell(grid, 0, entry.Name);
            AddCell(grid, 1, PrivilegeOptions[Math.Clamp(entry.Level, 0, PrivilegeOptions.Length - 1)]);
            AddCell(grid, 2, entry.Banned ? "Banned" : entry.Online ? "Online" : "Offline");
            return new ListBoxItem {Content = grid, Tag = entry};
        }

        private static void AddCell(Grid grid, int column, string text)
        {
            var label = new TextBlock
            {
                Text = text ?? string.Empty,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(6, 2, 6, 2),
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            Grid.SetColumn(label, column);
            grid.Children.Add(label);
        }

        private void ApplyAccessLevel()
        {
            bool connected = NetworkManager.SocketClient.IsConnected;
            AccessLevel level = connected ? NetworkManager.SocketClient.AccessLevel : AccessLevel.Normal;

            RoleText.Text = !connected
                ? "Offline"
                : level >= AccessLevel.ServerAdmin
                    ? "Server admin"
                    : level >= AccessLevel.RoomAdmin
                        ? "Room admin"
                        : "No access";

            AccessNote.Text = level >= AccessLevel.ServerAdmin
                ? "You can create and delete rooms and manage the password of any room (password-only login mode)."
                : level >= AccessLevel.RoomAdmin
                    ? "You can view your room's members and manage its password (password-only login mode)."
                    : "Room admin access is required.";

            RefreshButton.IsEnabled = connected && level >= AccessLevel.RoomAdmin;
            NewButton.IsVisible = level >= AccessLevel.ServerAdmin;

            SetMode(_selected == null);
        }

        private void SetMode(bool isNew)
        {
            _confirmingDelete = false;
            RemoveButton.Content = "Delete room";

            bool roomAdmin = IsRoomAdmin;
            bool serverAdmin = IsServerAdmin;

            FormTitle.Text = isNew ? "New room" : _selected?.Name ?? "Room";
            PasswordLabel.Text = isNew ? "Password (optional)" : "Room password";

            RoomNameBox.IsReadOnly = !isNew;
            RoomNameBox.IsEnabled = isNew && serverAdmin;

            AddButton.IsVisible = isNew && serverAdmin;
            PasswordButtons.IsVisible = !isNew && roomAdmin;
            PasswordBox.IsEnabled = roomAdmin;

            bool showRoomActions = !isNew && serverAdmin;
            ActionsSeparator.IsVisible = showRoomActions;
            ActionsPanel.IsVisible = showRoomActions;

            bool showMembers = !isNew && roomAdmin;
            MembersLabel.IsVisible = showMembers;
            MembersBorder.IsVisible = showMembers;

            if (isNew)
            {
                RoomNameBox.Text = string.Empty;
                PasswordBox.Text = string.Empty;
                PasswordBox.PasswordChar = '*';
            }
            else if (_selected != null)
            {
                RoomNameBox.Text = _selected.Name;
                PasswordBox.Text = string.Empty;
                PasswordBox.PasswordChar = '*';
            }
        }

        private void SelectRoom(RoomEntry entry)
        {
            _selected = entry;
            SetMode(false);

            RoomNameBox.Text = entry.Name;
            PasswordBox.Text = string.Empty;
            RequestMembers(entry.Name);
        }

        private void RequestMembers(string room)
        {
            _members.Clear();
            MemberList.Items.Clear();

            if (!NetworkManager.SocketClient.IsConnected)
            {
                _awaitingMembers = false;
                return;
            }

            _awaitingMembers = true;
            SendCommand("listroomusers", room);
        }

        // ---------------------------------------------------------------- events

        private void OnRefreshClick(object sender, RoutedEventArgs e)
        {
            Refresh();
        }

        private void OnNewClick(object sender, RoutedEventArgs e)
        {
            if (!IsServerAdmin)
                return;

            RoomList.SelectedItem = null;
            _selected = null;
            SetMode(true);
        }

        private void OnCloseClick(object sender, RoutedEventArgs e)
        {
            Hide();
        }

        private void OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (RoomList.SelectedItem is ListBoxItem item && item.Tag is RoomEntry entry)
                SelectRoom(entry);
        }

        private void OnAddClick(object sender, RoutedEventArgs e)
        {
            if (!IsServerAdmin)
                return;

            string name = RoomNameBox.Text?.Trim() ?? string.Empty;
            string password = PasswordBox.Text ?? string.Empty;

            if (string.IsNullOrEmpty(name))
            {
                AppendOutput("Room name is required.");
                return;
            }

            if (name.Contains("|"))
            {
                AppendOutput("Room name cannot contain '|'.");
                return;
            }

            if (string.IsNullOrEmpty(password))
                SendCommand("addroom", name);
            else
                SendCommand("addroom", name, password);

            Refresh();
        }

        private void OnSetPasswordClick(object sender, RoutedEventArgs e)
        {
            if (_selected == null || !IsRoomAdmin)
                return;

            string password = PasswordBox.Text ?? string.Empty;
            if (string.IsNullOrEmpty(password))
            {
                AppendOutput("Enter the new password first.");
                return;
            }

            SendCommand("setroompassword", _selected.Name, password);
        }

        private void OnShowPasswordClick(object sender, RoutedEventArgs e)
        {
            if (_selected == null || !IsRoomAdmin)
                return;

            if (!NetworkManager.SocketClient.IsConnected)
                return;

            _awaitingPasswordFor = _selected.Name;
            SendCommand("getroompassword", _selected.Name);
        }

        private void OnRemoveClick(object sender, RoutedEventArgs e)
        {
            if (_selected == null || !IsServerAdmin)
                return;

            if (!_confirmingDelete)
            {
                _confirmingDelete = true;
                RemoveButton.Content = "Click again to confirm";
                return;
            }

            SendCommand("removeroom", _selected.Name);
            _selected = null;
            Refresh();
        }

        private void OnClearOutputClick(object sender, RoutedEventArgs e)
        {
            OutputBox.Text = string.Empty;
        }

        private void AppendOutput(string message)
        {
            if (string.IsNullOrEmpty(message))
                return;

            OutputBox.Text = (OutputBox.Text ?? string.Empty) + $"{DateTime.Now:HH:mm:ss}: {message}{Environment.NewLine}";
            OutputBox.CaretIndex = OutputBox.Text?.Length ?? 0;
        }
    }
}
