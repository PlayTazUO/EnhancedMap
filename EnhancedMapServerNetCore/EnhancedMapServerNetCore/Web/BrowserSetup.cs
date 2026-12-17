using System;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Threading;
using EnhancedMapServerNetCore.Configuration;
using EnhancedMapServerNetCore.Internals;
using EnhancedMapServerNetCore.Logging;
using EnhancedMapServerNetCore.Managers;

namespace EnhancedMapServerNetCore.Web
{
    /// <summary>
    ///     Temporary local-only web server used when the administrator chooses browser-based
    ///     first-run setup. It serves a small wizard, waits for the configuration to be saved and
    ///     then shuts down so the real server can start.
    /// </summary>
    public static class BrowserSetup
    {
        public static bool Run(bool serverMissing, bool roomsMissing, bool accountsMissing)
        {
            using (ManualResetEventSlim completed = new ManualResetEventSlim(false))
            {
                WebAuth auth = new WebAuth();
                SimpleHttpServer server = null;

                Func<HttpRequestData, HttpResponseData> handler = request => Handle(request, auth, completed, serverMissing, roomsMissing, accountsMissing);

                try
                {
                    server = new SimpleHttpServer(handler, IPAddress.Loopback, 0);
                    server.Start();
                }
                catch (Exception ex)
                {
                    Log.Message(LogTypes.Error, "Unable to start browser setup: " + ex.Message);
                    server?.Dispose();
                    return false;
                }

                try
                {
                    Log.Flush();
                    Console.WriteLine();
                    Console.WriteLine("Browser setup is ready.");
                    Console.WriteLine($"  Open:     http://localhost:{server.Port}/");
                    Console.WriteLine($"  Password: {auth.Password}");
                    Console.WriteLine("Waiting for setup to be completed in the browser...");
                    Console.WriteLine();

                    completed.Wait();
                    Console.WriteLine("Browser setup completed.");
                    Console.WriteLine();
                }
                finally
                {
                    server.Dispose();
                }

                return true;
            }
        }

        private static HttpResponseData Handle(HttpRequestData request, WebAuth auth, ManualResetEventSlim completed, bool serverMissing, bool roomsMissing, bool accountsMissing)
        {
            if (request.Method == "GET" && (request.Path == "/" || request.Path == "/index.html"))
                return HttpResponseData.Html(WebPages.SetupHtml);

            if (request.Method == "POST" && request.Path == "/api/login")
            {
                LoginResult result = auth.TryLogin(request, out string token, out string error);

                if (result != LoginResult.Success)
                    return HttpResponseData.Error(error, result == LoginResult.Locked ? 429 : 401);

                HttpResponseData response = HttpResponseData.Ok();
                response.Headers["Set-Cookie"] = auth.BuildSessionCookie(token);
                return response;
            }

            if (request.Method == "GET" && request.Path == "/api/setup/session")
                return HttpResponseData.Json(new {ok = true, authenticated = auth.IsAuthenticated(request)});

            if (request.Method == "GET" && request.Path == "/api/setup/options")
            {
                if (!auth.IsAuthenticated(request))
                    return HttpResponseData.Error("Unauthorized.", 401);

                Config c = SettingsManager.Configuration;
                string room = RoomManager.Rooms.Count > 0
                    ? (RoomManager.Get("General") != null ? "General" : RoomManager.Rooms.First().Name)
                    : "General";

                return HttpResponseData.Json(new
                {
                    ok = true,
                    options = new
                    {
                        needsServer = serverMissing,
                        needsRooms = roomsMissing,
                        needsAccounts = accountsMissing,
                        port = c.Port,
                        kickTimer = c.KickTimer,
                        credentialsSystem = (int) c.CredentialsSystem,
                        maxSimultaneousConnections = c.MaxSimultaneConnections,
                        maxActiveConnections = c.MaxActiveConnections,
                        autoCreateAccounts = c.AutoCreateAccounts,
                        allowRoomCreation = c.AllowRoomCreation,
                        autoPruneRooms = c.AutoPruneRooms,
                        roomName = room,
                        rooms = RoomManager.Rooms.Select(r => r.Name).OrderBy(n => n).ToArray(),
                        webDashboardEnabled = c.WebDashboardEnabled,
                        webDashboardIp = c.WebDashboardIp,
                        webDashboardPort = c.WebDashboardPort
                    }
                });
            }

            if (request.Method == "POST" && request.Path == "/api/setup")
            {
                if (!auth.IsAuthenticated(request))
                    return HttpResponseData.Error("Unauthorized.", 401);

                string error = ApplySetup(request, serverMissing, roomsMissing, accountsMissing);
                if (error != null)
                    return HttpResponseData.Error(error);

                HttpResponseData response = HttpResponseData.Ok();
                response.AfterSend = () =>
                {
                    Log.Message(LogTypes.Info, "Configuration saved via browser setup.");
                    completed.Set();
                };
                return response;
            }

            return HttpResponseData.Error("Not found.", 404);
        }

        private static string ApplySetup(HttpRequestData request, bool serverMissing, bool roomsMissing, bool accountsMissing)
        {
            JsonDocument doc;
            try
            {
                doc = JsonDocument.Parse(request.BodyText);
            }
            catch
            {
                return "Invalid setup data.";
            }

            using (doc)
            {
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    return "Invalid setup data.";

                if (!TryGetInt(root, "webDashboardPort", 1, 65535, out int dashboardPort))
                    return "Web dashboard port must be between 1 and 65535.";
                if (!Config.TryNormalizeIpAddress(GetString(root, "webDashboardIp"), out string dashboardIp))
                    return "Web dashboard IP must be a valid IP address.";
                bool dashboardEnabled = GetBool(root, "webDashboardEnabled");

                int port = 0, kickTimer = 0, credentialsSystem = 0, maxSimultaneous = 0, maxActive = 0;
                bool autoCreate = false;
                bool allowRoomCreation = false;
                bool autoPruneRooms = true;

                if (serverMissing)
                {
                    if (!TryGetInt(root, "port", 1, 65535, out port))
                        return "Server port must be between 1 and 65535.";
                    if (!TryGetInt(root, "kickTimer", 1, int.MaxValue, out kickTimer))
                        return "Kick timer must be at least 1 second.";
                    if (!TryGetInt(root, "credentialsSystem", 0, 1, out credentialsSystem))
                        return "Credentials system must be 0 or 1.";
                    if (!TryGetInt(root, "maxSimultaneousConnections", 1, 65535, out maxSimultaneous))
                        return "Max simultaneous connections must be between 1 and 65535.";
                    if (!TryGetInt(root, "maxActiveConnections", 1, 65535, out maxActive))
                        return "Max active connections must be between 1 and 65535.";
                    autoCreate = GetBool(root, "autoCreateAccounts");
                    allowRoomCreation = GetBool(root, "allowRoomCreation");
                    autoPruneRooms = GetBool(root, "autoPruneRooms", true);
                }

                string roomName = (GetString(root, "roomName") ?? string.Empty).Trim();
                string roomPassword = GetString(root, "roomPassword") ?? string.Empty;

                if (roomsMissing && string.IsNullOrEmpty(roomName))
                    return "Room name is required.";

                int adminLevel = 2;
                string adminUsername = (GetString(root, "adminUsername") ?? string.Empty).Trim();
                string adminPassword = GetString(root, "adminPassword") ?? string.Empty;
                string adminRoom = (GetString(root, "adminRoom") ?? string.Empty).Trim();

                if (accountsMissing)
                {
                    if (!TryGetInt(root, "adminLevel", 0, 2, out adminLevel))
                        return "Account level must be 0, 1 or 2.";
                    if (string.IsNullOrEmpty(adminUsername))
                        return "Administrator username is required.";
                    if (adminUsername.Length > 16)
                        return "Max username length is 16 chars.";
                    if (!Utility.IsStringAllowed(adminUsername))
                        return "Some characters are not allowed in the username.";
                    if (string.IsNullOrEmpty(adminPassword))
                        return "Administrator password is required.";
                    if (adminPassword.Length > 16)
                        return "Max password length is 16 chars.";
                    if (!Utility.IsStringAllowed(adminPassword))
                        return "Some characters are not allowed in the password.";
                    if (string.IsNullOrEmpty(adminRoom))
                    {
                        adminRoom = roomsMissing
                            ? roomName
                            : RoomManager.Rooms.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase).Select(r => r.Name).FirstOrDefault();
                    }

                    if (string.IsNullOrEmpty(adminRoom))
                        return "A room is required for the administrator account.";
                    if (RoomManager.Get(adminRoom) == null && !(roomsMissing && adminRoom == roomName))
                        return $"Room '{adminRoom}' does not exist.";
                    if (AccountManager.Get(adminUsername) != null)
                        return $"Account '{adminUsername}' already exists.";
                }

                Config config = SettingsManager.Configuration;

                if (serverMissing)
                {
                    config.Port = (ushort) port;
                    config.KickTimer = (uint) kickTimer;
                    config.CredentialsSystem = (CREDENTIAL_SYSTEM) credentialsSystem;
                    config.MaxSimultaneConnections = (ushort) maxSimultaneous;
                    config.MaxActiveConnections = (ushort) maxActive;
                    config.AutoCreateAccounts = autoCreate;
                    config.AllowRoomCreation = allowRoomCreation;
                    config.AutoPruneRooms = autoPruneRooms;
                }

                config.WebDashboardEnabled = dashboardEnabled;
                config.WebDashboardIp = dashboardIp;
                config.WebDashboardPort = (ushort) dashboardPort;

                if (roomsMissing)
                {
                    Room room = RoomManager.Get(roomName);
                    if (room == null)
                        RoomManager.Add(roomName, roomPassword);
                    else
                        room.Password = roomPassword;
                }

                if (accountsMissing)
                    AccountManager.Add(adminUsername, adminPassword, adminRoom, (ACCOUNT_LEVEL) adminLevel);

                SettingsManager.Save();
                if (roomsMissing)
                    RoomManager.Save();
                if (accountsMissing)
                    AccountManager.Save();
                return null;
            }
        }

        private static bool TryGetInt(JsonElement root, string name, int min, int max, out int value)
        {
            value = 0;
            if (!root.TryGetProperty(name, out JsonElement element))
                return false;

            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out value))
                return value >= min && value <= max;

            if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out value))
                return value >= min && value <= max;

            return false;
        }

        private static bool GetBool(JsonElement root, string name, bool defaultValue = false)
        {
            if (!root.TryGetProperty(name, out JsonElement element))
                return defaultValue;

            if (element.ValueKind == JsonValueKind.True)
                return true;
            if (element.ValueKind == JsonValueKind.False)
                return false;
            if (element.ValueKind == JsonValueKind.String && bool.TryParse(element.GetString(), out bool value))
                return value;

            return defaultValue;
        }

        private static string GetString(JsonElement root, string name)
        {
            if (!root.TryGetProperty(name, out JsonElement element))
                return null;

            return element.ValueKind == JsonValueKind.String ? element.GetString() : null;
        }
    }
}
