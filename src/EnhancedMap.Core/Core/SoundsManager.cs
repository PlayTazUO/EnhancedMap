using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using EnhancedMap.Properties;

namespace EnhancedMap.Core
{
    public enum SOUNDS_TYPE
    {
        NONE = 0,

        PANIC,
        CHATMSG,
        SIGNAL
    }

    /// <summary>
    ///     Cross-platform sound playback using the platform's native player. The embedded WAV
    ///     resources (the same files shipped in the repository Resources/ folder) are extracted
    ///     once to a temp folder and played asynchronously in a detached child process.
    /// </summary>
    public static class SoundsManager
    {
        private static readonly object _lock = new object();
        private static readonly List<Process> _active = new List<Process>();
        private static string _soundDir;

        public static event Action<SOUNDS_TYPE> SoundRequested;

        public static void Play(SOUNDS_TYPE type)
        {
            if (type == SOUNDS_TYPE.NONE)
                return;

            SoundRequested?.Invoke(type);

            try
            {
                string path = EnsureSoundFile(type);
                if (path != null)
                    StartPlayer(path);
            }
            catch
            {
                // Sound is best-effort; never let a missing player or file break the UI.
            }
        }

        private static string FileNameFor(SOUNDS_TYPE type)
        {
            switch (type)
            {
                case SOUNDS_TYPE.CHATMSG:
                    return "stairs.wav";
                case SOUNDS_TYPE.PANIC:
                    return "unsure.wav";
                case SOUNDS_TYPE.SIGNAL:
                    return "light.wav";
                default:
                    return null;
            }
        }

        private static Stream StreamFor(SOUNDS_TYPE type)
        {
            switch (type)
            {
                case SOUNDS_TYPE.CHATMSG:
                    return Resources.stairs;
                case SOUNDS_TYPE.PANIC:
                    return Resources.unsure;
                case SOUNDS_TYPE.SIGNAL:
                    return Resources.light;
                default:
                    return null;
            }
        }

        private static string EnsureSoundFile(SOUNDS_TYPE type)
        {
            string name = FileNameFor(type);
            if (string.IsNullOrEmpty(name))
                return null;

            lock (_lock)
            {
                if (_soundDir == null)
                    _soundDir = Path.Combine(Path.GetTempPath(), "enhancedmap-sounds");

                string path = Path.Combine(_soundDir, name);
                if (File.Exists(path) && new FileInfo(path).Length > 0)
                    return path;

                Directory.CreateDirectory(_soundDir);
                using (Stream src = StreamFor(type))
                {
                    if (src == null || src == Stream.Null)
                        return null;
                    using (FileStream dst = File.Create(path))
                        src.CopyTo(dst);
                }

                return path;
            }
        }

        private static void StartPlayer(string path)
        {
            var psi = new ProcessStartInfo
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = false,
                RedirectStandardError = false
            };

            if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
            {
                psi.FileName = "/usr/bin/afplay";
                psi.ArgumentList.Add(path);
            }
            else if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
            {
                string escaped = path.Replace("'", "''");
                string script = "$p=New-Object System.Media.SoundPlayer '" + escaped + "'; $p.PlaySync()";
                psi.FileName = "powershell";
                psi.ArgumentList.Add("-NoProfile");
                psi.ArgumentList.Add("-NonInteractive");
                psi.ArgumentList.Add("-WindowStyle");
                psi.ArgumentList.Add("Hidden");
                psi.ArgumentList.Add("-Command");
                psi.ArgumentList.Add(script);
            }
            else
            {
                string player = FindPlayer(out string[] args);
                if (player == null)
                    return;

                psi.FileName = player;
                foreach (string arg in args)
                    psi.ArgumentList.Add(arg);
                psi.ArgumentList.Add(path);
            }

            lock (_lock)
            {
                for (int i = _active.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        if (_active[i].HasExited)
                        {
                            _active[i].Dispose();
                            _active.RemoveAt(i);
                        }
                    }
                    catch
                    {
                        _active.RemoveAt(i);
                    }
                }

                Process started = Process.Start(psi);
                if (started != null)
                    _active.Add(started);
            }
        }

        private static string FindPlayer(out string[] args)
        {
            if (FindOnPath("paplay"))
            {
                args = Array.Empty<string>();
                return "paplay";
            }

            if (FindOnPath("pw-play"))
            {
                args = Array.Empty<string>();
                return "pw-play";
            }

            if (FindOnPath("aplay"))
            {
                args = new[] {"-q"};
                return "aplay";
            }

            if (FindOnPath("ffplay"))
            {
                args = new[] {"-nodisp", "-autoexit", "-loglevel", "quiet"};
                return "ffplay";
            }

            args = Array.Empty<string>();
            return null;
        }

        private static bool FindOnPath(string program)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
            foreach (string dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    if (File.Exists(Path.Combine(dir, program)))
                        return true;
                }
                catch
                {
                }
            }

            return false;
        }
    }
}
