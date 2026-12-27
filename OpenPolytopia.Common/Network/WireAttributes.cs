namespace OpenPolytopia.Common.Network;

/// <summary>
/// A packet, and its number on the wire. Everything in it that is public and can be set goes over, in the order in which it's written down;
/// the code for that is generated. With a question mark behind its type something may also be missing. New numbers come after the highest
/// one: two packets with the same number don't compile.
/// </summary>
/// <param name="id">The number. Once a version is out it belongs to this packet for good.</param>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class PacketAttribute(uint id) : Attribute {
  public uint Id { get; } = id;
}

/// <summary>Something that goes over the wire inside of packets, in the same way as a <see cref="PacketAttribute"/>.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class WireAttribute : Attribute;

/// <summary>What only one of the two sides needs to know.</summary>
[AttributeUsage(AttributeTargets.Field | AttributeTargets.Property)]
public sealed class NotOnTheWireAttribute : Attribute;
