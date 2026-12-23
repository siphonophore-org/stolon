namespace Siphonophore.Stolon;

/// <summary>What kind of network an IP address belongs to, as <see cref="IpAddresses.KindOf"/> reports it.</summary>
public enum AddressKind
{
    /// <summary>An address on the internet.</summary>
    Public,

    /// <summary>This machine, which is 127.0.0.0/8 or ::1.</summary>
    Loopback,

    /// <summary>A private network, which is 10.0.0.0/8, 172.16.0.0/12, 192.168.0.0/16, fc00::/7, or fec0::/10.</summary>
    Private,

    /// <summary>The range carriers and overlay networks such as Tailscale share, which is 100.64.0.0/10.</summary>
    Shared,

    /// <summary>One link, which is 169.254.0.0/16 or fe80::/10.</summary>
    LinkLocal,

    /// <summary>A multicast group.</summary>
    Multicast,

    /// <summary>An address no host on the internet uses, such as an unspecified, documentation, benchmarking, or unassigned one.</summary>
    Unroutable
}
