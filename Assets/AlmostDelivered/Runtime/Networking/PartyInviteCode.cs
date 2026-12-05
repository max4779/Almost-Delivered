using System;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;

namespace AlmostDelivered.Networking
{
    /// <summary>Replace this provider when a relay or Steam resolves room codes to connections.</summary>
    public interface IRoomCodeProvider
    {
        string CreateHostCode(ushort port);
        bool TryResolve(string code, out string address, out ushort port);
    }

    public static class PartyInviteCode
    {
        public static IRoomCodeProvider Provider { get; set; } = new DirectIpRoomCodeProvider();

        public static string CreateHostCode(ushort port) => Provider.CreateHostCode(port);

        public static bool TryResolve(string code, out string address, out ushort port) =>
            Provider.TryResolve(code, out address, out port);
    }

    /// <summary>A compact, typo-checked LAN endpoint. The code is an address, not a secret key.</summary>
    public sealed class DirectIpRoomCodeProvider : IRoomCodeProvider
    {
        private const string Alphabet = "0123456789ABCDEFGHJKMNPQRSTVWXYZ";

        public string CreateHostCode(ushort port) => Encode(FindHostAddress(), port);

        public bool TryResolve(string code, out string address, out ushort port) =>
            TryDecode(code, out address, out port);

        public static string Encode(string address, ushort port)
        {
            if (port == 0 || !IPAddress.TryParse(address, out var parsed) ||
                parsed.AddressFamily != AddressFamily.InterNetwork)
                throw new ArgumentException("An IPv4 address and nonzero port are required.");
            var bytes = parsed.GetAddressBytes();
            ulong value = 0;
            foreach (var part in bytes) value = (value << 8) | part;
            value = (value << 16) | port;
            value = (value << 8) | Checksum(bytes, port);
            var characters = new char[12];
            for (var i = characters.Length - 1; i >= 0; i--)
            {
                characters[i] = Alphabet[(int)(value & 31)];
                value >>= 5;
            }
            return "AD-" + new string(characters, 0, 4) + "-" +
                new string(characters, 4, 4) + "-" + new string(characters, 8, 4);
        }

        public static bool TryDecode(string code, out string address, out ushort port)
        {
            address = null;
            port = 0;
            if (string.IsNullOrWhiteSpace(code)) return false;
            var compact = new StringBuilder(code.Length);
            foreach (var character in code.ToUpperInvariant())
                if (character != '-' && !char.IsWhiteSpace(character)) compact.Append(character);
            if (compact.Length != 14 || compact[0] != 'A' || compact[1] != 'D') return false;
            ulong value = 0;
            for (var i = 2; i < compact.Length; i++)
            {
                var character = compact[i] == 'O' ? '0' :
                    compact[i] == 'I' || compact[i] == 'L' ? '1' : compact[i];
                var digit = Alphabet.IndexOf(character);
                if (digit < 0) return false;
                value = (value << 5) | (uint)digit;
            }
            if ((value >> 56) != 0) return false;
            var candidatePort = (ushort)((value >> 8) & 0xFFFF);
            if (candidatePort == 0) return false;
            var ip = (uint)(value >> 24);
            var bytes = new[] { (byte)(ip >> 24), (byte)(ip >> 16), (byte)(ip >> 8), (byte)ip };
            if ((byte)value != Checksum(bytes, candidatePort)) return false;
            address = new IPAddress(bytes).ToString();
            port = candidatePort;
            return true;
        }

        private static byte Checksum(byte[] address, ushort port)
        {
            var value = 0xA7;
            foreach (var part in address) value = (value * 31) ^ part;
            value = (value * 31) ^ (port >> 8);
            value = (value * 31) ^ (port & 0xFF);
            return (byte)value;
        }

        private static string FindHostAddress()
        {
            string fallback = null;
            foreach (var adapter in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (adapter.OperationalStatus != OperationalStatus.Up ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Loopback ||
                    adapter.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                foreach (var entry in adapter.GetIPProperties().UnicastAddresses)
                {
                    var ip = entry.Address;
                    if (ip.AddressFamily != AddressFamily.InterNetwork || IPAddress.IsLoopback(ip)) continue;
                    var bytes = ip.GetAddressBytes();
                    var privateAddress = bytes[0] == 10 || bytes[0] == 192 && bytes[1] == 168 ||
                        bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31;
                    if (privateAddress) return ip.ToString();
                    if (fallback == null) fallback = ip.ToString();
                }
            }
            return fallback ?? "127.0.0.1";
        }
    }
}
