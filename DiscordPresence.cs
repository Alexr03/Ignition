// Discord Rich Presence: shows "In the launcher" or what is being played, and for how long, on the user's Discord
// profile. Spoken over Discord's local IPC pipe (\\.\pipe\discord-ipc-N) with its JSON frames, so no library is
// needed. Nothing is sent anywhere but to the Discord app on this PC, and only while Settings > Discord is on.
using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Ignition
{
    sealed class DiscordPresence : IDisposable
    {
        /// <summary>The Discord application whose name shows as "Playing …" (made at discord.com/developers).
        /// launcher.ini's discord_app_id wins over it.</summary>
        public const string DefaultAppId = "1579037105131094028";

        /// <summary>The picture shown with the presence: an art asset of this name uploaded to the Discord application
        /// (Rich Presence > Art Assets). Without one, Discord shows the application's icon.</summary>
        const string LargeImage = "logo";

        readonly string appId;
        readonly object io = new object();
        NamedPipeClientStream pipe;
        string wanted;          // the activity JSON to show, or null to clear
        int busy;

        /// <summary>The translation layer named in the picture's tooltip ("larp" or "Darner").</summary>
        public string LayerName = "larp";

        public DiscordPresence(string appId) { this.appId = appId; }

        public static bool HasAppId(string appId) => !string.IsNullOrWhiteSpace(appId) && appId.Trim().Length >= 15;

        /// <summary>Shows an activity. <paramref name="startedUtc"/> makes Discord count the time since then.</summary>
        public void Set(string details, string state, DateTime? startedUtc)
        {
            var sb = new StringBuilder("{");
            sb.Append("\"details\":").Append(Json(Cut(details))).Append(',');
            if (!string.IsNullOrEmpty(state)) sb.Append("\"state\":").Append(Json(Cut(state))).Append(',');
            if (startedUtc.HasValue)
                sb.Append("\"timestamps\":{\"start\":").Append((long)(startedUtc.Value - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds).Append("},");
            sb.Append("\"assets\":{\"large_image\":").Append(Json(LargeImage)).Append(",\"large_text\":").Append(Json(LayerName + " · Ignition")).Append("}");
            sb.Append('}');
            wanted = sb.ToString();
            Kick();
        }

        public void Clear() { wanted = null; Kick(); }

        /// <summary>Sends the current activity again at the next Set, even when it hasn't changed.</summary>
        public void Resend() => attempted = null;

        static string Cut(string s) => s == null ? "" : s.Length > 120 ? s.Substring(0, 120) : s;

        /// <summary>Sends the newest wish on a worker thread; a wish made while one is sent is sent after it.</summary>
        void Kick()
        {
            if (Interlocked.Exchange(ref busy, 1) == 1) return;
            Task.Run(() =>
            {
                try
                {
                    while (true)
                    {
                        string now = wanted;
                        if (attempted != null && now == attempted.Value) break;
                        lock (io) Send(now);
                        attempted = new StrongBox(now);
                    }
                }
                finally { Interlocked.Exchange(ref busy, 0); }
                // a wish made just as the worker finished
                if (attempted == null || wanted != attempted.Value) Kick();
            });
        }

        sealed class StrongBox { public readonly string Value; public StrongBox(string v) { Value = v; } }
        StrongBox attempted; // the last wish tried (sent or not: a Discord that isn't running isn't asked again until the next wish)

        void Send(string activity)
        {
            try
            {
                if (pipe == null || !pipe.IsConnected) Connect();
                if (pipe == null) return;
                string args = "{\"pid\":" + Process.GetCurrentProcess().Id + (activity != null ? ",\"activity\":" + activity : "") + "}";
                Write(1, "{\"cmd\":\"SET_ACTIVITY\",\"args\":" + args + ",\"nonce\":\"" + Guid.NewGuid().ToString("N") + "\"}");
                Read();

            }
            catch { Drop(); }
        }

        void Connect()
        {
            Drop();
            for (int i = 0; i < 10; i++)
            {
                var p = new NamedPipeClientStream(".", "discord-ipc-" + i, PipeDirection.InOut, PipeOptions.Asynchronous);
                try
                {
                    p.Connect(150);
                    pipe = p;
                    Write(0, "{\"v\":1,\"client_id\":" + Json(appId.Trim()) + "}");
                    Read(); // READY, or an error and the pipe closes
                    return;
                }
                catch { try { p.Dispose(); } catch { } pipe = null; }
            }
        }

        void Write(int op, string json)
        {
            byte[] body = Encoding.UTF8.GetBytes(json);
            var frame = new byte[8 + body.Length];
            BitConverter.GetBytes(op).CopyTo(frame, 0);
            BitConverter.GetBytes(body.Length).CopyTo(frame, 4);
            body.CopyTo(frame, 8);
            pipe.Write(frame, 0, frame.Length);
            pipe.Flush();
        }

        /// <summary>Reads one reply frame (2 s at most); a close frame ends the connection.</summary>
        void Read()
        {
            var head = new byte[8];
            ReadExactly(head);
            int op = BitConverter.ToInt32(head, 0), len = BitConverter.ToInt32(head, 4);
            if (len < 0 || len > 1 << 20) throw new IOException("bad frame");
            ReadExactly(new byte[len]);
            if (op == 2) throw new IOException("closed by Discord");
        }

        void ReadExactly(byte[] buf)
        {
            int got = 0;
            while (got < buf.Length)
            {
                var t = pipe.ReadAsync(buf, got, buf.Length - got);
                if (!t.Wait(2000) || t.Result <= 0) throw new IOException("no reply");
                got += t.Result;
            }
        }

        void Drop()
        {
            try { pipe?.Dispose(); } catch { }
            pipe = null;
        }

        static string Json(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': break;
                    case '\t': sb.Append("\\t"); break;
                    default: if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4")); else sb.Append(c); break;
                }
            }
            return sb.Append('"').ToString();
        }

        public void Dispose()
        {
            // the presence goes away with the pipe; clearing first makes it go at once
            lock (io) { try { if (pipe != null && pipe.IsConnected) Send(null); } catch { } Drop(); }
        }
    }
}
