using System;
using System.Collections.Concurrent;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading;
using UnityEngine;

public struct DiscordJoinRequest
{
    public string UserId;
    public string Username;
    public string GlobalName;
    public string Discriminator;
    public string Avatar;

    public string DisplayName
    {
        get
        {
            if (!string.IsNullOrEmpty(GlobalName))
                return GlobalName;
            if (!string.IsNullOrEmpty(Username))
                return Username;
            return UserId ?? "Unknown";
        }
    }
}

public class LaymsDiscordRPC : MonoBehaviour
{
    [Header("Discord Application")]
    public string applicationId = "YOUR_APP_ID_HERE";

    [Header("Default Rich Presence Assets")]
    public string defaultLargeImageKey = "";
    public string defaultLargeImageText = "";
    public string defaultSmallImageKey = "";
    public string defaultSmallImageText = "";

    private const float ReconnectIntervalSeconds = 10f;

    public bool Connected { get; private set; }
    public static LaymsDiscordRPC current { get; private set; }

    public string LocalDiscordUserId { get; private set; }
    public string LocalDiscordUsername { get; private set; }
    public string LocalDiscordGlobalName { get; private set; }
    public string LocalDiscordDisplayName => !string.IsNullOrEmpty(LocalDiscordGlobalName)
        ? LocalDiscordGlobalName
        : (!string.IsNullOrEmpty(LocalDiscordUsername) ? LocalDiscordUsername : "");
    public bool HasLocalDiscordName => !string.IsNullOrEmpty(LocalDiscordDisplayName);

    public long LastSentTimestamp { get; private set; }
    public string LastSentDetails { get; private set; }
    public string LastSentState { get; private set; }
    public string LastSentPartyId { get; private set; }
    public int LastSentPartySize { get; private set; }
    public int LastSentPartyMax { get; private set; }
    public string LastSentJoinSecret { get; private set; }
    public string LastOutgoingCommand { get; private set; }

    public event Action OnConnected;
    public event Action OnDisconnected;
    public event Action<string> OnActivityJoin;
    public event Action<DiscordJoinRequest> OnActivityJoinRequest;

    private readonly ConcurrentQueue<(int opcode, string json)> _outgoingQueue = new ConcurrentQueue<(int, string)>();
    private readonly ConcurrentQueue<Action> _mainThreadQueue = new ConcurrentQueue<Action>();
    private readonly AutoResetEvent _writeSignal = new AutoResetEvent(false);

    private NamedPipeClientStream _pipe;
    private Thread _ioThread;
    private Thread _writeThread;
    private volatile bool _shuttingDown;
    private volatile bool _pipeConnected;

    [Serializable]
    private class IpcEnvelope
    {
        public string cmd;
        public string evt;
        public IpcData data;
    }

    [Serializable]
    private class IpcData
    {
        public string secret;
        public IpcUser user;
    }

    [Serializable]
    private class IpcUser
    {
        public string id;
        public string username;
        public string global_name;
        public string discriminator;
        public string avatar;
    }

    private void Awake()
    {
        if (current != null && current != this)
        {
            Destroy(gameObject);
            return;
        }
        current = this;
        DontDestroyOnLoad(gameObject);
        StartIpcWorker();
    }

    private void Update()
    {
        while (_mainThreadQueue.TryDequeue(out Action action))
        {
            try
            {
                action?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RPC] Main-thread callback error: {ex.Message}");
            }
        }
    }

    private void StartIpcWorker()
    {
#if UNITY_GAMECORE || UNITY_GAMECORE_XBOXONE || UNITY_GAMECORE_SCARLETT || UNITY_PS4 || UNITY_PS5 || UNITY_SWITCH
        Debug.Log("[RPC] Discord RPC via named pipes is disabled on console platforms.");
        return;
#else
        if (_ioThread != null && _ioThread.IsAlive)
            return;

        _shuttingDown = false;
        _ioThread = new Thread(IpcConnectionLoop)
        {
            Name = "LaymsDiscordRPC_IO",
            IsBackground = true
        };
        _ioThread.Start();
#endif
    }

    private void IpcConnectionLoop()
    {
        bool loggedMissing = false;

        while (!_shuttingDown)
        {
            if (TryConnectPipe(out int pipeIndex))
            {
                loggedMissing = false;
                Connected = true;
                _pipeConnected = true;
                Debug.Log($"[RPC] Connected on discord-ipc-{pipeIndex}");

                EnqueueSubscribe("ACTIVITY_JOIN");
                EnqueueSubscribe("ACTIVITY_JOIN_REQUEST");

                _mainThreadQueue.Enqueue(() => OnConnected?.Invoke());

                _writeThread = new Thread(WriteLoop)
                {
                    Name = "LaymsDiscordRPC_Write",
                    IsBackground = true
                };
                _writeThread.Start();

                ReadLoop();

                _pipeConnected = false;
                Connected = false;
                _writeSignal.Set();
                try { _writeThread?.Join(500); } catch { }
                _writeThread = null;

                DisposePipe();
                DrainOutgoingQueue();

                if (!_shuttingDown)
                    _mainThreadQueue.Enqueue(() => OnDisconnected?.Invoke());
            }
            else if (!loggedMissing)
            {
                loggedMissing = true;
                Debug.LogWarning("[RPC] Could not connect to Discord. Is Discord running?");
            }

            if (_shuttingDown)
                break;

            int waitMs = (int)(ReconnectIntervalSeconds * 1000f);
            for (int elapsed = 0; elapsed < waitMs && !_shuttingDown; elapsed += 250)
                Thread.Sleep(250);
        }
    }

    private bool TryConnectPipe(out int connectedIndex)
    {
        connectedIndex = -1;
        if (string.IsNullOrWhiteSpace(applicationId) || applicationId == "YOUR_APP_ID_HERE")
            return false;

        for (int i = 0; i < 10 && !_shuttingDown; i++)
        {
            NamedPipeClientStream candidate = null;
            try
            {
                candidate = new NamedPipeClientStream(
                    ".",
                    $"discord-ipc-{i}",
                    PipeDirection.InOut,
                    PipeOptions.Asynchronous
                );
                candidate.Connect(200);

                WriteFrameSync(candidate, 0, $"{{\"v\":1,\"client_id\":\"{EscapeJson(applicationId)}\"}}");
                if (!ReadFrameSync(candidate, out _, out string readyJson))
                {
                    candidate.Dispose();
                    continue;
                }

                ParseReadyUser(readyJson);
                _pipe = candidate;
                connectedIndex = i;
                return true;
            }
            catch
            {
                candidate?.Dispose();
            }
        }
        return false;
    }

    private void WriteLoop()
    {
        while (!_shuttingDown && _pipeConnected)
        {
            while (_outgoingQueue.TryDequeue(out var item))
            {
                if (_shuttingDown || !_pipeConnected || _pipe == null)
                    break;

                try
                {
                    WriteFrameSync(_pipe, item.opcode, item.json);
                }
                catch (Exception e)
                {
                    if (!_shuttingDown)
                        Debug.LogWarning($"[RPC] Failed to write frame: {e.Message}");
                    _pipeConnected = false;
                    break;
                }
            }

            if (_shuttingDown || !_pipeConnected)
                break;

            _writeSignal.WaitOne(250);
        }
    }

    private void ReadLoop()
    {
        while (!_shuttingDown && _pipeConnected && _pipe != null && _pipe.IsConnected)
        {
            try
            {
                if (!ReadFrameSync(_pipe, out int opcode, out string body))
                    break;

                if (opcode == 2) // CLOSE
                    break;

                if (opcode == 3) // PING -> PONG
                {
                    _outgoingQueue.Enqueue((4, body ?? "{}"));
                    _writeSignal.Set();
                    continue;
                }

                if (opcode == 1 && !string.IsNullOrEmpty(body))
                    HandleIncomingJson(body);
            }
            catch (Exception e)
            {
                if (!_shuttingDown)
                    Debug.LogWarning($"[RPC] Pipe read ended: {e.Message}");
                break;
            }
        }
    }

    private void ParseReadyUser(string readyJson)
    {
        if (string.IsNullOrEmpty(readyJson))
            return;

        try
        {
            IpcEnvelope env = JsonUtility.FromJson<IpcEnvelope>(readyJson);
            IpcUser u = env?.data?.user;
            if (u != null)
            {
                LocalDiscordUserId = u.id;
                LocalDiscordUsername = u.username;
                LocalDiscordGlobalName = u.global_name;
            }
        }
        catch { }
    }

    private void HandleIncomingJson(string json)
    {
        IpcEnvelope env;
        try
        {
            env = JsonUtility.FromJson<IpcEnvelope>(json);
        }
        catch
        {
            return;
        }

        if (env == null || !string.Equals(env.cmd, "DISPATCH", StringComparison.Ordinal))
            return;

        if (string.Equals(env.evt, "ACTIVITY_JOIN", StringComparison.Ordinal))
        {
            string secret = env.data != null ? env.data.secret : null;
            if (!string.IsNullOrEmpty(secret))
                _mainThreadQueue.Enqueue(() => OnActivityJoin?.Invoke(secret));
        }
        else if (string.Equals(env.evt, "ACTIVITY_JOIN_REQUEST", StringComparison.Ordinal))
        {
            IpcUser u = env.data != null ? env.data.user : null;
            if (u != null && !string.IsNullOrEmpty(u.id))
            {
                var req = new DiscordJoinRequest
                {
                    UserId = u.id,
                    Username = u.username,
                    GlobalName = u.global_name,
                    Discriminator = u.discriminator,
                    Avatar = u.avatar
                };
                _mainThreadQueue.Enqueue(() => OnActivityJoinRequest?.Invoke(req));
            }
        }
    }

    public void SimulateIncomingDispatchForTest(string dispatchJson)
    {
        if (string.IsNullOrWhiteSpace(dispatchJson))
            return;
        HandleIncomingJson(dispatchJson);
        Update();
    }

    private void EnqueueSubscribe(string evtName)
    {
        string nonce = Guid.NewGuid().ToString();
        string payload = $"{{\"cmd\":\"SUBSCRIBE\",\"evt\":\"{EscapeJson(evtName)}\",\"nonce\":\"{nonce}\"}}";
        _outgoingQueue.Enqueue((1, payload));
        _writeSignal.Set();
    }

    public void SetPresence(
        string state,
        string details,
        string largeImageKey = "",
        string largeImageText = "",
        string smallImageKey = "",
        string smallImageText = "",
        int partySize = 0,
        int partyMax = 0,
        string partyId = "",
        string joinSecret = "",
        long startTimestamp = 0,
        bool instance = true
    )
    {
        string resolvedLargeKey = !string.IsNullOrEmpty(largeImageKey) ? largeImageKey : defaultLargeImageKey;
        string resolvedLargeText = !string.IsNullOrEmpty(largeImageText) ? largeImageText : defaultLargeImageText;
        string resolvedSmallKey = !string.IsNullOrEmpty(smallImageKey) ? smallImageKey : defaultSmallImageKey;
        string resolvedSmallText = !string.IsNullOrEmpty(smallImageText) ? smallImageText : defaultSmallImageText;

        LastSentState = state ?? "";
        LastSentDetails = details ?? "";
        LastSentPartyId = partyId ?? "";
        LastSentPartySize = partySize;
        LastSentPartyMax = partyMax;
        LastSentJoinSecret = joinSecret ?? "";
        if (startTimestamp > 0)
            LastSentTimestamp = startTimestamp;
        LastOutgoingCommand = "SET_ACTIVITY";

        if (!Connected)
            return;

        var activityFields = new StringBuilder();
        activityFields.Append($"\"state\":\"{EscapeJson(state)}\"");
        activityFields.Append($",\"details\":\"{EscapeJson(details)}\"");

        if (!string.IsNullOrEmpty(resolvedLargeKey) || !string.IsNullOrEmpty(resolvedSmallKey))
        {
            activityFields.Append(",\"assets\":{");
            bool firstAsset = true;
            if (!string.IsNullOrEmpty(resolvedLargeKey))
            {
                activityFields.Append($"\"large_image\":\"{EscapeJson(resolvedLargeKey)}\"");
                if (!string.IsNullOrEmpty(resolvedLargeText))
                    activityFields.Append($",\"large_text\":\"{EscapeJson(resolvedLargeText)}\"");
                firstAsset = false;
            }
            if (!string.IsNullOrEmpty(resolvedSmallKey))
            {
                if (!firstAsset)
                    activityFields.Append(',');
                activityFields.Append($"\"small_image\":\"{EscapeJson(resolvedSmallKey)}\"");
                if (!string.IsNullOrEmpty(resolvedSmallText))
                    activityFields.Append($",\"small_text\":\"{EscapeJson(resolvedSmallText)}\"");
            }
            activityFields.Append('}');
        }

        if (partyMax > 0 && !string.IsNullOrEmpty(partyId))
        {
            activityFields.Append($",\"party\":{{\"id\":\"{EscapeJson(partyId)}\",\"size\":[{partySize},{partyMax}]}}");
        }

        if (!string.IsNullOrEmpty(joinSecret))
        {
            activityFields.Append($",\"secrets\":{{\"join\":\"{EscapeJson(joinSecret)}\"}}");
        }

        if (partyMax > 0 || !string.IsNullOrEmpty(joinSecret))
        {
            activityFields.Append($",\"instance\":{(instance ? "true" : "false")}");
        }

        if (startTimestamp > 0)
        {
            activityFields.Append($",\"timestamps\":{{\"start\":{startTimestamp}}}");
        }

        string nonce = Guid.NewGuid().ToString();
        int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
        string payload =
            $"{{\"cmd\":\"SET_ACTIVITY\",\"args\":{{\"pid\":{pid},\"activity\":{{{activityFields}}}}},\"nonce\":\"{nonce}\"}}";

        _outgoingQueue.Enqueue((1, payload));
        _writeSignal.Set();
    }

    public void SendActivityJoinInvite(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return;

        LastOutgoingCommand = $"SEND_ACTIVITY_JOIN_INVITE:{userId}";
        if (!Connected)
            return;

        string nonce = Guid.NewGuid().ToString();
        string payload =
            $"{{\"cmd\":\"SEND_ACTIVITY_JOIN_INVITE\",\"args\":{{\"user_id\":\"{EscapeJson(userId)}\"}},\"nonce\":\"{nonce}\"}}";
        _outgoingQueue.Enqueue((1, payload));
        _writeSignal.Set();
    }

    public void CloseActivityRequest(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return;

        LastOutgoingCommand = $"CLOSE_ACTIVITY_REQUEST:{userId}";
        if (!Connected)
            return;

        string nonce = Guid.NewGuid().ToString();
        string payload =
            $"{{\"cmd\":\"CLOSE_ACTIVITY_REQUEST\",\"args\":{{\"user_id\":\"{EscapeJson(userId)}\"}},\"nonce\":\"{nonce}\"}}";
        _outgoingQueue.Enqueue((1, payload));
        _writeSignal.Set();
    }

    public void ClearPresence()
    {
        LastOutgoingCommand = "CLEAR_ACTIVITY";
        if (!Connected)
            return;

        string nonce = Guid.NewGuid().ToString();
        int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
        string payload =
            $"{{\"cmd\":\"SET_ACTIVITY\",\"args\":{{\"pid\":{pid},\"activity\":null}},\"nonce\":\"{nonce}\"}}";

        _outgoingQueue.Enqueue((1, payload));
        _writeSignal.Set();
    }

    private static void WriteFrameSync(Stream stream, int opcode, string json)
    {
        byte[] data = Encoding.UTF8.GetBytes(json);
        byte[] buf = new byte[8 + data.Length];
        BitConverter.GetBytes(opcode).CopyTo(buf, 0);
        BitConverter.GetBytes(data.Length).CopyTo(buf, 4);
        data.CopyTo(buf, 8);
        stream.Write(buf, 0, buf.Length);
        stream.Flush();
    }

    private static bool ReadFrameSync(Stream stream, out int opcode, out string body)
    {
        opcode = 0;
        body = "";

        byte[] header = new byte[8];
        if (!ReadExact(stream, header, 8))
            return false;

        opcode = BitConverter.ToInt32(header, 0);
        int length = BitConverter.ToInt32(header, 4);
        if (length < 0 || length > 1024 * 1024)
            return false;
        if (length == 0)
            return true;

        byte[] payload = new byte[length];
        if (!ReadExact(stream, payload, length))
            return false;

        body = Encoding.UTF8.GetString(payload);
        return true;
    }

    private static bool ReadExact(Stream stream, byte[] buffer, int count)
    {
        int offset = 0;
        while (offset < count)
        {
            int read = stream.Read(buffer, offset, count - offset);
            if (read <= 0)
                return false;
            offset += read;
        }
        return true;
    }

    private static string EscapeJson(string s)
    {
        if (string.IsNullOrEmpty(s))
            return "";
        return s
            .Replace("\\", "\\\\")
            .Replace("\"", "\\\"")
            .Replace("\n", "\\n")
            .Replace("\r", "\\r")
            .Replace("\t", "\\t");
    }

    private void DrainOutgoingQueue()
    {
        while (_outgoingQueue.TryDequeue(out _)) { }
    }

    private void DisposePipe()
    {
        try { _pipe?.Dispose(); } catch { }
        _pipe = null;
    }

    private void ShutdownIpc()
    {
        if (_shuttingDown)
            return;

        if (Connected && _pipe != null && _pipe.IsConnected)
        {
            try
            {
                string nonce = Guid.NewGuid().ToString();
                int pid = System.Diagnostics.Process.GetCurrentProcess().Id;
                WriteFrameSync(_pipe, 1, $"{{\"cmd\":\"SET_ACTIVITY\",\"args\":{{\"pid\":{pid},\"activity\":null}},\"nonce\":\"{nonce}\"}}");
            }
            catch { }
        }

        _shuttingDown = true;
        _pipeConnected = false;
        Connected = false;
        _writeSignal.Set();
        DisposePipe();
        try { _writeThread?.Join(300); } catch { }
        try { _ioThread?.Join(500); } catch { }
        DrainOutgoingQueue();
    }

    private void OnApplicationQuit()
    {
        ShutdownIpc();
    }

    private void OnDestroy()
    {
        if (current == this)
            current = null;
        ShutdownIpc();
        _writeSignal?.Dispose();
    }
}
