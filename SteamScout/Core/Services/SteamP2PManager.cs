using System.Collections.Concurrent;
using System.Text;
using Steamworks;
using Test2.SteamScout.Core.Interfaces;

namespace Test2.SteamScout.Core.Services
{
    public class SteamP2PManager : ISteamP2PManager
    {
        private const byte MSG_CONNECT_REQUEST = 1;
        private const byte MSG_CONNECT_ACK = 2;

        private const int MAX_PACKET_SIZE = 32 * 1024;
        private const int FRIENDS_CHECK_INTERVAL_MS = 5000;
        private const int NETWORK_LOOP_INTERVAL_MS = 16;

        public event Action<FriendInfo>? OnFriendConnected;
        public event Action<FriendInfo>? OnFriendDisconnected;
        public event Action<P2PMessage>? OnMessageReceived;

        public ulong LocalSteamId => SteamUser.GetSteamID().m_SteamID;
        public string LocalPlayerName => SteamFriends.GetPersonaName();

        private bool _initialized;
        private bool _running;
        private bool _disposed;

        private readonly ConcurrentDictionary<ulong, FriendInfo> _connectedFriends = new();
        private readonly ConcurrentDictionary<ulong, DateTime> _pendingConnections = new();

        private Callback<P2PSessionRequest_t> _sessionRequestCallback;
        private Callback<P2PSessionConnectFail_t> _sessionFailCallback;

        private Thread _networkThread;
        private Thread _friendsThread;

        public bool Initialize()
        {
            if (_disposed) throw new ObjectDisposedException(nameof(SteamP2PManager));

            try
            {
                if (!SteamAPI.Init())
                {
                    Console.WriteLine("[SteamP2P] Ошибка: Не удалось инициализировать Steam API");
                    return false;
                }

                _sessionRequestCallback = Callback<P2PSessionRequest_t>.Create(OnP2PSessionRequest);
                _sessionFailCallback = Callback<P2PSessionConnectFail_t>.Create(OnP2PSessionConnectFail);

                _initialized = true;
                Console.WriteLine("[SteamP2P] Инициализация успешна");
                return true;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[SteamP2P] Исключение при инициализации: {ex.Message}");
                return false;
            }
        }

        public void Start()
        {
            if (!_initialized) throw new InvalidOperationException("Сначала вызовите Initialize()");
            if (_running) return;

            _running = true;

            _networkThread = new Thread(NetworkLoop) { IsBackground = true, Name = "SteamP2P Network" };
            _networkThread.Start();

            _friendsThread = new Thread(FriendsMonitorLoop) { IsBackground = true, Name = "SteamP2P Friends Monitor" };
            _friendsThread.Start();

            Console.WriteLine("[SteamP2P] Запущен");
        }

        public void Stop()
        {
            if (!_running) return;

            _running = false;

            _networkThread?.Join(1000);
            _friendsThread?.Join(1000);

            CloseAllSessions();
            Console.WriteLine("[SteamP2P] Остановлен");
        }

        private void FriendsMonitorLoop()
        {
            while (_running)
            {
                try
                {
                    TryConnectToInGameFriends();
                    Thread.Sleep(FRIENDS_CHECK_INTERVAL_MS);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SteamP2P] Ошибка в мониторинге друзей: {ex.Message}");
                    Thread.Sleep(5000);
                }
            }
        }

        private void TryConnectToInGameFriends()
        {
            uint currentAppId = (uint)SteamUtils.GetAppID();
            if (currentAppId == 0) return;

            int friendCount = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < friendCount; i++)
            {
                CSteamID friendId = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                ulong steamId64 = friendId.m_SteamID;

                if (_connectedFriends.ContainsKey(steamId64))
                    continue;

                if (_pendingConnections.TryGetValue(steamId64, out DateTime lastAttempt) &&
                    (DateTime.Now - lastAttempt).TotalSeconds < 10)
                    continue;

                if (SteamFriends.GetFriendGamePlayed(friendId, out FriendGameInfo_t gameInfo) &&
                    gameInfo.m_gameID.m_GameID == currentAppId)
                {
                    InitiateConnection(friendId);
                    _pendingConnections[steamId64] = DateTime.Now;
                }
            }
        }

        private void InitiateConnection(CSteamID friendId)
        {
            bool sent = SteamNetworking.SendP2PPacket(
                friendId,
                new byte[] { MSG_CONNECT_REQUEST },
                1,
                EP2PSend.k_EP2PSendReliable,
                0);

            if (sent)
            {
                string name = SteamFriends.GetFriendPersonaName(friendId);
                Console.WriteLine($"[SteamP2P] Отправлен запрос подключения → {name} ({friendId.m_SteamID})");
            }
        }

        private void OnP2PSessionRequest(P2PSessionRequest_t request)
        {
            CSteamID remoteId = request.m_steamIDRemote;
            ulong steamId64 = remoteId.m_SteamID;

            if (SteamNetworking.AcceptP2PSessionWithUser(remoteId))
            {
                FriendInfo? info = CreateFriendInfo(remoteId);
                if (info != null)
                {
                    _connectedFriends[steamId64] = info;
                    OnFriendConnected?.Invoke(info);
                    Console.WriteLine($"[SteamP2P] Принято подключение от ← {info.Name} ({steamId64})");
                }
            }
        }

        private void OnP2PSessionConnectFail(P2PSessionConnectFail_t fail)
        {
            ulong steamId64 = fail.m_steamIDRemote.m_SteamID;

            if (_connectedFriends.TryRemove(steamId64, out FriendInfo? info))
            {
                OnFriendDisconnected?.Invoke(info);
                Console.WriteLine($"[SteamP2P] Соединение разорвано: {info.Name} ({steamId64})");
            }

            _pendingConnections.TryRemove(steamId64, out _);
        }

        private void NetworkLoop()
        {
            while (_running)
            {
                try
                {
                    ProcessIncomingPackets();
                    SteamAPI.RunCallbacks();
                    Thread.Sleep(NETWORK_LOOP_INTERVAL_MS);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[SteamP2P] Ошибка в сетевом цикле: {ex.Message}");
                    Thread.Sleep(1000);
                }
            }
        }

        private void ProcessIncomingPackets()
        {
            while (SteamNetworking.IsP2PPacketAvailable(out uint packetSize, 0))
            {
                if (packetSize == 0 || packetSize > MAX_PACKET_SIZE)
                {
                    SteamNetworking.ReadP2PPacket(new byte[1], 1, out _, out _, 0);
                    continue;
                }

                byte[] buffer = new byte[packetSize];
                if (!SteamNetworking.ReadP2PPacket(buffer, packetSize, out uint read, out CSteamID remoteId, 0))
                    continue;

                if (read == 0) continue;

                ulong senderId = remoteId.m_SteamID;

                if (read == 1)
                {
                    byte code = buffer[0];

                    if (code == MSG_CONNECT_REQUEST)
                    {
                        SendHandshakeAck(remoteId);
                        continue;
                    }

                    if (code == MSG_CONNECT_ACK)
                    {
                        if (!_connectedFriends.ContainsKey(senderId))
                        {
                            FriendInfo? info = CreateFriendInfo(remoteId);
                            if (info != null)
                            {
                                _connectedFriends[senderId] = info;
                                OnFriendConnected?.Invoke(info);
                                Console.WriteLine($"[SteamP2P] Подключение подтверждено ↔ {info.Name} ({senderId})");
                            }
                        }
                        _pendingConnections.TryRemove(senderId, out _);
                        continue;
                    }
                }

                var message = new P2PMessage
                {
                    SenderId = senderId,
                    Data = buffer.AsSpan(0, (int)read).ToArray(),
                    ReceivedTime = DateTime.Now
                };

                OnMessageReceived?.Invoke(message);
            }
        }

        private void SendHandshakeAck(CSteamID target)
        {
            SteamNetworking.SendP2PPacket(
                target,
                new byte[] { MSG_CONNECT_ACK },
                1,
                EP2PSend.k_EP2PSendReliable,
                0);
        }

        private FriendInfo? CreateFriendInfo(CSteamID steamId)
        {
            try
            {
                return new FriendInfo
                {
                    SteamId = steamId.m_SteamID,
                    Name = SteamFriends.GetFriendPersonaName(steamId),
                    IsOnline = SteamFriends.GetFriendPersonaState(steamId) != EPersonaState.k_EPersonaStateOffline
                };
            }
            catch
            {
                return null;
            }
        }

        private void CloseAllSessions()
        {
            foreach (ulong steamId in _connectedFriends.Keys)
            {
                try
                {
                    SteamNetworking.CloseP2PSessionWithUser(new CSteamID(steamId));
                }
                catch { }
            }
            _connectedFriends.Clear();
            _pendingConnections.Clear();
        }

        // === Публичные методы отправки ===

        public bool Send(ulong steamId, byte[] data)
            => SendInternal(steamId, data, EP2PSend.k_EP2PSendReliable);

        public bool Send(ulong steamId, string message)
            => Send(steamId, Encoding.UTF8.GetBytes(message));

        public bool SendToAll(byte[] data)
        {
            bool success = true;
            foreach (ulong id in _connectedFriends.Keys)
            {
                if (!SendInternal(id, data, EP2PSend.k_EP2PSendReliable))
                    success = false;
            }
            return success;
        }

        public bool SendToAll(string message)
            => SendToAll(Encoding.UTF8.GetBytes(message));

        private bool SendInternal(ulong steamId, byte[] data, EP2PSend sendType)
        {
            if (!_initialized || !_running || data == null || data.Length == 0)
                return false;

            if (data.Length > MAX_PACKET_SIZE)
            {
                Console.WriteLine($"[SteamP2P] Пакет слишком большой: {data.Length} байт (макс {MAX_PACKET_SIZE})");
                return false;
            }

            bool sent = SteamNetworking.SendP2PPacket(
                new CSteamID(steamId),
                data,
                (uint)data.Length,
                sendType,
                0);

            if (!sent)
                Console.WriteLine($"[SteamP2P] Не удалось отправить пакет → {steamId}");

            return sent;
        }

        // Метод для проверки состояния соединения
        public bool IsConnectedTo(ulong steamId)
        {
            return _connectedFriends.ContainsKey(steamId);
        }

        public List<FriendInfo> GetConnectedFriends()
            => _connectedFriends.Values.ToList();

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Stop();

            _sessionRequestCallback?.Unregister();
            _sessionFailCallback?.Unregister();

            if (_initialized)
                SteamAPI.Shutdown();
        }
    }

    // === Вспомогательные классы ===

    public class FriendInfo
    {
        public ulong SteamId { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsOnline { get; set; }
    }

    public class P2PMessage
    {
        public ulong SenderId { get; set; }
        public byte[] Data { get; set; } = Array.Empty<byte>();
        public DateTime ReceivedTime { get; set; }

        public string GetString() => Encoding.UTF8.GetString(Data);
    }
}