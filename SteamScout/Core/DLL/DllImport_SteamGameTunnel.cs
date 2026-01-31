using System;
using System.Runtime.InteropServices;

namespace Test2.SteamScout.Core.DLL
{
    public static class DllImport_SteamGameTunnel
    {
        private const string DllName = "WinDivert.dll";

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern IntPtr WinDivertOpen(
            [MarshalAs(UnmanagedType.LPStr)] string filter,
            uint layer,
            short priority,
            ulong flags);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern bool WinDivertRecv(
            IntPtr handle,
            byte[] pPacket,
            uint packetLen,
            out uint pRecvLen,
            out WinDivertAddress pAddr);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern bool WinDivertSend(
            IntPtr handle,
            byte[] pPacket,
            uint packetLen,
            out uint pSendLen,
            ref WinDivertAddress pAddr);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern bool WinDivertClose(IntPtr handle);

        [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, SetLastError = true)]
        public static extern uint WinDivertHelperCalcChecksums(
            byte[] pPacket,
            uint packetLen,
            ref WinDivertAddress pAddr,
            ulong flags);

        // для отладки - получение последней ошибки
        [DllImport("kernel32.dll")]
        public static extern uint GetLastError();
    }
}