using System;
using System.Collections.Generic;
using System.Text;
using Test2.SteamScout.Core.Services;

namespace Test2.SteamScout.Core.Interfaces
{
    public interface ISteamP2PManager : IDisposable
    {
        event Action<FriendInfo> OnFriendConnected;
        event Action<FriendInfo> OnFriendDisconnected;
        event Action<P2PMessage> OnMessageReceived;

        bool Initialize();
        void Start();
        void Stop();

        bool Send(ulong steamId, byte[] data);
        bool Send(ulong steamId, string message);
        bool SendToAll(byte[] data);
        bool SendToAll(string message);

        ulong LocalSteamId { get; }
        string LocalPlayerName { get; }
        List<FriendInfo> GetConnectedFriends();
    }
}
