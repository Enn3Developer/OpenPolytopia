namespace OpenPolytopia.PacketGenerator;

using Microsoft.CodeAnalysis;

internal static class Diagnostics {
  public static readonly DiagnosticDescriptor PacketOnly = Rule("OPG001", "GeneratedPacket is only valid on packets",
    "Class '{0}' is marked with GeneratedPacket but does not implement IPacket");
  public static readonly DiagnosticDescriptor PartialRequired = Rule("OPG002", "Generated packets must be partial",
    "Packet '{0}' must be declared partial so its serialization methods can be generated");
  public static readonly DiagnosticDescriptor UnsupportedType = Rule("OPG003", "Packet field type cannot be serialized",
    "Packet member '{0}' has unsupported type '{1}'; use a type supported by NetworkSerialization or one that implements INetworkSerializable");
  public static readonly DiagnosticDescriptor WritableRequired = Rule("OPG004", "Packet field must be readable and writable",
    "Packet member '{0}' must be readable for serialization and writable for deserialization");
  public static readonly DiagnosticDescriptor ManualImplementation = Rule("OPG005", "Packet has manual serialization",
    "Packet '{0}' has PacketField members and manually implements {1}; that method will not be generated",
    DiagnosticSeverity.Warning);
  public static readonly DiagnosticDescriptor SimpleClassRequired = Rule("OPG006", "Packet shape is not supported",
    "Packet '{0}' must be a top-level, non-generic class to use PacketField");
  public static readonly DiagnosticDescriptor GeneratedPacketRequired = Rule("OPG007", "PacketField requires GeneratedPacket",
    "Packet member '{0}' is marked with PacketField, but class '{1}' is not marked with GeneratedPacket");
  public static readonly DiagnosticDescriptor NullableConstructionRequired = Rule("OPG008", "Nullable packet field type must be constructible",
    "Nullable packet member '{0}' has type '{1}', which cannot be constructed during deserialization; use a concrete INetworkSerializable type with a public parameterless constructor");

  private static DiagnosticDescriptor Rule(
    string id, string title, string message, DiagnosticSeverity severity = DiagnosticSeverity.Error) =>
    new(id, title, message, "PacketGenerator", severity, true);
}
