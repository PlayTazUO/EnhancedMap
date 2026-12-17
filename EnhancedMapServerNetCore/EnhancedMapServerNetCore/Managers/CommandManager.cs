using System;
using System.Collections.Generic;
using System.Linq;
using EnhancedMapServerNetCore.Configuration;
using EnhancedMapServerNetCore.Internals;
using EnhancedMapServerNetCore.Logging;
using EnhancedMapServerNetCore.Network;

namespace EnhancedMapServerNetCore.Managers
{
    public enum SERVER_MESSAGE_TYPE
    {
        NORMAL
    }

    public static class CommandManager
    {
        private static readonly Dictionary<string, Tuple<ACCOUNT_LEVEL, Action<User, string[]>>> _commands = new Dictionary<string, Tuple<ACCOUNT_LEVEL, Action<User, string[]>>>
        {
            { "adduser", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, AddUser)},
            { "removeuser", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, RemoveUser)},
            { "addroom", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, AddRoom)},
            { "removeroom", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, RemoveRoom)},
            { "setpassword", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, SetPassword)},
            { "changepassword", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.NORMAL, ChangeOwnPassword)},
            { "setroom", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, SetRoom)},
            { "allusersonline", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, AllUsersOnline)},
            { "userinfo", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, UserInfo)},
            { "kick", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, Kick)},
            { "ban", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, Ban)},
            { "enableuser", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, EnableUser)},
            { "allusersinroom", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, AllUsersInRoom)},
            { "allusers", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, AllUsers)},
            { "listusers", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, ListUsers)},
            { "listrooms", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, ListRooms)},
            { "listroomusers", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, ListRoomUsers)},
            { "statistics", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, Statistics)},
            { "setprivileges", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, SetPrivileges)},
            { "setloginsys", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, SetLoginSystem)},
            { "setroompassword", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, SetRoomPassword)},
            { "getroompassword", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.ROOM_ADMIN, GetRoomPassword)},
            { "allrooms", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, AllRooms)},
            { "getport", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, GetPort)},
            { "setkicktime", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, SetKickTime)},
            { "setmaxusersconnection", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, SetMaxUsersConnection)},
            { "settings", new Tuple<ACCOUNT_LEVEL, Action<User, string[]>>(ACCOUNT_LEVEL.SERVER_ADMIN, Settings)}
        };


        private static void SendTo(User user, string msg, bool istable = false)
        {
            if (user != null)
                user.Session.Send(new PServerResponseCmdToClient(msg, SERVER_MESSAGE_TYPE.NORMAL));
            else
                Log.Message(istable ? LogTypes.Table : LogTypes.None, msg);
        }


        public static void Execute(string action, User user, params string[] args)
        {
            action = action.ToLower();

            if (_commands.TryGetValue(action, out var tuple))
            {
                if (user.Account.AccountLevel >= tuple.Item1)
                    tuple.Item2(user, args);
                else
                {
                    Log.Message(LogTypes.Warning, $"{user} hasn't privileges to do '{action}'");
                    user.Session.Dispose();
                }
            }
            else
                Log.Message(LogTypes.Warning, $"Invalid action '{action}' from {user}");
        }

        public static void ExecuteFromConsole(string action, params string[] args)
        {
            if (_commands.TryGetValue(action, out var tuple)) tuple.Item2(null, args);
        }

        private static void SetMaxUsersConnection(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            if (ushort.TryParse(args[0], out ushort max))
            {
                SettingsManager.Configuration.MaxActiveConnections = max;
                SendTo(user, "Server max connections: " + max);
            }
            else
                SendTo(user, "Wrong typed number.");
        }

        /// <summary>
        ///     Lists, gets or sets server settings.
        ///     Usage: /settings            -> list all
        ///            /settings &lt;key&gt;      -> get one
        ///            /settings &lt;key&gt; &lt;val&gt; -> set one
        /// </summary>
        private static void Settings(User user, params string[] args)
        {
            Config c = SettingsManager.Configuration;

            if (args.Length == 0)
            {
                SendTo(user, "Settings:");
                SendTo(user, $"  port = {c.Port}");
                SendTo(user, $"  kicktimer = {c.KickTimer}");
                SendTo(user, $"  credentialssystem = {(int) c.CredentialsSystem} (0 = username + password, 1 = password only)");
                SendTo(user, $"  maxsimultaneconnections = {c.MaxSimultaneConnections}");
                SendTo(user, $"  maxactiveconnections = {c.MaxActiveConnections}");
                SendTo(user, $"  autocreateaccounts = {c.AutoCreateAccounts}");
                SendTo(user, $"  allowroomcreation = {c.AllowRoomCreation}");
                SendTo(user, $"  autoprunerooms = {c.AutoPruneRooms}");
                SendTo(user, $"  webdashboardenabled = {c.WebDashboardEnabled}");
                SendTo(user, $"  webdashboardip = {c.WebDashboardIp}");
                SendTo(user, $"  webdashboardport = {c.WebDashboardPort}");
                return;
            }

            string key = args[0].Trim().ToLower();

            if (args.Length == 1)
            {
                switch (key)
                {
                    case "port":
                        SendTo(user, "port = " + c.Port);
                        break;
                    case "kicktimer":
                        SendTo(user, "kicktimer = " + c.KickTimer);
                        break;
                    case "credentialssystem":
                        SendTo(user, "credentialssystem = " + (int) c.CredentialsSystem);
                        break;
                    case "maxsimultaneconnections":
                        SendTo(user, "maxsimultaneconnections = " + c.MaxSimultaneConnections);
                        break;
                    case "maxactiveconnections":
                        SendTo(user, "maxactiveconnections = " + c.MaxActiveConnections);
                        break;
                    case "autocreateaccounts":
                        SendTo(user, "autocreateaccounts = " + c.AutoCreateAccounts);
                        break;
                    case "allowroomcreation":
                    case "allowuserroomcreation":
                    case "userscancreaterooms":
                        SendTo(user, "allowroomcreation = " + c.AllowRoomCreation);
                        break;
                    case "autoprunerooms":
                    case "pruneemptyrooms":
                    case "prunerooms":
                        SendTo(user, "autoprunerooms = " + c.AutoPruneRooms);
                        break;
                    case "webdashboardenabled":
                        SendTo(user, "webdashboardenabled = " + c.WebDashboardEnabled);
                        break;
                    case "webdashboardip":
                        SendTo(user, "webdashboardip = " + c.WebDashboardIp);
                        break;
                    case "webdashboardport":
                        SendTo(user, "webdashboardport = " + c.WebDashboardPort);
                        break;
                    default:
                        SendTo(user, $"Unknown setting '{key}'.");
                        break;
                }

                return;
            }

            string value = args[1].Trim();

            switch (key)
            {
                case "port":
                    if (ushort.TryParse(value, out ushort port) && port is >= 1 and <= 65535)
                    {
                        c.Port = port;
                        SendTo(user, $"port set to {port} (restart required).");
                    }
                    else
                        SendTo(user, "Invalid port.");

                    break;

                case "kicktimer":
                    if (uint.TryParse(value, out uint kick) && kick > 0)
                    {
                        c.KickTimer = kick;
                        SendTo(user, "kicktimer set to " + kick + ".");
                    }
                    else
                        SendTo(user, "Invalid kick timer.");

                    break;

                case "credentialssystem":
                    if (int.TryParse(value, out int cred) && (cred == 0 || cred == 1))
                    {
                        c.CredentialsSystem = (CREDENTIAL_SYSTEM) cred;
                        SendTo(user, "credentialssystem set to " + cred + ".");
                    }
                    else
                        SendTo(user, "Invalid credentials system (0 or 1).");

                    break;

                case "maxsimultaneconnections":
                    if (ushort.TryParse(value, out ushort sim) && sim >= 1)
                    {
                        c.MaxSimultaneConnections = sim;
                        SendTo(user, "maxsimultaneconnections set to " + sim + ".");
                    }
                    else
                        SendTo(user, "Invalid value.");

                    break;

                case "maxactiveconnections":
                    if (ushort.TryParse(value, out ushort maxconn) && maxconn >= 1)
                    {
                        c.MaxActiveConnections = maxconn;
                        SendTo(user, "maxactiveconnections set to " + maxconn + ".");
                    }
                    else
                        SendTo(user, "Invalid value.");

                    break;

                case "autocreateaccounts":
                    if (TryParseBool(value, out bool auto))
                    {
                        c.AutoCreateAccounts = auto;
                        SendTo(user, "autocreateaccounts set to " + auto + ".");
                    }
                    else
                        SendTo(user, "Invalid value (use true/false, yes/no, on/off or 1/0).");

                    break;

                case "allowroomcreation":
                case "allowuserroomcreation":
                case "userscancreaterooms":
                    if (TryParseBool(value, out bool allowRoomCreation))
                    {
                        c.AllowRoomCreation = allowRoomCreation;
                        SendTo(user, "allowroomcreation set to " + allowRoomCreation + ".");
                    }
                    else
                        SendTo(user, "Invalid value (use true/false, yes/no, on/off or 1/0).");

                    break;

                case "autoprunerooms":
                case "pruneemptyrooms":
                case "prunerooms":
                    if (TryParseBool(value, out bool autoPrune))
                    {
                        c.AutoPruneRooms = autoPrune;
                        SendTo(user, "autoprunerooms set to " + autoPrune + ".");
                    }
                    else
                        SendTo(user, "Invalid value (use true/false, yes/no, on/off or 1/0).");

                    break;

                case "webdashboardenabled":
                    if (TryParseBool(value, out bool dashboardEnabled))
                    {
                        c.WebDashboardEnabled = dashboardEnabled;
                        SendTo(user, "webdashboardenabled set to " + dashboardEnabled + " (restart required).");
                    }
                    else
                        SendTo(user, "Invalid value (use true/false, yes/no, on/off or 1/0).");

                    break;

                case "webdashboardip":
                    if (Config.TryNormalizeIpAddress(value, out string dashboardIp))
                    {
                        c.WebDashboardIp = dashboardIp;
                        SendTo(user, "webdashboardip set to " + dashboardIp + " (restart required).");
                    }
                    else
                        SendTo(user, "Invalid IP address.");

                    break;

                case "webdashboardport":
                    if (ushort.TryParse(value, out ushort dashboardPort) && dashboardPort >= 1)
                    {
                        c.WebDashboardPort = dashboardPort;
                        SendTo(user, "webdashboardport set to " + dashboardPort + " (restart required).");
                    }
                    else
                        SendTo(user, "Invalid port.");

                    break;

                default:
                    SendTo(user, $"Unknown setting '{key}'.");
                    return;
            }

            SettingsManager.Save();
        }

        private static bool TryParseBool(string value, out bool result)
        {
            switch (value.Trim().ToLower())
            {
                case "true":
                case "yes":
                case "on":
                case "1":
                    result = true;
                    return true;
                case "false":
                case "no":
                case "off":
                case "0":
                    result = false;
                    return true;
                default:
                    result = false;
                    return false;
            }
        }

        private static void GetPort(User user, params string[] args)
        {
            SendTo(user, "Server port: " + SettingsManager.Configuration.Port);
        }

        private static void SetKickTime(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            if (uint.TryParse(args[0], out var result))
            {
                if (result <= 0)
                    SendTo(user, "Cannot set a time less or greater than 0");
                else
                    SettingsManager.Configuration.KickTimer = result;
            }
            else
                SendTo(user, "Wrong input.");
        }

        private static void AddUser(User user, params string[] args)
        {
            if (args.Length != 3 && args.Length != 4)
                return;
            if (user != null && args.Length == 3)
            {
                Array.Resize(ref args, 4);
                args[2] = user.Account.Room.Name;
                args[3] = "0";
            }

            string username = args[0];
            string password = args[1];
            string room = args[2];

            if (!int.TryParse(args[3], out var level)) SendTo(user, "Wrong value for access level");

            if (string.IsNullOrWhiteSpace(username))
                SendTo(user, "Username is null");
            else if (username.Length > 16)
                SendTo(user, "Max username length is 16 chars");
            else if (string.IsNullOrWhiteSpace(password))
                SendTo(user, "Password is null");
            else if (password.Length > 16)
                SendTo(user, "Max password length is 16 chars");
            else if (!Utility.IsStringAllowed(username))
                SendTo(user, "Some char is not allowed into: \"" + username + "\"");
            else if (!Utility.IsStringAllowed(password))
                SendTo(user, "Some char is not allowed into: \"" + password + "\"");
            else if (RoomManager.Get(room) == null)
                SendTo(user, "Room not found.");
            else if (AccountManager.Get(username) != null)
                SendTo(user, "User already exist.");
            else if (level < 0 || level > 2)
                SendTo(user, "Wrong value for Access Level");
            else
            {
                AccountManager.Add(username, password, room, (ACCOUNT_LEVEL) level);
                SendTo(user, "User added with parameters:\r\nUsername: " + username + "\r\nPassword: " + password + "\r\nRoom: " + room + "\r\nPrivileges: " + (ACCOUNT_LEVEL) level);
            }
        }

        private static void RemoveUser(User user, params string[] args)
        {
            if (args.Length != 1)
                return;

            string username = args[0];

            Account toremove = AccountManager.Get(username);

            if (toremove == null)
                SendTo(user, "Account not exist");
            else if (user != null && user.Account == toremove)
                SendTo(user, "Cannot kick yourself");
            else if (user != null && user.Account.AccountLevel < ACCOUNT_LEVEL.SERVER_ADMIN && toremove.AccountLevel == ACCOUNT_LEVEL.SERVER_ADMIN)
                SendTo(user, "You have't right privileges");
            else if (user != null && user.Account.AccountLevel <= ACCOUNT_LEVEL.ROOM_ADMIN && user.Account.Room != toremove.Room)
                SendTo(user, "You have't right privileges");
            /*else if (UserManager.Get(toremove.Guid) != null)
                SendTo(user, "Cant't remove a connected user.");*/
            else
            {
                User usertoremove = UserManager.Get(username);
                if (usertoremove != null && usertoremove.Session != null && !usertoremove.Session.IsDisposed)
                    usertoremove.Session.Dispose();

                AccountManager.Remove(username);
                SendTo(user, "Account removed");
            }
        }

        private static void AddRoom(User user, params string[] args)
        {
            if (args.Length <= 0)
                return;

            string name = args[0];
            string psw = args.Length == 2 ? args[1] : string.Empty;

            if (RoomManager.Get(name) != null)
                SendTo(user, "Room already exists.");
            else
            {
                RoomManager.Add(name, psw);
                SendTo(user, "Room added.");
            }
        }

        private static void RemoveRoom(User user, params string[] args)
        {
            if (args.Length <= 0)
                return;

            string name = args[0];
            if (name == "General")
                SendTo(user, "Cannot remove 'General' room");
            else
            {
                Room room = RoomManager.Get(name);
                if (room == null)
                    SendTo(user, "Room not exists.");
                else
                {
                    RoomManager.Remove(name);
                    SendTo(user, "Room removed.");
                }
            }
        }

        private static void SetPassword(User user, params string[] args)
        {
            if (args.Length < 2)
                return;

            string username = args[0];
            string password = args[1];

            if (string.IsNullOrWhiteSpace(username))
                SendTo(user, "Wrong username");
            else if (string.IsNullOrWhiteSpace(password))
                SendTo(user, "Password must containts chars");
            else if (password.Length > 16)
                SendTo(user, "Max password length is 16 chars");
            else if (!Utility.IsStringAllowed(password))
                SendTo(user, "Some char is not allowed into: \"" + password + "\"");
            else
            {
                Account a = AccountManager.Get(username);
                if (a == null)
                    SendTo(user, "User not found");
                else
                {
                    a.CryptPassword(password);
                    SendTo(user, "New password \"" + password + "\" saved");
                }
            }
        }

        /// <summary>
        ///     Lets a logged in user change the password of their own account. The current
        ///     password is required so a hijacked session cannot lock the owner out.
        ///     Replies with the exact keyword <c>PASSWORDCHANGED</c> on success, which the
        ///     desktop client uses to update its saved password.
        /// </summary>
        private static void ChangeOwnPassword(User user, params string[] args)
        {
            if (user?.Account == null)
                return;

            if (args.Length < 2)
            {
                SendTo(user, "Current password and new password are required.");
                return;
            }

            string current = args[0];
            string password = args[1];

            if (!user.Account.IsPasswordGood(current))
            {
                SendTo(user, "The current password is not correct.");
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
                SendTo(user, "Password must contain chars");
            else if (password.Length > 16)
                SendTo(user, "Max password length is 16 chars");
            else if (!Utility.IsStringAllowed(password))
                SendTo(user, "Some char is not allowed into: \"" + password + "\"");
            else if (user.Account.IsPasswordGood(password))
                SendTo(user, "The new password must be different from the current one.");
            else
            {
                user.Account.CryptPassword(password);
                SendTo(user, "PASSWORDCHANGED");
                Log.Message(LogTypes.Info, $"{user} changed their password.");
            }
        }

        private static void SetRoom(User user, params string[] args)
        {
            if (args.Length < 2)
                return;

            string name = args[0];
            string roomname = args[1];

            Account a = AccountManager.Get(name);
            if (a != null)
            {
                Room room = RoomManager.Get(roomname);
                if (room != null)
                {
                    User target = UserManager.Get(name);
                    a.Room = room;
                    SendTo(user, "New room '" + name + "' saved.");

                    // An online user must reconnect to pick up the new room, so the session needs to
                    // be closed. Do it last: sending to an already disposed session is a no-op, so
                    // any confirmation has to be queued before the socket goes away.
                    if (target != null)
                    {
                        if (target != user)
                            SendTo(target, $"You have been moved to room '{room.Name}'. Please reconnect.");
                        target.Session.Dispose();
                    }
                }
                else
                    SendTo(user, "Room not exist.");
            }
            else
                SendTo(user, "User not found.");
        }

        private static void AllUsersOnline(User user, params string[] args)
        {
            for (int i = 0; i < Core.Server.Sessions.Count; i++)
            {
                User u = UserManager.Get(Core.Server.Sessions[i].Guid);
                if (u != null) SendTo(user, string.Format("|{0,24}|{1,24}|{2,24}|", u.Name, u.Room.Name, u.Account.AccountLevel), true);
            }
        }

        private static void UserInfo(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            string username = args[0];

            User userI = UserManager.Get(username);
            Account account = userI?.Account ?? AccountManager.Get(username);
            if (account != null)
            {
                string info = $"Name: {account.Name}\r\nPassword: {account.CryptedPassword}\r\nRoom: {account.Room}\r\nEnabled: {!account.IsBanned}\r\nPrivileges: {account.AccountLevel}\r\nStatus: {(userI != null && userI.Session != null ? userI.Session.Address.ToString() : "OFFLINE")}";
                SendTo(user, info);
            }
            else
                SendTo(user, "User not found.");
        }

        private static void AllRooms(User user, params string[] args)
        {
            foreach (Room room in RoomManager.Rooms) SendTo(user, $"{room.Name} - [{room.Users.Count}]");
        }

        private static void Kick(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            string username = args[0];

            User tokick = UserManager.Get(username);
            if (tokick == null)
                SendTo(user, "Cannot kick an offline user");
            else
            {
                Account account = tokick.Account ?? AccountManager.Get(username);

                if (account == null)
                    SendTo(user, "Account not exists.");
                else if (user != null && user.Account == account)
                    SendTo(user, "Cannot kick yourself.");
                else if (user != null && (user.Account.AccountLevel < ACCOUNT_LEVEL.SERVER_ADMIN && account.AccountLevel == ACCOUNT_LEVEL.SERVER_ADMIN || user.Account.AccountLevel <= ACCOUNT_LEVEL.ROOM_ADMIN && user.Room != account.Room))
                    SendTo(user, "You haven't right privileges");
                else
                {
                    tokick.Session.Dispose();
                    account.IsKicked = true;

                    SendTo(user, "User kicked for: " + SettingsManager.Configuration.KickTimer + " sec.");
                }
            }
        }

        private static void Ban(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            string username = args[0];

            Account account = AccountManager.Get(username);
            if (account == null)
                SendTo(user, "Account not exists.");
            else if (user != null && user.Account == account)
                SendTo(user, "Cannot ban yourself.");
            else if (user != null && (account.AccountLevel < ACCOUNT_LEVEL.SERVER_ADMIN && account.AccountLevel == ACCOUNT_LEVEL.SERVER_ADMIN || user.Account.AccountLevel <= ACCOUNT_LEVEL.ROOM_ADMIN && user.Room != account.Room))
                SendTo(user, "You haven't right privileges.");
            else
            {
                User toban = UserManager.Get(username);
                toban?.Session.Dispose();

                account.IsBanned = true;
                SendTo(user, "Account banned.");
            }
        }

        private static void EnableUser(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            string username = args[0];

            Account account = AccountManager.Get(username);
            if (account == null)
                SendTo(user, "Account not exists.");
            else if (user != null && user.Account == account)
                SendTo(user, "Cannot ban yourself.");
            else if (user != null && (account.AccountLevel < ACCOUNT_LEVEL.SERVER_ADMIN && account.AccountLevel == ACCOUNT_LEVEL.SERVER_ADMIN || user.Account.AccountLevel <= ACCOUNT_LEVEL.ROOM_ADMIN && user.Room != account.Room))
                SendTo(user, "You haven't right privileges.");
            else
            {
                if (account.IsBanned)
                {
                    account.IsBanned = false;
                    SendTo(user, "Account can now login.");
                }
                else
                    SendTo(user, "Account already enabled to login.");
            }
        }

        private static void AllUsersInRoom(User user, params string[] args)
        {
            string room = ResolveRoomScope(user, args);
            if (room == null)
                return;

            var list = AccountManager.Accounts.Where(s => s.Room != null && s.Room.Name == room).ToList();

            foreach (var s in list)
                SendTo(user, $"{s.Name} - {s.AccountLevel}");
        }

        /// <summary>
        ///     Resolves which room a room-scoped command may act on. Server admins and the
        ///     console may name any room; room admins are restricted to their own room.
        ///     Returns <c>null</c> when the request was already rejected.
        /// </summary>
        private static string ResolveRoomScope(User user, string[] args)
        {
            if (user == null)
                return args.Length == 0 ? null : args[0];

            string myRoom = user.Account.Room?.Name;

            if (user.Account.AccountLevel >= ACCOUNT_LEVEL.SERVER_ADMIN)
                return args.Length == 0 ? myRoom : args[0];

            if (args.Length > 0 && !string.Equals(args[0], myRoom, StringComparison.Ordinal))
            {
                SendTo(user, "You haven't right privileges.");
                return null;
            }

            return myRoom;
        }

        private static void AllUsers(User user, params string[] args)
        {
            var list = AccountManager.Accounts.ToList();
            foreach (var s in list)
                SendTo(user, string.Format("|{0,24}|{1,24}|{2,24}|", s.Name, s.Room.Name, s.AccountLevel), true);
        }

        /// <summary>
        ///     Sends a machine-readable list of accounts. Each account is a single line in the
        ///     form <c>LSTUSR|name|room|level|banned|online</c>, terminated by <c>LSTUSR_END</c>.
        ///     Room admins only receive the accounts of their own room.
        /// </summary>
        private static void ListUsers(User user, params string[] args)
        {
            bool serverAdmin = user == null || user.Account.AccountLevel >= ACCOUNT_LEVEL.SERVER_ADMIN;
            string myRoom = user?.Account?.Room?.Name;

            foreach (Account account in AccountManager.Accounts)
            {
                if (!serverAdmin && (account.Room == null || account.Room.Name != myRoom))
                    continue;

                string room = account.Room != null ? account.Room.Name : string.Empty;
                User online = UserManager.Get(account.Name);
                SendTo(user, $"LSTUSR|{account.Name}|{room}|{(int) account.AccountLevel}|{account.IsBanned}|{online != null}");
            }

            SendTo(user, "LSTUSR_END");
        }

        /// <summary>
        ///     Sends a machine-readable list of rooms. Each room is a single line in the form
        ///     <c>LSTROM|name|accounts|online|hasPassword</c>, terminated by <c>LSTROM_END</c>.
        ///     Room admins only receive their own room.
        /// </summary>
        private static void ListRooms(User user, params string[] args)
        {
            bool serverAdmin = user == null || user.Account.AccountLevel >= ACCOUNT_LEVEL.SERVER_ADMIN;
            string myRoom = user?.Account?.Room?.Name;

            foreach (Room room in RoomManager.Rooms)
            {
                if (!serverAdmin && room.Name != myRoom)
                    continue;

                int accounts = AccountManager.Accounts.Count(a => a.Room != null && a.Room.Name == room.Name);
                bool hasPassword = !string.IsNullOrEmpty(room.Password);
                SendTo(user, $"LSTROM|{room.Name}|{accounts}|{room.Users.Count}|{hasPassword}");
            }

            SendTo(user, "LSTROM_END");
        }

        /// <summary>
        ///     Sends a machine-readable list of the accounts assigned to a room. Each account is
        ///     a single line in the form <c>LSTRMU|name|level|banned|online</c>, terminated by
        ///     <c>LSTRMU_END</c>. Room admins may only list their own room.
        /// </summary>
        private static void ListRoomUsers(User user, params string[] args)
        {
            string room = ResolveRoomScope(user, args);
            if (room == null)
                return;

            foreach (Account account in AccountManager.Accounts)
            {
                if (account.Room == null || account.Room.Name != room)
                    continue;

                User online = UserManager.Get(account.Name);
                SendTo(user, $"LSTRMU|{account.Name}|{(int) account.AccountLevel}|{account.IsBanned}|{online != null}");
            }

            SendTo(user, "LSTRMU_END");
        }

        private static void Statistics(User user, params string[] args)
        {
        }

        private static void SetPrivileges(User user, params string[] args)
        {
            if (args.Length < 2)
                return;

            Account account = AccountManager.Get(args[0]);
            if (account == null)
                SendTo(user, "Account not exists.");
            else if (user != null && account == user.Account)
                SendTo(user, "Cannot change your account privileges.");
            else
            {
                if (!int.TryParse(args[1], out int level) || level < 0 || level > 2)
                    SendTo(user, "Wrong data inserted.");
                else
                {
                    ACCOUNT_LEVEL acclevel = (ACCOUNT_LEVEL) level;
                    account.AccountLevel = acclevel;
                    SendTo(user, $"New privileges setted right: {account.Name} - {acclevel}");
                }
            }
        }

        private static void SetLoginSystem(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            if (int.TryParse(args[0], out int result) && (result == 0 || result == 1))
            {
                SettingsManager.Configuration.CredentialsSystem = (CREDENTIAL_SYSTEM) result;
                SendTo(user, "Done");
            }
            else
                SendTo(user, "Something wrong...");
        }

        /// <summary>
        ///     Server admins can manage any room; room admins can only manage their own room.
        ///     A null user is the trusted server console.
        /// </summary>
        private static bool CanManageRoom(User user, Room room)
        {
            if (user == null || user.Account.AccountLevel >= ACCOUNT_LEVEL.SERVER_ADMIN)
                return true;

            return user.Account.Room != null && user.Account.Room.Guid == room.Guid;
        }

        private static void SetRoomPassword(User user, params string[] args)
        {
            if (args.Length < 2 || SettingsManager.Configuration.CredentialsSystem == CREDENTIAL_SYSTEM.USERNAME_AND_ID)
                return;

            string name = args[0];
            string password = args[1].Trim();

            if (string.IsNullOrEmpty(name))
                SendTo(user, "Null name.");
            else if (string.IsNullOrEmpty(password))
                SendTo(user, "Null password.");
            else
            {
                Room room = RoomManager.Get(name);
                if (room == null)
                    SendTo(user, "Room not exists.");
                else if (!CanManageRoom(user, room))
                    SendTo(user, "You haven't right privileges.");
                else if (RoomManager.Rooms.Any(s => s != room && s.Password == password))
                    SendTo(user, $"Password '{password}' already setted for another room. Please insert a different password.");
                else
                {
                    room.Password = password;
                    SendTo(user, "Done!");
                }
            }
        }

        private static void GetRoomPassword(User user, params string[] args)
        {
            if (args.Length < 1 || SettingsManager.Configuration.CredentialsSystem == CREDENTIAL_SYSTEM.USERNAME_AND_ID)
                return;

            Room room = RoomManager.Get(args[0]);
            if (room == null)
                SendTo(user, "Room not exists.");
            else if (!CanManageRoom(user, room))
                SendTo(user, "You haven't right privileges.");
            else
                SendTo(user, string.IsNullOrEmpty(room.Password) ? "Password not exists for this room" : "Password: " + room.Password);
        }

        private static void SendMessage(User user, params string[] args)
        {
            if (args.Length < 1)
                return;

            SendTo(user, args[0]);
        }
    }
}