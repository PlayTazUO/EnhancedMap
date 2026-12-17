using System;
using System.IO;
using System.Net;
using System.Text;
using EnhancedMapServerNetCore.Configuration;
using EnhancedMapServerNetCore.Internals;
using EnhancedMapServerNetCore.Logging;
using EnhancedMapServerNetCore.Web;

namespace EnhancedMapServerNetCore.Managers
{
    /// <summary>
    ///     Prompts for the information required by Server.xml, Rooms.xml and Accounts.xml
    ///     when one or more of those files are missing, so the server can be started for the
    ///     first time without having to create the configuration by hand.
    /// </summary>
    public static class SetupManager
    {
        public static void Setup()
        {
            string folderPath = Path.Combine(Core.RootPath, "Data");

            bool serverMissing = !File.Exists(Path.Combine(folderPath, "Server.xml"));
            bool roomsMissing = !File.Exists(Path.Combine(folderPath, "Rooms.xml"));
            bool accountsMissing = !File.Exists(Path.Combine(folderPath, "Accounts.xml"));

            if (!serverMissing && !roomsMissing && !accountsMissing)
                return;

            if (Core.HeadLess || Console.IsInputRedirected)
            {
                Log.Message(LogTypes.Warning, "Missing configuration file(s) and no interactive console available. Using defaults.");

                if (serverMissing)
                    SettingsManager.Save();
                if (roomsMissing)
                {
                    if (RoomManager.Get("General") == null)
                        RoomManager.Add("General", "general");
                    RoomManager.Save();
                }
                if (accountsMissing)
                {
                    Log.Message(LogTypes.Warning, "No accounts configured. Use the console '/adduser' command to create one.");
                    AccountManager.Save();
                }

                return;
            }

            // The logger writes on a background thread. Drain it so the startup banner is
            // fully printed before we ask anything - otherwise the first question is queued
            // behind the banner and it looks like an extra Enter is required.
            Log.Flush();

            Console.WriteLine();
            Console.WriteLine("Some configuration files are missing. How would you like to configure the server?");
            Console.WriteLine("  1) CLI     - answer questions in this console");
            Console.WriteLine("  2) Browser - use a temporary local web page");
            Console.Write("Setup mode [1]: ");
            string modeInput = Console.ReadLine();
            bool useBrowser = modeInput != null && (modeInput.Trim() == "2" || modeInput.Trim().Equals("browser", StringComparison.OrdinalIgnoreCase));
            Console.WriteLine();

            if (useBrowser)
            {
                if (BrowserSetup.Run(serverMissing, roomsMissing, accountsMissing))
                    return;

                Console.WriteLine("Falling back to CLI setup...");
                Console.WriteLine();
            }

            Console.WriteLine("Please answer the following questions.");
            Console.WriteLine("Press Enter to accept the default shown between [ ].");
            Console.WriteLine();

            if (serverMissing)
                SetupServer();

            string defaultRoom = RoomManager.Get("General") != null ? "General" : null;
            if (roomsMissing)
                defaultRoom = SetupRooms(defaultRoom);

            if (accountsMissing)
                SetupAccount(defaultRoom);

            if (serverMissing)
                SettingsManager.Save();
            if (roomsMissing)
                RoomManager.Save();
            if (accountsMissing)
                AccountManager.Save();

            Console.WriteLine();
            Console.WriteLine("Configuration saved. Starting server...");
            Console.WriteLine();
        }

        private static void SetupServer()
        {
            Config config = SettingsManager.Configuration;

            Console.WriteLine("-- Server settings --");

            Describe("TCP port the server listens on for EnhancedMap clients. Changing it requires a server restart. Default: 8887.");
            config.Port = ReadUShort("Server port", config.Port, IPEndPoint.MinPort, IPEndPoint.MaxPort);

            Describe("Seconds a kicked user must wait before they can reconnect. Bans are permanent until the account is re-enabled.");
            config.KickTimer = ReadUInt("Kick timer in seconds", config.KickTimer, 1);

            Describe("How users log in: 0 = each account uses a username and password; 1 = password only, where each room has its own password.");
            config.CredentialsSystem = (CREDENTIAL_SYSTEM) ReadUShort(
                "Credentials system [0 = username + password, 1 = password only]",
                (ushort) config.CredentialsSystem, 0, 1);

            Describe("Maximum number of simultaneous connections allowed for a single user. The default is fine for most servers.");
            config.MaxSimultaneConnections = ReadUShort(
                "Max simultaneous connections per user", config.MaxSimultaneConnections, 1, ushort.MaxValue);

            Describe("Maximum number of clients connected to the server at the same time. Connections over this limit are rejected.");
            config.MaxActiveConnections = ReadUShort(
                "Max active connections", config.MaxActiveConnections, 1, ushort.MaxValue);

            Describe("Automatically create a Normal account when an unknown username connects for the first time. The account joins the requested room, or 'General' if it does not exist.");
            config.AutoCreateAccounts = ReadBool(
                "Auto-create accounts on first connect", config.AutoCreateAccounts);

            Describe("Let users create a room by joining a room name that does not exist yet. The first non-admin creator becomes that room's RoomAdmin.");
            config.AllowRoomCreation = ReadBool(
                "Allow users to create rooms on login", config.AllowRoomCreation);

            Describe("Automatically delete empty rooms created by non-admin users when rooms are saved. The 'General' room and admin-created rooms are never removed.");
            config.AutoPruneRooms = ReadBool(
                "Automatically prune empty rooms created by non-admins on save", config.AutoPruneRooms);

            Describe("Run the built-in web dashboard while the server is running. A new dashboard password is printed in the console on each start.");
            config.WebDashboardEnabled = ReadBool(
                "Enable web-based dashboard while running", config.WebDashboardEnabled);
            if (config.WebDashboardEnabled)
            {
                Describe("IP address the dashboard listens on. Use 0.0.0.0 for all interfaces or 127.0.0.1 for local access only.");
                config.WebDashboardIp = ReadIpAddress(
                    "Web dashboard IP", config.WebDashboardIp);

                Describe("Port the web dashboard listens on. Default: 8888. Requires a server restart to change.");
                config.WebDashboardPort = ReadUShort(
                    "Web dashboard port", config.WebDashboardPort, 1, 65535);
            }

            Console.WriteLine();
        }

        private static string SetupRooms(string defaultRoom)
        {
            Console.WriteLine("-- Room settings --");

            Describe("Name of the initial room. Users join this room by default.");
            string name = ReadString("Room name", defaultRoom ?? "General");

            Room existing = RoomManager.Get(name);
            string password = existing != null ? existing.Password : string.Empty;

            if (SettingsManager.Configuration.CredentialsSystem == CREDENTIAL_SYSTEM.ONLY_PASSWORD)
            {
                Describe("Password required to join this room. Only used when the credentials system is set to password only.");
                password = ReadString("Room password", password);
            }

            if (existing == null)
                RoomManager.Add(name, password);
            else
                existing.Password = password;

            Console.WriteLine();
            return name;
        }

        private static void SetupAccount(string defaultRoom)
        {
            Console.WriteLine("-- Administrator account --");
            Console.WriteLine("At least one account is required to connect to the server.");

            Describe("Login name for the administrator account (max 16 chars, no spaces or the characters < > : \" / \\ | ? *).");
            string username = ReadUsername();

            Describe("Password for the administrator account (max 16 chars, no spaces or the characters < > : \" / \\ | ? *).");
            string password = ReadPassword();

            Describe("Account level: 0 = Normal (regular user), 1 = RoomAdmin (manage own room), 2 = ServerAdmin (manage the whole server).");
            ushort level = ReadUShort(
                "Account level [0 = Normal, 1 = RoomAdmin, 2 = ServerAdmin]", 2, 0, 2);

            Describe("Room the administrator account belongs to. It must be an existing room, or the room created above.");
            string room = ReadString("Room", defaultRoom ?? "General");

            if (RoomManager.Get(room) == null)
            {
                Console.WriteLine($"Warning: room '{room}' not found. Using '{defaultRoom ?? "General"}'.");
                room = defaultRoom ?? "General";
            }

            AccountManager.Add(username, password, room, (ACCOUNT_LEVEL) level);

            Console.WriteLine();
        }

        private static void Describe(string description)
        {
            const int width = 100;
            const string indent = "  ";
            StringBuilder line = new StringBuilder();

            foreach (string word in description.Split(new[] {' '}, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.Length > 0 && indent.Length + line.Length + 1 + word.Length > width)
                {
                    Console.WriteLine(indent + line);
                    line.Clear();
                }

                if (line.Length > 0)
                    line.Append(' ');

                line.Append(word);
            }

            if (line.Length > 0)
                Console.WriteLine(indent + line);
        }

        private static string ReadUsername()
        {
            while (true)
            {
                string input = ReadString("Username", string.Empty);

                if (string.IsNullOrEmpty(input))
                    Console.WriteLine("Username is required.");
                else if (input.Length > 16)
                    Console.WriteLine("Max username length is 16 chars.");
                else if (!Utility.IsStringAllowed(input))
                    Console.WriteLine("Some characters are not allowed in the username.");
                else
                    return input;
            }
        }

        private static string ReadPassword()
        {
            while (true)
            {
                string input = ReadString("Password", string.Empty);

                if (string.IsNullOrEmpty(input))
                    Console.WriteLine("Password is required.");
                else if (input.Length > 16)
                    Console.WriteLine("Max password length is 16 chars.");
                else if (!Utility.IsStringAllowed(input))
                    Console.WriteLine("Some characters are not allowed in the password.");
                else
                    return input;
            }
        }

        private static string ReadString(string label, string defaultValue)
        {
            Console.Write($"{label} [{defaultValue}]: ");
            string input = Console.ReadLine();

            return string.IsNullOrWhiteSpace(input) ? defaultValue : input.Trim();
        }

        private static ushort ReadUShort(string label, ushort defaultValue, int min, int max)
        {
            while (true)
            {
                Console.Write($"{label} [{defaultValue}]: ");
                string input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                    return defaultValue;

                if (ushort.TryParse(input.Trim(), out ushort value) && value >= min && value <= max)
                    return value;

                Console.WriteLine($"Please enter a number between {min} and {max}.");
            }
        }

        private static string ReadIpAddress(string label, string defaultValue)
        {
            while (true)
            {
                Console.Write($"{label} [{defaultValue}]: ");
                string input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                    return defaultValue;

                if (Config.TryNormalizeIpAddress(input, out string normalized))
                    return normalized;

                Console.WriteLine("Please enter a valid IP address (for example 0.0.0.0 or 127.0.0.1).");
            }
        }

        private static uint ReadUInt(string label, uint defaultValue, uint min)
        {
            while (true)
            {
                Console.Write($"{label} [{defaultValue}]: ");
                string input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                    return defaultValue;

                if (uint.TryParse(input.Trim(), out uint value) && value >= min)
                    return value;

                Console.WriteLine($"Please enter a number greater than or equal to {min}.");
            }
        }

        private static bool ReadBool(string label, bool defaultValue)
        {
            while (true)
            {
                Console.Write($"{label} (y/n) [{(defaultValue ? "y" : "n")}]: ");
                string input = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(input))
                    return defaultValue;

                switch (input.Trim().ToLower())
                {
                    case "y":
                    case "yes":
                    case "true":
                    case "1":
                        return true;
                    case "n":
                    case "no":
                    case "false":
                    case "0":
                        return false;
                    default:
                        Console.WriteLine("Please answer 'y' or 'n'.");
                        break;
                }
            }
        }
    }
}
