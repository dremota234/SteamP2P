using System.Runtime.InteropServices;

namespace Test2.SteamScout.Core.DLL
{
    [StructLayout(LayoutKind.Sequential)]
    public struct WinDivertAddress
    {
        public long Timestamp;

        public ulong Bitfields;

        public uint IfIdx;
        public uint SubIfIdx;

        public byte Layer
        {
            get => (byte)(Bitfields & 0xFF);
            set => Bitfields = (Bitfields & ~0xFFUL) | value;
        }

        public byte Event
        {
            get => (byte)((Bitfields >> 8) & 0xFF);
            set => Bitfields = (Bitfields & ~(0xFFUL << 8)) | ((ulong)value << 8);
        }

        public bool Sniffed
        {
            get => ((Bitfields >> 16) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 16)) : (Bitfields & ~(1UL << 16));
        }

        public bool Outbound
        {
            get => ((Bitfields >> 17) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 17)) : (Bitfields & ~(1UL << 17));
        }

        public bool Loopback
        {
            get => ((Bitfields >> 18) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 18)) : (Bitfields & ~(1UL << 18));
        }

        public bool Impostor
        {
            get => ((Bitfields >> 19) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 19)) : (Bitfields & ~(1UL << 19));
        }

        public bool IPv6
        {
            get => ((Bitfields >> 20) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 20)) : (Bitfields & ~(1UL << 20));
        }

        public bool IPChecksumValid
        {
            get => ((Bitfields >> 21) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 21)) : (Bitfields & ~(1UL << 21));
        }

        public bool TCPChecksumValid
        {
            get => ((Bitfields >> 22) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 22)) : (Bitfields & ~(1UL << 22));
        }

        public bool UDPChecksumValid
        {
            get => ((Bitfields >> 23) & 1) != 0;
            set => Bitfields = value ? (Bitfields | (1UL << 23)) : (Bitfields & ~(1UL << 23));
        }

        public WinDivertAddress()
        {
            Timestamp = 0;
            Bitfields = 0;
            IfIdx = 0;
            SubIfIdx = 0;
        }
    }
}