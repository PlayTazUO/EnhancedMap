using System;
using System.Collections.Generic;
using System.Xml;
using EnhancedMapServerNetCore.Managers;

namespace EnhancedMapServerNetCore.Internals
{
    public sealed class Room
    {
        private bool _autoSave;
        private string _password;

        public Room(string name, string password = "", bool createdByNonAdmin = false)
        {
            Name = name;
            _password = password;
            CreatedByNonAdmin = createdByNonAdmin;
            Guid = GuidGenerator.GenerateNew();
            Users = new List<User>();

            // Enable persistence only once the instance is fully populated, so constructing a
            // new room does not write half-initialized state to disk.
            _autoSave = true;
        }

        public Room(XmlElement node)
        {
            Name = Utility.GetText(node["name"], null);
            _password = Utility.GetText(node["password"], string.Empty);
            CreatedByNonAdmin = Convert.ToBoolean(Utility.GetText(node["createdbynonadmin"], "false"));
            if (!Guid.TryParse(Utility.GetText(node["guid"], string.Empty), out var guid))
                guid = GuidGenerator.GenerateNew();
            Guid = guid;
            Users = new List<User>();

            _autoSave = true;
        }

        public string Name { get; }

        public string Password
        {
            get => _password;
            set
            {
                if (_password == value)
                    return;

                _password = value;
                if (_autoSave)
                    RoomManager.RequestAutoSave();
            }
        }

        public Guid Guid { get; }

        public bool CreatedByNonAdmin { get; }

        public List<User> Users { get; }

        public void Save(XmlWriter xml)
        {
            xml.WriteStartElement("room");

            xml.WriteElementString("name", Name);
            xml.WriteElementString("password", Password);
            xml.WriteElementString("guid", Guid.ToString());
            xml.WriteElementString("createdbynonadmin", CreatedByNonAdmin.ToString());

            xml.WriteEndElement();
        }

        public override string ToString()
        {
            return $"{Name} - {Guid}";
        }
    }
}
