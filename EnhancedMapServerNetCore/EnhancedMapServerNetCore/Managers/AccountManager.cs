using EnhancedMapServerNetCore.Internals;
using EnhancedMapServerNetCore.Logging;
using EnhancedMapServerNetCore.Network;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Xml;

namespace EnhancedMapServerNetCore.Managers
{
    public static class AccountManager
    {
        private static readonly ConcurrentDictionary<string, Account> _accounts = new ConcurrentDictionary<string, Account>();
        private static bool _isLoading;

        public static IReadOnlyList<Account> Accounts => (IReadOnlyList<Account>)_accounts.Values;

        public static void Init()
        {
            Core.ServerInizialized += (sender, e) => { Load(); };

            Core.ServerShuttingDown += (sender, e) =>
            {
                if (e) // crashed
                {
                }
            };
        }

        public static Account Get(string name)
        {
            _accounts.TryGetValue(name, out var acc);
            return acc;
        }

        /// <summary>
        ///     Add new user by console or remote
        /// </summary>
        /// <param name="name"></param>
        /// <param name="password"></param>
        /// <param name="roomname"></param>
        /// <param name="level"></param>
        public static void Add(string name, string password, string roomname, ACCOUNT_LEVEL level)
        {
            Account account = Get(name);
            if (account != null)
                Log.Message(LogTypes.Warning, $"Account '{name}' already exists.");
            else
            {
                Room room = RoomManager.Get(roomname);
                if (room == null)
                    Log.Message(LogTypes.Panic, $"Room '{roomname}' not exists.");
                else
                {
                    account = new Account(name, password, room, level, true);
                    if (!_accounts.TryAdd(name, account))
                        Log.Message(LogTypes.Panic, $"Impossible to add account '{name}'");
                    else
                        Save();
                }
            }
        }

        /// <summary>
        ///     Add user loaded from XML
        /// </summary>
        /// <param name="account"></param>
        public static void Add(Account account)
        {
            if (Get(account.Name) != null)
                Log.Message(LogTypes.Warning, $"Account already exists '{account.Name}'");
            else
            {
                if (!_accounts.TryAdd(account.Name, account))
                    Log.Message(LogTypes.Panic, $"Impossible to add account '{account.Name}'");
                else
                    RequestAutoSave();
            }
        }

        /// <summary>
        ///     Delete an account
        /// </summary>
        /// <param name="name"></param>
        public static void Remove(string name)
        {
            if (!_accounts.TryRemove(name, out var account))
                Log.Message(LogTypes.Panic, $"Account '{name}' not exists");
            else
                RequestAutoSave();
        }

        /// <summary>
        ///     Persists the accounts after an in-memory change. Skipped while the initial load
        ///     is in progress, otherwise loading would rewrite the file for every entry.
        /// </summary>
        internal static void RequestAutoSave()
        {
            if (_isLoading)
                return;

            Save();
        }

        /// <summary>
        ///     Creates a normal account on the fly when
        ///     <see cref="Configuration.Config.AutoCreateAccounts" /> is enabled. The client's
        ///     requested room is used when it exists; otherwise the default "General" room is used.
        /// </summary>
        private static bool TryAutoCreate(string username, string password, string roomname, out Account account)
        {
            account = null;

            if (string.IsNullOrWhiteSpace(username))
            {
                Log.Message(LogTypes.Trace, "Cannot auto-create account without a username.");
                return false;
            }

            Room room = string.IsNullOrWhiteSpace(roomname) ? null : RoomManager.Get(roomname);

            if (room == null)
                room = RoomManager.Get("General");

            if (room == null)
            {
                Log.Message(LogTypes.Warning, "Cannot auto-create account: no requested room and 'General' room not found.");
                return false;
            }

            Account created = new Account(username, password, room, ACCOUNT_LEVEL.NORMAL, true);

            if (_accounts.TryAdd(username, created))
            {
                account = created;
                Save();
                Log.Message(LogTypes.Info, $"Auto-created account '{username}' in room '{room.Name}'.");
                return true;
            }

            account = Get(username);
            return account != null;
        }


        public static bool CanConnect(string username, string password, string roomname, Session session)
        {
            /*if (SettingsManager.Configuration.CredentialsSystem == Configuration.CREDENTIAL_SYSTEM.USERNAME_AND_ID)
            {

            }
            else if (SettingsManager.Configuration.CredentialsSystem == Configuration.CREDENTIAL_SYSTEM.ONLY_PASSWORD)
            {

            }
            else
            {
                throw new Exception("Wrong credentials system. WTF!?");
            }*/

            Account account = Get(username);
            if (account == null)
            {
                if (!SettingsManager.Configuration.AutoCreateAccounts)
                {
                    Log.Message(LogTypes.Trace, $"Account '{username}' not exists");
                    return false;
                }

                if (!TryAutoCreate(username, password, roomname, out account))
                    return false;
            }

            if (!account.IsPasswordGood(password))
            {
                Log.Message(LogTypes.Trace, $"Wrong password for '{username}'");
                return false;
            }

            if (account.IsBanned)
            {
                Log.Message(LogTypes.Trace, $"Account '{username}' is banned.");
                return false;
            }

            if (account.IsKicked && account.KickTime > DateTime.Now)
            {
                Log.Message(LogTypes.Trace, $"Account '{username}' is kicked. Kick time left: {account.KickTime.Subtract(DateTime.Now)}");
                return false;
            }

            if (account.IsKicked)
                account.IsKicked = false;

            ResolveRequestedRoom(account, roomname);

            if (account.Room == null)
            {
                Log.Message(LogTypes.Trace, $"Account '{username}' has not a room assigned.");
                return false;
            }

            var connectedUser = UserManager.Get(username);
            if (connectedUser != null) connectedUser.Session.Dispose();

            Log.Message(LogTypes.Trace, "Account credentials confirmed for '" + username + "'.");

            if (!UserManager.Add(account, session)) return false;

            session.IsAccepted = true;

            session.Send(new PLoginResponse(account.AccountLevel, account.Name, account.Room.Name));
            User user = UserManager.Get(session.Guid);

            // UserManager.InsertIntoRoom already announced this join to the rest of the room.
            // The new client only needs the roster of users that are already here.
            user.SendRoomUserList();
            user.RequestSharedLabels();

            return true;
        }

        /// <summary>
        ///     Applies the room/channel requested by the client at login. Existing rooms can always
        ///     be joined; a missing room is created only when
        ///     <see cref="Configuration.Config.AllowRoomCreation" /> is enabled, in which case the
        ///     first non-admin creator becomes a room admin.
        /// </summary>
        private static void ResolveRequestedRoom(Account account, string roomname)
        {
            roomname = roomname?.Trim();
            if (string.IsNullOrEmpty(roomname))
                return;

            if (roomname.Length > 64)
            {
                Log.Message(LogTypes.Warning, $"Ignoring room request from '{account.Name}': name is too long.");
                return;
            }

            lock (RoomManager.SyncRoot)
            {
                Room target = RoomManager.Get(roomname);
                bool created = false;
                bool promoteToRoomAdmin = false;

                if (target == null && SettingsManager.Configuration != null && SettingsManager.Configuration.AllowRoomCreation)
                {
                    bool createdByNonAdmin = account.AccountLevel < ACCOUNT_LEVEL.ROOM_ADMIN;
                    target = RoomManager.GetOrCreateForLogin(roomname, string.Empty, createdByNonAdmin, out created);
                    promoteToRoomAdmin = created && createdByNonAdmin;

                    if (target != null && created)
                        Log.Message(LogTypes.Info, $"Room '{target.Name}' created by '{account.Name}' on login.");
                }

                if (target == null)
                {
                    Log.Message(LogTypes.Trace, $"Requested room '{roomname}' not found for '{account.Name}'; using assigned room.");
                    return;
                }

                bool changed = false;
                if (account.Room != target)
                {
                    account.Room = target;
                    changed = true;
                }

                if (promoteToRoomAdmin)
                    account.AccountLevel = ACCOUNT_LEVEL.ROOM_ADMIN;

                if (created || changed)
                    RoomManager.RequestAutoSave();
            }
        }

        public static void Load(bool isbackup = false)
        {
            Log.Message(LogTypes.Trace, "Loading accounts...");

            _accounts.Clear();
            _isLoading = true;

            string folderPath = Path.Combine(Core.RootPath, isbackup ? "Backup" : "Data");
            if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

            string path = Path.Combine(folderPath, "Accounts.xml");

            if (!File.Exists(path))
            {
                Log.Message(LogTypes.Warning, $"Accounts files not found at '{path}'");
                _isLoading = false;
                return;
            }

            XmlDocument doc = new XmlDocument();
            int loaded = 0;

            try
            {
                doc.Load(path);
                XmlElement root = doc["accounts"];

                foreach (XmlElement account in root.GetElementsByTagName("account"))
                {
                    try
                    {
                        Account a = new Account(account);
                        Add(a);
                        loaded++;
                    }
                    catch
                    {
                        Log.Message(LogTypes.Error, "Impossible to load account");
                    }
                }
            }
            catch (Exception ex)
            {
                if (!isbackup)
                {
                    Log.Message(LogTypes.Error, "Accounts.xml file is corrupted. Trying to restore from backup");
                    Load(true);
                    Log.Message(LogTypes.Error, "Accounts.xml restored.");
                }
                else
                    Log.Message(LogTypes.Error, "Impossible to restore Accounts.xml");

                _isLoading = false;
                return;
            }

            _isLoading = false;
            Log.Message(LogTypes.Trace, $"{loaded} accounts loaded.");
        }

        public static void Save(bool isbackup = false)
        {
            string path = Path.Combine(Core.RootPath, isbackup ? "Backup" : "Data");

            if (!Directory.Exists(path))
                Directory.CreateDirectory(path);

            path = Path.Combine(path, "Accounts.xml");

            XmlWriterSettings settings = new XmlWriterSettings { Indent = true, IndentChars = "\t" };

            Log.Message(LogTypes.Trace, (isbackup ? "Backup: " : "") + "Saving accounts...");

            using (XmlWriter writer = XmlWriter.Create(path, settings))
            {
                writer.WriteStartDocument(true);
                writer.WriteStartElement("accounts");

                foreach (Account a in _accounts.Values)
                    a.Save(writer);

                writer.WriteEndElement();
            }

            Log.Message(LogTypes.Trace, (isbackup ? "Backup: " : "") + "Accounts saved.");
        }
    }
}