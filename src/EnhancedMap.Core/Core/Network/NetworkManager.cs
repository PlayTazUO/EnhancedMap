using System;
using System.Linq;
using System.Net;
using EnhancedMap.Core.MapObjects;
using EnhancedMap.Diagnostic;

namespace EnhancedMap.Core.Network
{
    [Flags]
    public enum AccessLevel
    {
        Normal,
        RoomAdmin,
        ServerAdmin
    }

    public static class NetworkManager
    {
        private static readonly Timer _TimerReconnect;
        private static readonly object _reconnectLock = new object();
        private static int _retryCount;

        static NetworkManager()
        {
            SocketClient = new SocketClient();

            SocketClient.Disconnected += (sender, e) =>
            {
                RenderObjectsManager.Get<UserObject>().ToList().ForEach(s => s.Dispose());
                RenderObjectsManager.Get<SharedLabelObject>().ToList().ForEach(s => s.Dispose());
            };

            // A successful login ends any run of failed reconnect attempts.
            SocketClient.Connected += (sender, e) => CancelReconnect();

            _TimerReconnect = TimerManager.Create(1000, 1000, OnReconnectTimerTick, false);
        }

        private static bool AutoReconnectEnabled => Global.SettingsCollection["autorreconnect"].ToBool();

        public static SocketClient SocketClient { get; }

        /// <summary>
        ///     Validates the configured connection settings and, if valid, starts connecting.
        ///     Returns <c>false</c> when the settings are invalid (bad address/port/credentials);
        ///     callers can use this to send the user to the settings screen.
        /// </summary>
        public static bool Connect()
        {
            return ConnectInternal(true);
        }

        private static bool ConnectInternal(bool manual)
        {
            string ip = Global.SettingsCollection["ip"].ToString();
            int port = Global.SettingsCollection["port"].ToInt();

            IPAddress addr = Resolve(ip);
            if (addr == null || addr == IPAddress.None)
                return false;
            if (port < IPEndPoint.MinPort || port > IPEndPoint.MaxPort)
                return false;
            if (string.IsNullOrEmpty(Global.SettingsCollection["username"].ToString()))
                return false;
            if (string.IsNullOrEmpty(Global.SettingsCollection["password"].ToString()))
                return false;

            // A manual attempt starts a fresh run of retries; an automatic one
            // continues the current run so the backoff keeps growing.
            if (manual)
                ResetRetryCount();

            if (_TimerReconnect.IsRunning)
                _TimerReconnect.Stop();

            SocketClient.Connect(new IPEndPoint(addr, port));
            return true;
        }

        /// <summary>
        ///     Disconnects from the server. Pass <c>true</c> when the connection dropped
        ///     unexpectedly (socket error/closed by the server): if the "Auto reconnect"
        ///     setting is enabled, a reconnect is scheduled. Pass <c>false</c> when the user
        ///     deliberately disconnects, which also cancels any pending reconnect.
        /// </summary>
        public static void Disconnect(bool autoReconnect)
        {
            if (SocketClient.IsConnected || SocketClient.IsRunning)
                SocketClient.Disconnect();

            PacketHandlers.ClearMessages();

            if (autoReconnect && AutoReconnectEnabled)
                ScheduleReconnect();
            else
                CancelReconnect();
        }

        /// <summary>
        ///     Schedules the next reconnect attempt after 1 second × the retry count
        ///     (1s for the first retry, 2s for the second, and so on).
        /// </summary>
        private static void ScheduleReconnect()
        {
            int retry;

            lock (_reconnectLock)
            {
                if (_TimerReconnect.IsRunning)
                    return;

                _retryCount++;
                retry = _retryCount;

                long delay = (long) retry * 1000;
                int delayMs = delay > int.MaxValue ? int.MaxValue : (int) delay;
                _TimerReconnect.Restart(delayMs, delayMs);
            }

            Logger.Log($"Connection lost. Auto-reconnect attempt {retry} in {retry}s.");
        }

        /// <summary>
        ///     Cancels a pending auto-reconnect attempt (if any) and resets the retry
        ///     count, without disconnecting an established connection.
        /// </summary>
        public static void CancelReconnect()
        {
            lock (_reconnectLock)
            {
                _TimerReconnect.Stop();
                _retryCount = 0;
            }
        }

        private static void ResetRetryCount()
        {
            lock (_reconnectLock)
                _retryCount = 0;
        }

        private static void OnReconnectTimerTick()
        {
            // One-shot: the outcome of the attempt (success, failure, or an attempt
            // already in flight) decides whether/when the next retry is scheduled.
            _TimerReconnect.Stop();

            if (!AutoReconnectEnabled)
            {
                ResetRetryCount();
                return;
            }

            if (SocketClient.IsConnected || SocketClient.IsRunning || SocketClient.Status == ConnectionStatus.Waiting)
                return;

            if (!ConnectInternal(false))
                ScheduleReconnect();
        }

        private static IPAddress Resolve(string addr)
        {
            var ip = IPAddress.None;

            if (string.IsNullOrEmpty(addr))
                return ip;

            if (!IPAddress.TryParse(addr, out ip))
            {
                try
                {
                    var iphe = Dns.GetHostEntry(addr);
                    if (iphe.AddressList.Length > 0)
                        ip = iphe.AddressList[iphe.AddressList.Length - 1];
                }
                catch
                {
                }
            }

            return ip;
        }
    }
}