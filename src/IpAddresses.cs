using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace Siphonophore.Stolon;

/// <summary>
/// Says what kind of network an IP address belongs to, and reads and masks networks.
/// </summary>
/// <remarks><see cref="SsrfGuard"/> decides where a request may go. This type only describes an address, so a caller picks the kinds its own rule covers.</remarks>
public static class IpAddresses
{
    /// <summary>
    /// Gives an IPv4 address written as IPv6 as the IPv4 address, so one client always has one form.
    /// </summary>
    /// <param name="address">The address.</param>
    /// <returns>The IPv4 address inside, or the address itself.</returns>
    public static IPAddress Normalize(IPAddress address)
    {
        ArgumentNullException.ThrowIfNull(address);
        return address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
    }

    /// <summary>
    /// Says what kind of network an address belongs to.
    /// </summary>
    /// <remarks>An IPv6 address that carries an IPv4 one, as a mapped, NAT64, or 6to4 address, is judged by the IPv4 address.</remarks>
    /// <param name="address">The address.</param>
    /// <returns>The kind.</returns>
    public static AddressKind KindOf(IPAddress address)
    {
        address = Normalize(address);
        var bytes = address.GetAddressBytes();
        return address.AddressFamily == AddressFamily.InterNetwork ? KindOfV4(bytes) : KindOfV6(address, bytes);
    }

    /// <summary>
    /// Masks an address down to its network, such as the /64 one IPv6 client holds.
    /// </summary>
    /// <param name="address">Any address in the network.</param>
    /// <param name="prefixLength">The number of leading bits that name the network.</param>
    /// <returns>The network.</returns>
    public static IPNetwork NetworkOf(IPAddress address, int prefixLength)
    {
        ArgumentNullException.ThrowIfNull(address);
        var bytes = address.GetAddressBytes();
        ArgumentOutOfRangeException.ThrowIfNegative(prefixLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(prefixLength, bytes.Length * 8);
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] &= (byte)(0xFF << (8 - Math.Clamp(prefixLength - (i * 8), 0, 8)));
        }

        return new IPNetwork(new IPAddress(bytes), prefixLength);
    }

    /// <summary>
    /// Reads an address or a network in CIDR form. An address alone is a network of one, and host bits after the prefix are cleared.
    /// </summary>
    /// <param name="text">The text, such as <c>192.168.1.20</c> or <c>192.168.1.0/24</c>.</param>
    /// <param name="network">The network, or the default when the text is neither.</param>
    /// <returns><c>true</c> when the text was read.</returns>
    public static bool TryParseNetwork([NotNullWhen(true)] string? text, out IPNetwork network)
    {
        network = default;
        var parts = (text ?? string.Empty).Trim().Split('/');
        if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out var address))
        {
            return false;
        }

        var mapped = address.IsIPv4MappedToIPv6;
        address = Normalize(address);
        var longest = address.GetAddressBytes().Length * 8;
        var prefix = longest;
        if (parts.Length == 2)
        {
            if (!int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out prefix))
            {
                return false;
            }

            prefix -= mapped ? 96 : 0;
        }

        if (prefix < 0 || prefix > longest)
        {
            return false;
        }

        network = NetworkOf(address, prefix);
        return true;
    }

    private static AddressKind KindOfV4(byte[] bytes) => bytes switch
    {
        [10, ..] => AddressKind.Private,
        [172, >= 16 and <= 31, ..] => AddressKind.Private,
        [192, 168, ..] => AddressKind.Private,
        [127, ..] => AddressKind.Loopback,
        [100, >= 64 and <= 127, ..] => AddressKind.Shared,
        [169, 254, ..] => AddressKind.LinkLocal,
        [>= 224 and <= 239, ..] => AddressKind.Multicast,
        [0, ..] => AddressKind.Unroutable,
        [>= 240, ..] => AddressKind.Unroutable,
        [192, 0, 0, _] or [192, 0, 2, _] or [192, 88, 99, _] => AddressKind.Unroutable,
        [198, 18 or 19, ..] or [198, 51, 100, _] or [203, 0, 113, _] => AddressKind.Unroutable,
        _ => AddressKind.Public
    };

    private static AddressKind KindOfV6(IPAddress address, byte[] bytes)
    {
        if (IPAddress.IsLoopback(address))
        {
            return AddressKind.Loopback;
        }

        return bytes switch
        {
            [0xFF, ..] => AddressKind.Multicast,
            [0xFC or 0xFD, ..] => AddressKind.Private,
            [0xFE, >= 0xC0, ..] => AddressKind.Private,
            [0xFE, >= 0x80, ..] => AddressKind.LinkLocal,

            // NAT64 and 6to4 carry an IPv4 address, and reach what that address reaches.
            [0x00, 0x64, 0xFF, 0x9B, 0, 0, 0, 0, 0, 0, 0, 0, ..] => KindOfV4(bytes[12..16]),
            [0x20, 0x02, ..] => KindOfV4(bytes[2..6]),

            // Teredo, benchmarking, ORCHID, and documentation.
            [0x20, 0x01, 0x00, 0x00, ..] => AddressKind.Unroutable,
            [0x20, 0x01, 0x00, 0x02, 0x00, 0x00, ..] => AddressKind.Unroutable,
            [0x20, 0x01, 0x00, >= 0x10 and <= 0x2F, ..] => AddressKind.Unroutable,
            [0x20, 0x01, 0x0D, 0xB8, ..] => AddressKind.Unroutable,
            [0x3F, 0xFF, < 0x10, ..] => AddressKind.Unroutable,

            // Only 2000::/3 is handed out to hosts on the internet.
            [>= 0x20 and <= 0x3F, ..] => AddressKind.Public,
            _ => AddressKind.Unroutable
        };
    }
}
