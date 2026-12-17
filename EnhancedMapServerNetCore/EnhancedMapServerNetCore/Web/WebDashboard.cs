using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using EnhancedMapServerNetCore.Configuration;
using EnhancedMapServerNetCore.Internals;
using EnhancedMapServerNetCore.Logging;
using EnhancedMapServerNetCore.Managers;
using EnhancedMapServerNetCore.Network;

namespace EnhancedMapServerNetCore.Web
{
    /// <summary>
    ///     Optional web dashboard running alongside the game server. It exposes read/write access
    ///     to server settings, rooms, accounts and online users behind a per-run password that is
    ///     printed in the CLI.
    /// </summary>
    public sealed class WebDashboard : IDisposable
    {
        private readonly IPAddress _bindAddress;
        private readonly string _ip;
        private readonly int _port;
        private readonly WebAuth _auth = new WebAuth();
        private readonly SimpleHttpServer _server;

        public WebDashboard(string ip, int port)
        {
            _ip = Config.TryNormalizeIpAddress(ip, out string normalizedIp) ? normalizedIp : IPAddress.Any.ToString();
            _bindAddress = IPAddress.Parse(_ip);
            _port = port;
            _server = new SimpleHttpServer(Handle, _bindAddress, port);
        }

        public void Start()
        {
            _server.Start();

            Log.Message(LogTypes.Info, $"Web dashboard started on {_ip}:{_port}.");
            Log.Flush();

            string host = _bindAddress.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6
                ? $"[{_bindAddress}]"
                : _bindAddress.ToString();

            Console.WriteLine();
            if (_bindAddress.Equals(IPAddress.Any) || _bindAddress.Equals(IPAddress.IPv6Any))
                Console.WriteLine($"Web dashboard: http://localhost:{_port}/  (or http://<server-ip>:{_port}/)");
            else
                Console.WriteLine($"Web dashboard: http://{host}:{_port}/");
            Console.WriteLine($"Dashboard password: {_auth.Password}");
            Console.WriteLine();
        }

        public void Dispose()
        {
            _server.Dispose();
        }

        private HttpResponseData Handle(HttpRequestData request)
        {
            if (request.Method == "GET" && (request.Path == "/" || request.Path == "/index.html"))
                return HttpResponseData.Html(WebPages.DashboardHtml);

            if (request.Method == "GET" && request.Path == "/api/session")
                return HttpResponseData.Json(new {ok = true, authenticated = _auth.IsAuthenticated(request)});

            if (request.Method == "POST" && request.Path == "/api/login")
            {
                LoginResult result = _auth.TryLogin(request, out string token, out string error);

                if (result != LoginResult.Success)
                    return HttpResponseData.Error(error, result == LoginResult.Locked ? 429 : 401);

                HttpResponseData response = HttpResponseData.Ok();
                response.Headers["Set-Cookie"] = _auth.BuildSessionCookie(token);
                return response;
            }

            if (request.Method == "POST" && request.Path == "/api/logout")
            {
                _auth.Logout(request);
                HttpResponseData response = HttpResponseData.Ok();
                response.Headers["Set-Cookie"] = _auth.BuildLogoutCookie();
                return response;
            }

            if (request.Path.StartsWith("/api/", StringComparison.Ordinal) && !_auth.IsAuthenticated(request))
                return HttpResponseData.Error("Unauthorized.", 401);

            if (request.Method == "GET" && request.Path == "/api/state")
                return BuildState();

            if (request.Method != "POST")
                return HttpResponseData.Error("Not found.", 404);

            switch (request.Path)
            {
                case "/api/save":
                    return SaveAll();
                case "/api/shutdown":
                    return ShutdownServer();
                case "/api/settings":
                    return UpdateSettings(request);
                case "/api/broadcast":
                    return Broadcast(request);
                case "/api/users/kick":
                    return KickUser(request);
                case "/api/accounts/add":
                    return AddAccount(request);
                case "/api/accounts/remove":
                    return RemoveAccount(request);
                case "/api/accounts/password":
                    return SetAccountPassword(request);
                case "/api/accounts/room":
                    return SetAccountRoom(request);
                case "/api/accounts/level":
                    return SetAccountLevel(request);
                case "/api/accounts/ban":
                    return BanAccount(request);
                case "/api/accounts/enable":
                    return EnableAccount(request);
                case "/api/rooms/add":
                    return AddRoom(request);
                case "/api/rooms/remove":
                    return RemoveRoom(request);
                case "/api/rooms/password":
                    return SetRoomPassword(request);
                default:
                    return HttpResponseData.Error("Not found.", 404);
            }
        }

        private static HttpResponseData BuildState()
        {
            Config config = SettingsManager.Configuration;

            List<object> onlineUsers = new List<object>();
            foreach (User user in UserManager.Users.OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase))
            {
                string address = string.Empty;
                try
                {
                    if (user.Session != null && !user.Session.IsDisposed)
                        address = user.Session.Address?.ToString() ?? string.Empty;
                }
                catch
                {
                }

                onlineUsers.Add(new
                {
                    name = user.Name,
                    room = user.Room?.Name ?? string.Empty,
                    level = (int) (user.Account?.AccountLevel ?? ACCOUNT_LEVEL.NORMAL),
                    address,
                    hasPosition = user.HasPlayerData,
                    map = (int) user.Map,
                    x = (int) user.X,
                    y = (int) user.Y
                });
            }

            List<object> rooms = new List<object>();
            foreach (Room room in RoomManager.Rooms.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
            {
                int online;
                lock (room.Users)
                {
                    online = room.Users.Count;
                }

                int accountsInRoom = AccountManager.Accounts.Count(a => a.Room != null && a.Room.Guid == room.Guid);
                rooms.Add(new
                {
                    name = room.Name,
                    online,
                    accounts = accountsInRoom,
                    password = room.Password ?? string.Empty
                });
            }

            List<object> accounts = new List<object>();
            foreach (Account account in AccountManager.Accounts.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase))
            {
                User onlineUser = UserManager.Get(account.Name);
                accounts.Add(new
                {
                    name = account.Name,
                    room = account.Room?.Name ?? string.Empty,
                    level = (int) account.AccountLevel,
                    banned = account.IsBanned,
                    kicked = account.IsKicked,
                    online = onlineUser != null
                });
            }

            int activeConnections = 0;
            try
            {
                activeConnections = Core.Server?.TotalSocketsAlive ?? 0;
            }
            catch
            {
            }

            return HttpResponseData.Json(new
            {
                ok = true,
                server = new
                {
                    port = config.Port,
                    kickTimer = config.KickTimer,
                    credentialsSystem = (int) config.CredentialsSystem,
                    maxSimultaneousConnections = config.MaxSimultaneConnections,
                    maxActiveConnections = config.MaxActiveConnections,
                    autoCreateAccounts = config.AutoCreateAccounts,
                    allowRoomCreation = config.AllowRoomCreation,
                    autoPruneRooms = config.AutoPruneRooms,
                    webDashboardEnabled = config.WebDashboardEnabled,
                    webDashboardIp = config.WebDashboardIp,
                    webDashboardPort = config.WebDashboardPort,
                    activeConnections
                },
                onlineUsers = onlineUsers.ToArray(),
                rooms = rooms.ToArray(),
                accounts = accounts.ToArray()
            });
        }

        private static HttpResponseData SaveAll()
        {
            SaveManager.Save();
            Log.Message(LogTypes.Info, "All data saved from web dashboard.");
            return HttpResponseData.Json(new {ok = true, message = "All data saved."});
        }

        private static HttpResponseData ShutdownServer()
        {
            SaveManager.Save();
            Log.Message(LogTypes.Info, "Server shutdown requested from web dashboard.");

            HttpResponseData response = HttpResponseData.Json(new {ok = true, message = "All data saved. Server is shutting down."});
            response.AfterSend = () =>
            {
                Log.Flush();
                Core.Exit();
            };
            return response;
        }

        private static HttpResponseData UpdateSettings(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (!TryGetInt(root, "port", 1, 65535, out int port))
                    return HttpResponseData.Error("Server port must be between 1 and 65535.");
                if (!TryGetInt(root, "kickTimer", 1, int.MaxValue, out int kickTimer))
                    return HttpResponseData.Error("Kick timer must be at least 1 second.");
                if (!TryGetInt(root, "credentialsSystem", 0, 1, out int credentialsSystem))
                    return HttpResponseData.Error("Credentials system must be 0 or 1.");
                if (!TryGetInt(root, "maxSimultaneousConnections", 1, 65535, out int maxSimultaneous))
                    return HttpResponseData.Error("Max simultaneous connections must be between 1 and 65535.");
                if (!TryGetInt(root, "maxActiveConnections", 1, 65535, out int maxActive))
                    return HttpResponseData.Error("Max active connections must be between 1 and 65535.");
                if (!TryGetInt(root, "webDashboardPort", 1, 65535, out int dashboardPort))
                    return HttpResponseData.Error("Web dashboard port must be between 1 and 65535.");
                if (!Config.TryNormalizeIpAddress(GetString(root, "webDashboardIp"), out string dashboardIp))
                    return HttpResponseData.Error("Web dashboard IP must be a valid IP address.");
                if (!TryGetBool(root, "autoCreateAccounts", out bool autoCreate))
                    return HttpResponseData.Error("Invalid auto-create accounts value.");
                if (!TryGetBool(root, "allowRoomCreation", out bool allowRoomCreation))
                    return HttpResponseData.Error("Invalid allow room creation value.");
                if (!TryGetBool(root, "autoPruneRooms", out bool autoPruneRooms))
                    return HttpResponseData.Error("Invalid auto-prune rooms value.");
                if (!TryGetBool(root, "webDashboardEnabled", out bool dashboardEnabled))
                    return HttpResponseData.Error("Invalid web dashboard enabled value.");

                Config config = SettingsManager.Configuration;
                bool restartRequired = config.Port != port || config.WebDashboardIp != dashboardIp || config.WebDashboardPort != dashboardPort || config.WebDashboardEnabled != dashboardEnabled;

                config.Port = (ushort) port;
                config.KickTimer = (uint) kickTimer;
                config.CredentialsSystem = (CREDENTIAL_SYSTEM) credentialsSystem;
                config.MaxSimultaneConnections = (ushort) maxSimultaneous;
                config.MaxActiveConnections = (ushort) maxActive;
                config.AutoCreateAccounts = autoCreate;
                config.AllowRoomCreation = allowRoomCreation;
                config.AutoPruneRooms = autoPruneRooms;
                config.WebDashboardEnabled = dashboardEnabled;
                config.WebDashboardIp = dashboardIp;
                config.WebDashboardPort = (ushort) dashboardPort;

                SettingsManager.Save();
                Log.Message(LogTypes.Info, "Server settings updated from web dashboard.");

                return HttpResponseData.Json(new
                {
                    ok = true,
                    message = restartRequired ? "Settings saved. Restart the server to apply port/dashboard changes." : "Settings saved."
                });
            }
        }

        private static HttpResponseData Broadcast(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                string message = GetString(doc.RootElement, "message");
                message = message?.Trim();

                if (string.IsNullOrEmpty(message))
                    return HttpResponseData.Error("Message is required.");
                if (message.Length > 200)
                    return HttpResponseData.Error("Message is too long (max 200 chars).");

                PServerResponseCmdToClient packet = new PServerResponseCmdToClient(message, SERVER_MESSAGE_TYPE.NORMAL);
                int sent = 0;

                foreach (User user in UserManager.Users)
                {
                    if (user.Session != null && !user.Session.IsDisposed)
                    {
                        user.Session.Send(packet);
                        sent++;
                    }
                }

                return HttpResponseData.Json(new {ok = true, message = $"Message sent to {sent} user(s)."});
            }
        }

        private static HttpResponseData KickUser(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                string name = GetString(doc.RootElement, "name")?.Trim();
                if (string.IsNullOrEmpty(name))
                    return HttpResponseData.Error("Username is required.");

                User user = UserManager.Get(name);
                if (user == null)
                    return HttpResponseData.Error("User is not online.", 404);

                user.Session.Dispose();
                Log.Message(LogTypes.Info, $"User '{name}' kicked from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"User '{name}' kicked."});
            }
        }

        private static HttpResponseData AddAccount(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                JsonElement root = doc.RootElement;
                string name = GetString(root, "name")?.Trim();
                string password = GetString(root, "password");
                string roomName = GetString(root, "room")?.Trim();
                if (!TryGetInt(root, "level", 0, 2, out int level))
                    return HttpResponseData.Error("Account level must be 0, 1 or 2.");

                if (string.IsNullOrWhiteSpace(name))
                    return HttpResponseData.Error("Username is required.");
                if (name.Length > 16)
                    return HttpResponseData.Error("Max username length is 16 chars.");
                if (!Utility.IsStringAllowed(name))
                    return HttpResponseData.Error("Some characters are not allowed in the username.");
                if (string.IsNullOrWhiteSpace(password))
                    return HttpResponseData.Error("Password is required.");
                if (password.Length > 16)
                    return HttpResponseData.Error("Max password length is 16 chars.");
                if (!Utility.IsStringAllowed(password))
                    return HttpResponseData.Error("Some characters are not allowed in the password.");

                Room room = RoomManager.Get(roomName);
                if (room == null)
                    return HttpResponseData.Error("Room not found.");
                if (AccountManager.Get(name) != null)
                    return HttpResponseData.Error("Account already exists.", 409);

                AccountManager.Add(name, password, roomName, (ACCOUNT_LEVEL) level);
                Log.Message(LogTypes.Info, $"Account '{name}' added from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Account '{name}' added."});
            }
        }

        private static HttpResponseData RemoveAccount(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                Account account = GetAccount(doc.RootElement);
                if (account == null)
                    return HttpResponseData.Error("Account not found.");

                if (IsLastServerAdmin(account))
                    return HttpResponseData.Error("Cannot remove the last ServerAdmin account.");

                User online = UserManager.Get(account.Name);
                if (online != null && online.Session != null && !online.Session.IsDisposed)
                    online.Session.Dispose();

                AccountManager.Remove(account.Name);
                Log.Message(LogTypes.Info, $"Account '{account.Name}' removed from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Account '{account.Name}' removed."});
            }
        }

        private static HttpResponseData SetAccountPassword(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                Account account = GetAccount(doc.RootElement);
                if (account == null)
                    return HttpResponseData.Error("Account not found.");

                string password = GetString(doc.RootElement, "password");
                if (string.IsNullOrWhiteSpace(password))
                    return HttpResponseData.Error("Password is required.");
                if (password.Length > 16)
                    return HttpResponseData.Error("Max password length is 16 chars.");
                if (!Utility.IsStringAllowed(password))
                    return HttpResponseData.Error("Some characters are not allowed in the password.");

                account.CryptPassword(password);
                Log.Message(LogTypes.Info, $"Password changed for '{account.Name}' from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Password updated for '{account.Name}'."});
            }
        }

        private static HttpResponseData SetAccountRoom(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                Account account = GetAccount(doc.RootElement);
                if (account == null)
                    return HttpResponseData.Error("Account not found.");

                string roomName = GetString(doc.RootElement, "room")?.Trim();
                Room room = RoomManager.Get(roomName);
                if (room == null)
                    return HttpResponseData.Error("Room not found.");

                account.Room = room;

                User target = UserManager.Get(account.Name);
                if (target != null && target.Session != null && !target.Session.IsDisposed)
                    target.Session.Dispose();

                Log.Message(LogTypes.Info, $"Account '{account.Name}' moved to room '{room.Name}' from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Account '{account.Name}' moved to room '{room.Name}'."});
            }
        }

        private static HttpResponseData SetAccountLevel(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                Account account = GetAccount(doc.RootElement);
                if (account == null)
                    return HttpResponseData.Error("Account not found.");

                if (!TryGetInt(doc.RootElement, "level", 0, 2, out int level))
                    return HttpResponseData.Error("Account level must be 0, 1 or 2.");

                if (level < (int) ACCOUNT_LEVEL.SERVER_ADMIN && account.AccountLevel >= ACCOUNT_LEVEL.SERVER_ADMIN && IsLastServerAdmin(account))
                    return HttpResponseData.Error("Cannot demote the last ServerAdmin account.");

                account.AccountLevel = (ACCOUNT_LEVEL) level;
                Log.Message(LogTypes.Info, $"Account '{account.Name}' level set to {(ACCOUNT_LEVEL) level} from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Account '{account.Name}' level updated."});
            }
        }

        private static HttpResponseData BanAccount(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                Account account = GetAccount(doc.RootElement);
                if (account == null)
                    return HttpResponseData.Error("Account not found.");

                if (IsLastServerAdmin(account))
                    return HttpResponseData.Error("Cannot ban the last ServerAdmin account.");

                account.IsBanned = true;

                User online = UserManager.Get(account.Name);
                if (online != null && online.Session != null && !online.Session.IsDisposed)
                    online.Session.Dispose();

                Log.Message(LogTypes.Info, $"Account '{account.Name}' banned from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Account '{account.Name}' banned."});
            }
        }

        private static HttpResponseData EnableAccount(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                Account account = GetAccount(doc.RootElement);
                if (account == null)
                    return HttpResponseData.Error("Account not found.");

                account.IsBanned = false;
                account.IsKicked = false;
                Log.Message(LogTypes.Info, $"Account '{account.Name}' enabled from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Account '{account.Name}' enabled."});
            }
        }

        private static HttpResponseData AddRoom(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                string name = GetString(doc.RootElement, "name")?.Trim();
                string password = GetString(doc.RootElement, "password") ?? string.Empty;

                if (string.IsNullOrEmpty(name))
                    return HttpResponseData.Error("Room name is required.");
                if (name.Length > 64)
                    return HttpResponseData.Error("Room name is too long (max 64 chars).");
                if (RoomManager.Get(name) != null)
                    return HttpResponseData.Error("Room already exists.", 409);

                if (!string.IsNullOrEmpty(password) && RoomManager.Rooms.Any(r => r.Password == password))
                    return HttpResponseData.Error("That room password is already used by another room.");

                RoomManager.Add(name, password);
                Log.Message(LogTypes.Info, $"Room '{name}' added from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Room '{name}' added."});
            }
        }

        private static HttpResponseData RemoveRoom(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                string name = GetString(doc.RootElement, "name")?.Trim();
                if (string.IsNullOrEmpty(name))
                    return HttpResponseData.Error("Room name is required.");
                if (name == "General")
                    return HttpResponseData.Error("Cannot remove the 'General' room.");

                Room room = RoomManager.Get(name);
                if (room == null)
                    return HttpResponseData.Error("Room not found.");

                lock (room.Users)
                {
                    if (room.Users.Count > 0)
                        return HttpResponseData.Error("Cannot remove a room with online users.");
                }

                if (AccountManager.Accounts.Any(a => a.Room != null && a.Room.Guid == room.Guid))
                    return HttpResponseData.Error("Cannot remove a room with accounts assigned to it.");

                RoomManager.Remove(name);
                Log.Message(LogTypes.Info, $"Room '{name}' removed from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = $"Room '{name}' removed."});
            }
        }

        private static HttpResponseData SetRoomPassword(HttpRequestData request)
        {
            JsonDocument doc;
            if (!TryParse(request, out doc))
                return HttpResponseData.Error("Invalid request data.");

            using (doc)
            {
                string name = GetString(doc.RootElement, "name")?.Trim();
                string password = GetString(doc.RootElement, "password") ?? string.Empty;
                password = password.Trim();

                Room room = RoomManager.Get(name);
                if (room == null)
                    return HttpResponseData.Error("Room not found.");

                if (!string.IsNullOrEmpty(password) && RoomManager.Rooms.Any(r => r != room && r.Password == password))
                    return HttpResponseData.Error("That password is already used by another room.");

                room.Password = password;
                Log.Message(LogTypes.Info, $"Password changed for room '{room.Name}' from web dashboard.");
                return HttpResponseData.Json(new {ok = true, message = string.IsNullOrEmpty(password) ? $"Password cleared for room '{room.Name}'." : $"Password updated for room '{room.Name}'."});
            }
        }

        private static Account GetAccount(JsonElement root)
        {
            string name = GetString(root, "name")?.Trim();
            return string.IsNullOrEmpty(name) ? null : AccountManager.Get(name);
        }

        private static bool IsLastServerAdmin(Account account)
        {
            if (account == null || account.AccountLevel < ACCOUNT_LEVEL.SERVER_ADMIN)
                return false;

            return AccountManager.Accounts.Count(a => a.AccountLevel >= ACCOUNT_LEVEL.SERVER_ADMIN) <= 1;
        }

        private static bool TryParse(HttpRequestData request, out JsonDocument doc)
        {
            doc = null;
            try
            {
                doc = JsonDocument.Parse(request.BodyText);
                if (doc.RootElement.ValueKind != JsonValueKind.Object)
                {
                    doc.Dispose();
                    doc = null;
                    return false;
                }

                return true;
            }
            catch
            {
                doc?.Dispose();
                doc = null;
                return false;
            }
        }

        private static string GetString(JsonElement root, string name)
        {
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement value))
                return null;

            return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        }

        private static bool TryGetInt(JsonElement root, string name, int min, int max, out int value)
        {
            value = 0;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement element))
                return false;

            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
                return value >= min && value <= max;

            if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out value))
                return value >= min && value <= max;

            return false;
        }

        private static bool TryGetBool(JsonElement root, string name, out bool value)
        {
            value = false;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty(name, out JsonElement element))
                return false;

            if (element.ValueKind == JsonValueKind.True)
            {
                value = true;
                return true;
            }

            if (element.ValueKind == JsonValueKind.False)
                return true;

            if (element.ValueKind == JsonValueKind.String && bool.TryParse(element.GetString(), out value))
                return true;

            return false;
        }
    }
}
