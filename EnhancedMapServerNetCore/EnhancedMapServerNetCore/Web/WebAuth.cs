using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace EnhancedMapServerNetCore.Web
{
    public enum LoginResult
    {
        Success,
        Invalid,
        Locked
    }

    /// <summary>
    ///     Password + session cookie authentication for the lightweight web UI. A fresh random
    ///     password is generated per process and printed in the CLI; successful logins receive a
    ///     random in-memory session token stored in an HttpOnly cookie.
    /// </summary>
    public sealed class WebAuth
    {
        public const string CookieName = "em_web_session";
        private const int PasswordLength = 20;
        private const int SessionHours = 12;
        private const int MaxFailedAttempts = 5;
        private static readonly TimeSpan FailedWindow = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan LockoutTime = TimeSpan.FromMinutes(1);

        private readonly object _sync = new object();
        private readonly byte[] _passwordHash;
        private readonly Dictionary<string, DateTime> _sessions = new Dictionary<string, DateTime>();
        private readonly Dictionary<string, FailedLogin> _failed = new Dictionary<string, FailedLogin>();

        public WebAuth()
        {
            Password = GeneratePassword(PasswordLength);
            _passwordHash = Hash(Password);
        }

        public string Password { get; }

        public static string GeneratePassword(int length)
        {
            const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
            byte[] random = new byte[length];
            RandomNumberGenerator.Fill(random);
            char[] chars = new char[length];

            for (int i = 0; i < length; i++)
                chars[i] = alphabet[random[i] % alphabet.Length];

            return new string(chars);
        }

        public LoginResult TryLogin(HttpRequestData request, out string token, out string error)
        {
            token = null;
            error = null;

            string key = GetClientKey(request);
            DateTime now = DateTime.UtcNow;

            lock (_sync)
            {
                PruneLocked(now);

                if (_failed.TryGetValue(key, out FailedLogin failed) && failed.LockedUntil > now)
                {
                    error = "Too many attempts. Try again later.";
                    return LoginResult.Locked;
                }
            }

            string provided = ReadPassword(request);
            if (string.IsNullOrEmpty(provided) || !FixedTimeEquals(Hash(provided), _passwordHash))
            {
                // Slow down online guessing a little without blocking all requests for long.
                Thread.Sleep(150);

                lock (_sync)
                {
                    if (!_failed.TryGetValue(key, out FailedLogin failed) || now - failed.WindowStart > FailedWindow)
                    {
                        failed = new FailedLogin {WindowStart = now};
                        _failed[key] = failed;
                    }

                    failed.Count++;
                    if (failed.Count >= MaxFailedAttempts)
                    {
                        failed.LockedUntil = now.Add(LockoutTime);
                        failed.Count = 0;
                        failed.WindowStart = now;
                    }
                }

                error = "Invalid password.";
                return LoginResult.Invalid;
            }

            token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

            lock (_sync)
            {
                _failed.Remove(key);
                PruneSessions(now);
                _sessions[token] = now.AddHours(SessionHours);
            }

            return LoginResult.Success;
        }

        public bool IsAuthenticated(HttpRequestData request)
        {
            string token = ReadCookie(request, CookieName);
            if (string.IsNullOrEmpty(token))
                return false;

            DateTime now = DateTime.UtcNow;

            lock (_sync)
            {
                if (!_sessions.TryGetValue(token, out DateTime expiry))
                    return false;

                if (expiry <= now)
                {
                    _sessions.Remove(token);
                    return false;
                }

                _sessions[token] = now.AddHours(SessionHours);
                return true;
            }
        }

        public void Logout(HttpRequestData request)
        {
            string token = ReadCookie(request, CookieName);
            if (string.IsNullOrEmpty(token))
                return;

            lock (_sync)
            {
                _sessions.Remove(token);
            }
        }

        public string BuildSessionCookie(string token)
        {
            return $"{CookieName}={token}; HttpOnly; SameSite=Strict; Path=/; Max-Age={SessionHours * 3600}";
        }

        public string BuildLogoutCookie()
        {
            return $"{CookieName}=; HttpOnly; SameSite=Strict; Path=/; Max-Age=0";
        }

        private void PruneSessions(DateTime now)
        {
            if (_sessions.Count == 0)
                return;

            List<string> expired = null;
            foreach (KeyValuePair<string, DateTime> pair in _sessions)
            {
                if (pair.Value <= now)
                {
                    expired ??= new List<string>();
                    expired.Add(pair.Key);
                }
            }

            if (expired != null)
            {
                foreach (string key in expired)
                    _sessions.Remove(key);
            }
        }

        private void PruneLocked(DateTime now)
        {
            if (_failed.Count == 0)
                return;

            List<string> stale = null;
            foreach (KeyValuePair<string, FailedLogin> pair in _failed)
            {
                if (pair.Value.LockedUntil <= now && now - pair.Value.WindowStart > FailedWindow)
                {
                    stale ??= new List<string>();
                    stale.Add(pair.Key);
                }
            }

            if (stale != null)
            {
                foreach (string key in stale)
                    _failed.Remove(key);
            }
        }

        private static string GetClientKey(HttpRequestData request)
        {
            return request.RemoteAddress?.ToString() ?? "unknown";
        }

        private static byte[] Hash(string input)
        {
            return SHA256.HashData(Encoding.UTF8.GetBytes(input ?? string.Empty));
        }

        private static bool FixedTimeEquals(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length)
                return false;

            return CryptographicOperations.FixedTimeEquals(a, b);
        }

        public static string ReadPassword(HttpRequestData request)
        {
            try
            {
                using (JsonDocument doc = JsonDocument.Parse(request.BodyText))
                {
                    if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("password", out JsonElement value) && value.ValueKind == JsonValueKind.String)
                        return value.GetString() ?? string.Empty;
                }
            }
            catch
            {
            }

            return string.Empty;
        }

        public static string ReadCookie(HttpRequestData request, string name)
        {
            string cookie = request.Header("Cookie");
            if (string.IsNullOrEmpty(cookie))
                return null;

            foreach (string part in cookie.Split(';'))
            {
                int equals = part.IndexOf('=');
                if (equals <= 0)
                    continue;

                if (string.Equals(part.Substring(0, equals).Trim(), name, StringComparison.Ordinal))
                    return part.Substring(equals + 1).Trim();
            }

            return null;
        }

        private sealed class FailedLogin
        {
            public int Count;
            public DateTime LockedUntil;
            public DateTime WindowStart;
        }
    }
}
