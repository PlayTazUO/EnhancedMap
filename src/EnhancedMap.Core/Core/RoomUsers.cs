using System;
using System.Collections.Generic;
using System.Linq;
using EnhancedMap.Core.MapObjects;

namespace EnhancedMap.Core
{
    /// <summary>
    ///     Tracks the users connected to the same room as this client.
    ///     <para>
    ///         The server sends the current roster right after a successful login (packet <c>0x33</c>)
    ///         and a <c>0x29</c> join/leave notification for every later change, so this list is
    ///         authoritative. It is kept separately from the renderer because a <see cref="UserObject" />
    ///         that stops sending updates is dropped after its idle life time while the user is still
    ///         connected.
    ///     </para>
    /// </summary>
    public static class RoomUsers
    {
        private static readonly object _sync = new object();
        private static readonly Dictionary<string, UserObject> _users = new Dictionary<string, UserObject>(StringComparer.Ordinal);

        /// <summary>Raised when a user is known to be in the room (roster entry or live join).</summary>
        public static event EventHandler<UserObject> UserConnected;

        /// <summary>Raised when a user left the room or the connection dropped.</summary>
        public static event EventHandler<UserObject> UserDisconnected;

        /// <summary>Raised after the list has been cleared, e.g. when the socket disconnects.</summary>
        public static event EventHandler Cleared;

        /// <summary>Snapshot of the connected users, ordered by name.</summary>
        public static UserObject[] All
        {
            get
            {
                lock (_sync)
                    return _users.Values.OrderBy(u => u.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        /// <summary>Snapshot of the connected user names, ordered alphabetically.</summary>
        public static string[] Names
        {
            get
            {
                lock (_sync)
                    return _users.Keys.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToArray();
            }
        }

        public static bool IsEmpty
        {
            get
            {
                lock (_sync)
                    return _users.Count == 0;
            }
        }

        public static bool Contains(string name)
        {
            if (string.IsNullOrEmpty(name))
                return false;

            lock (_sync)
                return _users.ContainsKey(name);
        }

        public static UserObject Get(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            lock (_sync)
            {
                _users.TryGetValue(name, out UserObject user);
                return user;
            }
        }

        /// <summary>
        ///     Registers a user name and returns its <see cref="UserObject" />. Calling it again for a
        ///     known user is a no-op; a new object is only created when the previous one was dropped by
        ///     the renderer because it went idle.
        /// </summary>
        public static UserObject Connect(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            UserObject user;
            bool addToRenderer = false;

            lock (_sync)
            {
                if (_users.TryGetValue(name, out user) && !user.IsDisposing)
                    return user;

                // Adopt an object another handler created without going through this list (e.g. a
                // shared label for a user whose roster entry was dropped).
                user = RenderObjectsManager.GetUser(name);
                if (user == null)
                {
                    user = new UserObject(name);
                    addToRenderer = true;
                }

                _users[name] = user;
            }

            if (addToRenderer)
                RenderObjectsManager.AddUser(user);

            UserConnected?.Invoke(null, user);

            return user;
        }

        /// <summary>Removes a user from the list and marks its render object for disposal.</summary>
        public static void Disconnect(string name)
        {
            if (string.IsNullOrEmpty(name))
                return;

            UserObject user;

            lock (_sync)
            {
                if (!_users.TryGetValue(name, out user))
                    return;

                _users.Remove(name);
            }

            if (ReferenceEquals(Global.TrackedUser, user))
                Global.TrackedUser = null;

            user.Dispose();

            UserDisconnected?.Invoke(null, user);
        }

        /// <summary>
        ///     Replaces the list with the roster received from the server: unknown names are removed,
        ///     missing ones are added. Used on login so a reconnect starts from a clean state.
        /// </summary>
        public static void SetRoster(IEnumerable<string> names)
        {
            var roster = new HashSet<string>(names ?? Enumerable.Empty<string>(), StringComparer.Ordinal);

            string[] removed;

            lock (_sync)
                removed = _users.Keys.Where(n => !roster.Contains(n)).ToArray();

            for (int i = 0; i < removed.Length; i++)
                Disconnect(removed[i]);

            foreach (string name in roster)
                Connect(name);
        }

        /// <summary>Drops every user, e.g. when the network connection is lost.</summary>
        public static void Clear()
        {
            UserObject[] users;

            lock (_sync)
            {
                users = _users.Values.ToArray();
                _users.Clear();
            }

            // Remembered center user (Global.SettingsCollection["centeruser"]) is kept on purpose so
            // Global.TryAutoCenter follows it again once the user reappears.
            Global.TrackedUser = null;

            for (int i = 0; i < users.Length; i++)
                users[i].Dispose();

            for (int i = 0; i < users.Length; i++)
                UserDisconnected?.Invoke(null, users[i]);

            Cleared?.Invoke(null, EventArgs.Empty);
        }
    }
}
