using System;
using System.Net;
using Xunit;

namespace Siphonophore.Stolon.Tests;

/// <summary>Verifies that <see cref="IpAddresses"/> names, masks, and reads networks.</summary>
public class IpAddressesTests
{
    /// <summary>
    /// Each range gives its kind, and an IPv4 address inside an IPv6 one is judged as itself.
    /// True: a caller can trust the kind at the edges of every range.
    /// False: a private address would pass for a public one.
    /// </summary>
    [Theory]
    [InlineData("8.8.8.8", AddressKind.Public)]
    [InlineData("10.255.0.1", AddressKind.Private)]
    [InlineData("172.15.0.1", AddressKind.Public)]
    [InlineData("172.16.0.1", AddressKind.Private)]
    [InlineData("172.31.0.1", AddressKind.Private)]
    [InlineData("172.32.0.1", AddressKind.Public)]
    [InlineData("192.168.1.1", AddressKind.Private)]
    [InlineData("127.3.2.1", AddressKind.Loopback)]
    [InlineData("100.63.0.1", AddressKind.Public)]
    [InlineData("100.64.0.1", AddressKind.Shared)]
    [InlineData("100.128.0.1", AddressKind.Public)]
    [InlineData("169.254.169.254", AddressKind.LinkLocal)]
    [InlineData("224.0.0.1", AddressKind.Multicast)]
    [InlineData("255.255.255.255", AddressKind.Unroutable)]
    [InlineData("0.0.0.0", AddressKind.Unroutable)]
    [InlineData("203.0.113.9", AddressKind.Unroutable)]
    [InlineData("::1", AddressKind.Loopback)]
    [InlineData("::", AddressKind.Unroutable)]
    [InlineData("::ffff:192.168.1.1", AddressKind.Private)]
    [InlineData("64:ff9b::a00:1", AddressKind.Private)]
    [InlineData("2002:7f00:1::1", AddressKind.Loopback)]
    [InlineData("fd12::1", AddressKind.Private)]
    [InlineData("fe80::1", AddressKind.LinkLocal)]
    [InlineData("ff02::1", AddressKind.Multicast)]
    [InlineData("2001:db8::1", AddressKind.Unroutable)]
    [InlineData("2606:4700::1111", AddressKind.Public)]
    public void KindOf_NamesTheNetwork(string address, AddressKind expected)
        => Assert.Equal(expected, IpAddresses.KindOf(IPAddress.Parse(address)));

    /// <summary>
    /// An address or a network is read, and host bits are cleared.
    /// True: a setting may name one machine or a whole network.
    /// False: a network written with a host address would be refused.
    /// </summary>
    [Theory]
    [InlineData("192.168.1.20", "192.168.1.20/32")]
    [InlineData(" 192.168.1.20/24 ", "192.168.1.0/24")]
    [InlineData("10.1.2.3/0", "0.0.0.0/0")]
    [InlineData("::ffff:10.1.2.3/104", "10.0.0.0/8")]
    [InlineData("2606:4700:1:2:3::4/64", "2606:4700:1:2::/64")]
    [InlineData("2606:4700::1", "2606:4700::1/128")]
    public void TryParseNetwork_ReadsAddressesAndNetworks(string text, string expected)
    {
        Assert.True(IpAddresses.TryParseNetwork(text, out var network));
        Assert.Equal(expected, network.ToString());
    }

    /// <summary>
    /// Text that is neither is refused.
    /// True: a typing mistake is reported.
    /// False: it would throw or read as another network.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("example.com")]
    [InlineData("10.0.0.0/33")]
    [InlineData("10.0.0.0/-1")]
    [InlineData("10.0.0.0/8/8")]
    [InlineData("::ffff:10.0.0.0/8")]
    public void TryParseNetwork_RefusesOtherText(string? text)
        => Assert.False(IpAddresses.TryParseNetwork(text, out _));

    /// <summary>
    /// Two addresses one IPv6 client holds mask to one network.
    /// True: a limit per client holds.
    /// False: a client could change its address to get around the limit.
    /// </summary>
    [Fact]
    public void NetworkOf_JoinsOneClientsAddresses()
    {
        Assert.Equal(
            IpAddresses.NetworkOf(IPAddress.Parse("2606:4700:1:2::1"), 64),
            IpAddresses.NetworkOf(IPAddress.Parse("2606:4700:1:2:ffff::9"), 64));
        Assert.Throws<ArgumentOutOfRangeException>(() => IpAddresses.NetworkOf(IPAddress.Loopback, 33));
    }
}
