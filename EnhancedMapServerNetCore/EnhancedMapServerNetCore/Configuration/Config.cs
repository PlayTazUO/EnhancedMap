using System;
using System.Net;
using System.Xml;

namespace EnhancedMapServerNetCore.Configuration
{
    public enum CREDENTIAL_SYSTEM
    {
        USERNAME_AND_ID,
        ONLY_PASSWORD
    }

    public sealed class Config
    {
        public Config()
        {
        }

        public Config(XmlElement xml)
        {
            XmlElement set = xml["setting"];

            Port = Convert.ToUInt16(Utility.GetText(set["port"], "8887"));
            if (Port < IPEndPoint.MinPort || Port > IPEndPoint.MaxPort)
                Port = 8887;

            KickTimer = Convert.ToUInt32(Utility.GetText(set["kicktimer"], "15"));
            if (KickTimer <= 0)
                KickTimer = 15;

            int cred = Convert.ToInt32(Utility.GetText(set["credentialssystem"], "0"));
            if (cred == 0 || cred == 1)
                CredentialsSystem = (CREDENTIAL_SYSTEM) cred;

            MaxSimultaneConnections = Convert.ToUInt16(Utility.GetText(set["maxsimultaneconnections"], "10"));
            MaxActiveConnections = Convert.ToUInt16(Utility.GetText(set["maxactiveconnections"], "1000"));
            AutoCreateAccounts = Convert.ToBoolean(Utility.GetText(set["autocreateaccounts"], "false"));
            AllowRoomCreation = Convert.ToBoolean(Utility.GetText(set["allowroomcreation"], "false"));
            AutoPruneRooms = Convert.ToBoolean(Utility.GetText(set["autoprunerooms"], "true"));
            WebDashboardEnabled = Convert.ToBoolean(Utility.GetText(set["webdashboardenabled"], "false"));

            ushort dashboardPort = Convert.ToUInt16(Utility.GetText(set["webdashboardport"], "8888"));
            if (dashboardPort < 1)
                dashboardPort = 8888;
            WebDashboardPort = dashboardPort;

            WebDashboardIp = TryNormalizeIpAddress(Utility.GetText(set["webdashboardip"], "0.0.0.0"), out string dashboardIp)
                ? dashboardIp
                : IPAddress.Any.ToString();
        }


        public ushort Port { get; set; } = 8887;
        public uint KickTimer { get; set; } = 15;
        public CREDENTIAL_SYSTEM CredentialsSystem { get; set; }
        public ushort MaxSimultaneConnections { get; set; } = 10;
        public ushort MaxActiveConnections { get; set; } = 1000;
        public bool AutoCreateAccounts { get; set; }
        public bool AllowRoomCreation { get; set; }
        public bool AutoPruneRooms { get; set; } = true;
        public bool WebDashboardEnabled { get; set; }
        public string WebDashboardIp { get; set; } = "0.0.0.0";
        public ushort WebDashboardPort { get; set; } = 8888;


        public static bool TryNormalizeIpAddress(string value, out string normalized)
        {
            normalized = null;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            if (!IPAddress.TryParse(value.Trim(), out IPAddress address))
                return false;

            normalized = address.ToString();
            return true;
        }


        public void Save(XmlWriter writer)
        {
            writer.WriteStartElement("setting");

            writer.WriteElementString("port", Port.ToString());
            writer.WriteElementString("kicktimer", KickTimer.ToString());
            writer.WriteElementString("credentialssystem", ((int) CredentialsSystem).ToString());
            writer.WriteElementString("maxsimultaneconnections", MaxSimultaneConnections.ToString());
            writer.WriteElementString("maxactiveconnections", MaxActiveConnections.ToString());
            writer.WriteElementString("autocreateaccounts", AutoCreateAccounts.ToString());
            writer.WriteElementString("allowroomcreation", AllowRoomCreation.ToString());
            writer.WriteElementString("autoprunerooms", AutoPruneRooms.ToString());
            writer.WriteElementString("webdashboardenabled", WebDashboardEnabled.ToString());
            writer.WriteElementString("webdashboardip", WebDashboardIp);
            writer.WriteElementString("webdashboardport", WebDashboardPort.ToString());

            writer.WriteEndElement();
        }
    }
}