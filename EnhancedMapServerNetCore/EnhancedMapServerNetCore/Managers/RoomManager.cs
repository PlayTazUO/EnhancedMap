using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using EnhancedMapServerNetCore.Internals;
using EnhancedMapServerNetCore.Logging;

namespace EnhancedMapServerNetCore.Managers
{
    public static class RoomManager
    {
        private static readonly ConcurrentDictionary<string, Room> _rooms = new ConcurrentDictionary<string, Room>();
        private static readonly object _sync = new object();
        private static bool _isLoading;

        public static ICollection<Room> Rooms => _rooms.Values;

        internal static object SyncRoot => _sync;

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

        public static Room Get(string name)
        {
            _rooms.TryGetValue(name, out var room);
            return room;
        }

        public static void Add(string name, string password = "", bool createdByNonAdmin = false)
        {
            Room room = Get(name);
            if (room != null)
                Log.Message(LogTypes.Warning, $"Room '{name}' already exists.");
            else
            {
                room = new Room(name, password, createdByNonAdmin);
                if (!_rooms.TryAdd(name, room))
                    Log.Message(LogTypes.Panic, "Impossible to add room '" + name + "'.");
                else
                    RequestAutoSave();
            }
        }

        /// <summary>
        ///     Creates a room for a user login. Unlike <see cref="Add" /> this does not trigger a
        ///     save, so the caller can assign the creator's account to the room before pruning runs.
        /// </summary>
        internal static Room GetOrCreateForLogin(string name, string password, bool createdByNonAdmin, out bool created)
        {
            lock (_sync)
            {
                if (_rooms.TryGetValue(name, out Room existing))
                {
                    created = false;
                    return existing;
                }

                Room room = new Room(name, password, createdByNonAdmin);
                if (!_rooms.TryAdd(name, room))
                {
                    created = false;
                    return Get(name);
                }

                created = true;
                return room;
            }
        }

        public static void Add(Room room)
        {
            if (Get(room.Name) != null)
                Log.Message(LogTypes.Warning, $"Room already exists '{room.Name}'");
            else
            {
                if (!_rooms.TryAdd(room.Name, room))
                    Log.Message(LogTypes.Panic, $"Impossible to add room '{room.Name}'");
                else
                    RequestAutoSave();
            }
        }

        public static void Remove(string name)
        {
            if (!_rooms.TryRemove(name, out var room))
                Log.Message(LogTypes.Panic, "Room '" + name + "' not exists.");
            else
                RequestAutoSave();
        }

        /// <summary>
        ///     Persists the rooms after an in-memory change. Skipped while the initial load is in
        ///     progress, otherwise loading would rewrite the file for every entry.
        /// </summary>
        internal static void RequestAutoSave()
        {
            if (_isLoading)
                return;

            Save();
        }

        public static void Load(bool isbackup = false)
        {
            Log.Message(LogTypes.Trace, "Loading rooms...");

            _rooms.Clear();
            _isLoading = true;

            string folderPath = Path.Combine(Core.RootPath, isbackup ? "Backup" : "Data");
            if (!Directory.Exists(folderPath)) Directory.CreateDirectory(folderPath);

            string path = Path.Combine(folderPath, "Rooms.xml");

            if (!File.Exists(path))
            {
                Log.Message(LogTypes.Warning, $"Rooms files not found at '{path}'");
                _isLoading = false;
                return;
            }

            XmlDocument doc = new XmlDocument();
            int loaded = 0;

            try
            {
                doc.Load(path);
                XmlElement root = doc["rooms"];

                foreach (XmlElement room in root.GetElementsByTagName("room"))
                {
                    try
                    {
                        Room a = new Room(room);
                        Add(a);
                        loaded++;
                    }
                    catch
                    {
                        Log.Message(LogTypes.Error, "Impossible to load room");
                    }
                }
            }
            catch (Exception ex)
            {
                if (!isbackup)
                {
                    Log.Message(LogTypes.Error, "Rooms.xml file is corrupted. Trying to restore from backup");
                    Load(true);
                    Log.Message(LogTypes.Error, "Rooms.xml restored.");
                }
                else
                    Log.Message(LogTypes.Error, "Impossible to restore Rooms.xml");

                _isLoading = false;
                return;
            }

            _isLoading = false;
            Log.Message(LogTypes.Trace, $"{loaded} rooms loaded.");
        }

        public static void Save(bool isbackup = false)
        {
            lock (_sync)
            {
                PruneRooms();

                string path = Path.Combine(Core.RootPath, isbackup ? "Backup" : "Data");

                if (!Directory.Exists(path))
                    Directory.CreateDirectory(path);

                path = Path.Combine(path, "Rooms.xml");

                XmlWriterSettings settings = new XmlWriterSettings {Indent = true, IndentChars = "\t"};

                Log.Message(LogTypes.Trace, (isbackup ? "Backup: " : "") + "Saving rooms...");

                using (XmlWriter writer = XmlWriter.Create(path, settings))
                {
                    writer.WriteStartDocument(true);
                    writer.WriteStartElement("rooms");

                    foreach (Room a in _rooms.Values)
                        a.Save(writer);

                    writer.WriteEndElement();
                }

                Log.Message(LogTypes.Trace, (isbackup ? "Backup: " : "") + "Rooms saved.");
            }
        }

        /// <summary>
        ///     Removes user-created rooms that no account is assigned to when automatic pruning is
        ///     enabled. Rooms created by admins (and the default General room) are never pruned.
        /// </summary>
        private static void PruneRooms()
        {
            if (SettingsManager.Configuration == null || !SettingsManager.Configuration.AutoPruneRooms)
                return;

            foreach (Room room in _rooms.Values)
            {
                if (room == null || !room.CreatedByNonAdmin || room.Name == "General")
                    continue;

                bool assigned = false;

                foreach (Account account in AccountManager.Accounts)
                {
                    if (account != null && account.Room != null && account.Room.Guid == room.Guid)
                    {
                        assigned = true;
                        break;
                    }
                }

                if (!assigned)
                {
                    lock (room.Users)
                    {
                        assigned = room.Users.Count > 0;
                    }
                }

                if (assigned)
                    continue;

                if (_rooms.TryRemove(room.Name, out _))
                    Log.Message(LogTypes.Info, $"Pruned empty user-created room '{room.Name}'.");
            }
        }
    }
}