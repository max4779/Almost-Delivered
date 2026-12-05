using AlmostDelivered.Networking;
using NUnit.Framework;

namespace AlmostDelivered.Tests.EditMode
{
    public sealed class PartyInviteCodeTests
    {
        [Test]
        public void RoomCodeResolvesToTheOriginalEndpoint()
        {
            var code = DirectIpRoomCodeProvider.Encode("192.168.4.27", 27889);
            Assert.That(code.StartsWith("AD-"), Is.True);
            Assert.That(DirectIpRoomCodeProvider.TryDecode(code.ToLowerInvariant(),
                out var address, out var port), Is.True);
            Assert.That(address, Is.EqualTo("192.168.4.27"));
            Assert.That(port, Is.EqualTo(27889));
        }

        [Test]
        public void ChangedOrIncompleteCodeCannotConnectToTheWrongRoom()
        {
            var code = DirectIpRoomCodeProvider.Encode("10.0.0.8", 7777);
            var last = code[code.Length - 1];
            var corrupted = code.Substring(0, code.Length - 1) + (last == '0' ? '2' : '0');
            Assert.That(DirectIpRoomCodeProvider.TryDecode(corrupted, out _, out _), Is.False);
            Assert.That(DirectIpRoomCodeProvider.TryDecode("AD-123", out _, out _), Is.False);
        }
    }
}
