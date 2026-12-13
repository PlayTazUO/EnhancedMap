using System;
using System.Collections.Generic;
using System.Linq;
using EnhancedMapServerNetCore.Network;

namespace EnhancedMapServerNetCore.Internals
{
    public class User : IEquatable<User>
    {
        private readonly byte[] _fontSize = new byte[4];

        public User(string name, Session socket)
        {
            Name = name;
            Session = socket;
            Font = string.Empty;
        }

        public User(Account account, Session socket) : this(account.Name, socket)
        {
            Account = account;
            Room = Account.Room;
        }

        public string Name { get; }
        public Guid Guid => Session.Guid;
        public Session Session { get; }
        public Account Account { get; }
        public Room Room { get; }
        public List<SharedLabel> SharedLabels { get; } = new List<SharedLabel>();

        // Last PUserData (0x25) sent by this user. It is replayed to clients that join the room so
        // they can show every user right away instead of waiting for their next update.
        public bool HasPlayerData { get; private set; }
        public ushort X { get; private set; }
        public ushort Y { get; private set; }
        public byte Map { get; private set; }
        public ushort Hp { get; private set; }
        public ushort Stam { get; private set; }
        public ushort Mana { get; private set; }
        public ushort MaxHp { get; private set; }
        public ushort MaxStam { get; private set; }
        public ushort MaxMana { get; private set; }
        public byte Flag { get; private set; }
        public bool IsPanic { get; private set; }
        public uint Color { get; private set; }
        public string Font { get; private set; }
        public byte FontStyle { get; private set; }

        public void UpdatePlayerData(ushort x, ushort y, byte map, ushort hp, ushort stam, ushort mana, ushort maxhp, ushort maxstam, ushort maxmana, byte flag, bool ispanic, uint color, string font, byte[] fontSize, byte fontstyle)
        {
            X = x;
            Y = y;
            Map = map;
            Hp = hp;
            Stam = stam;
            Mana = mana;
            MaxHp = maxhp;
            MaxStam = maxstam;
            MaxMana = maxmana;
            Flag = flag;
            IsPanic = ispanic;
            Color = color;
            Font = font ?? string.Empty;
            FontStyle = fontstyle;

            if (fontSize != null)
            {
                for (int i = 0; i < _fontSize.Length && i < fontSize.Length; i++)
                    _fontSize[i] = fontSize[i];
            }

            HasPlayerData = true;
        }

        public PUserData ToUserData()
        {
            return new PUserData(X, Y, Map, Hp, Stam, Mana, MaxHp, MaxStam, MaxMana, Flag, IsPanic, Color, (byte) Font.Length, Font, _fontSize, FontStyle, Name);
        }

        /// <summary>
        ///     Sends the current roster of the room (everyone but this user) to this session. Users
        ///     that already sent a position/status update are followed by a replayed PUserData so the
        ///     receiving client can draw them immediately.
        /// </summary>
        public void SendRoomUserList()
        {
            User[] others;

            lock (Room.Users)
            {
                others = Room.Users.Where(u => u != null && u != this && u.Session != null && !u.Session.IsDisposed).ToArray();
            }

            Session.Send(new PUserList(others.Select(u => u.Name)));

            for (int i = 0; i < others.Length; i++)
                if (others[i].HasPlayerData)
                    Session.Send(others[i].ToUserData());
        }

        public bool Equals(User other)
        {
            return other.Guid.Equals(Guid);
        }

        public void SendToUsersInRoom(PacketWriter packet)
        {
            for (int i = 0; i < Room.Users.Count; i++)
            {
                var user = Room.Users[i];
                if (user != null && user.Session != null && !user.Session.IsDisposed && user != this) user.Session.Send(packet);
            }
        }


        public void RequestSharedLabels()
        {
            for (int i = 0; i < Room.Users.Count; i++)
            {
                User user = Room.Users[i];
                if (user != null && user.Session != null && !user.Session.IsDisposed)
                {
                    for (int j = 0; j < user.SharedLabels.Count; j++)
                    {
                        SharedLabel label = user.SharedLabels[j];
                        Session.Send(new PSharedLabel(label.X, label.Y, label.Map, label.Description, user.Name));
                    }
                }
            }
        }

        public override string ToString()
        {
            return $"{Name} - {Guid}";
        }
    }
}