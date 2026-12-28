using FluentAssertions;
using Moq;
using SlipeServer.Packets.Definitions.Join;
using SlipeServer.Packets.Definitions.Lua.ElementRpc.Element;
using SlipeServer.Packets.Enums;
using SlipeServer.Server.Bans;
using SlipeServer.Server.Elements;
using SlipeServer.Server.PacketHandling.Handlers.Connection;
using SlipeServer.Server.TestTools;
using System;
using System.Linq;
using System.Net;
using Xunit;

namespace SlipeServer.Server.Tests.Integration.PacketHandlers;

public class JoinDataPacketHandlerTests
{
    private const string ValidSerial = "7815696ECBF1C96E6894B779456D330E";

    private static Player SendJoinData(TestingServer server, string? serial, IBanRepository? banRepository = null)
    {
        var player = server.AddFakePlayer();
        server.NetWrapperMock
            .Setup(x => x.GetClientSerialExtraAndVersion(It.IsAny<ulong>()))
            .Returns(new Tuple<string, string, string>(serial!, "", "1.6.0-9.22279.0"));
        server.ResetPacketCountVerification();

        new JoinDataPacketHandler(server, banRepository ?? Mock.Of<IBanRepository>())
            .HandlePacket(player.Client, new PlayerJoinDataPacket());

        return player;
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("7815696ecbf1c96e6894b779456d330e")]
    [InlineData("7815696ECBF1C96E6894B779456D330")]
    [InlineData("7815696ECBF1C96E6894B779456D330G")]
    public void HandlePacket_InvalidSerial_DisconnectsWithSerialVerification(string? serial)
    {
        var server = new TestingServer(new Configuration { IsSerialVerificationEnabled = true });

        var player = SendJoinData(server, serial);

        var expectedData = new PlayerDisconnectPacket(PlayerDisconnectType.SERIAL_VERIFICATION).Write();
        var packet = server.GetSentPackets(player).Should().ContainSingle().Subject;
        packet.PacketId.Should().Be(PacketId.PACKET_ID_SERVER_DISCONNECTED);
        packet.Data.Should().Equal(expectedData);
    }

    [Fact]
    public void HandlePacket_ValidSerial_CompletesJoin()
    {
        var server = new TestingServer(new Configuration { IsSerialVerificationEnabled = true });

        var player = SendJoinData(server, ValidSerial);

        server.GetSentPackets(player).Select(x => x.PacketId)
            .Should().Equal(PacketId.PACKET_ID_SERVER_JOIN_COMPLETE);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-serial")]
    public void HandlePacket_InvalidSerialWithDefaultConfiguration_CompletesJoin(string? serial)
    {
        var server = new TestingServer();

        var player = SendJoinData(server, serial);

        server.GetSentPackets(player).Select(x => x.PacketId)
            .Should().Equal(PacketId.PACKET_ID_SERVER_JOIN_COMPLETE);
    }

    [Fact]
    public void HandlePacket_BannedPlayerWithVerificationDisabled_DisconnectsWithBan()
    {
        var server = new TestingServer(new Configuration { IsSerialVerificationEnabled = false });
        Ban? ban = null;
        var banRepository = new Mock<IBanRepository>();
        banRepository
            .Setup(x => x.IsIpOrSerialBanned(It.IsAny<string?>(), It.IsAny<IPAddress?>(), out ban))
            .Returns(true);

        var player = SendJoinData(server, "", banRepository.Object);

        var expectedData = new PlayerDisconnectPacket(PlayerDisconnectType.BANNED_IP, "Unknown").Write();
        server.GetSentPackets(player).Should().ContainSingle().Which.Data.Should().Equal(expectedData);
    }
}
