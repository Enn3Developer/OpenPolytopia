namespace OpenPolytopia.PacketGenerator;

using Microsoft.CodeAnalysis;

/// <summary>What can be wrong with something that wants to go over the wire.</summary>
internal static class Diagnostics {
  public static readonly DiagnosticDescriptor NotAPacket = Rule("OPG001", "Only packets have a number",
    "'{0}' has a number, but isn't an IPacket; use [Wire] for what goes over the wire inside of packets");
  public static readonly DiagnosticDescriptor NotPartial = Rule("OPG002", "What goes over the wire has to be partial",
    "'{0}' has to be partial, so that the code that reads and writes it can be added");
  public static readonly DiagnosticDescriptor UnknownType = Rule("OPG003", "This can't go over the wire",
    "Nobody knows how to write '{0}' of type '{1}'; mark its type with [Wire], or the member with [NotOnTheWire]");
  public static readonly DiagnosticDescriptor NotWritable = Rule("OPG004", "What is written has to be read again",
    "'{0}' can't be set after it has been made; give it a setter, or mark it with [NotOnTheWire]");
  public static readonly DiagnosticDescriptor HalfByHand = Rule("OPG005", "Half of it is written by hand",
    "'{0}' has only one of Serialize and Deserialize; write both of them by hand, or none");
  public static readonly DiagnosticDescriptor NotSimple = Rule("OPG006", "Only simple types go over the wire",
    "'{0}' has to be a class or a struct that isn't inside of another one and isn't generic");
  public static readonly DiagnosticDescriptor NoConstructor = Rule("OPG007", "What is read has to be made first",
    "'{0}' of type '{1}' can't be made without anything; its type needs a public constructor without parameters");
  public static readonly DiagnosticDescriptor NumberTaken = Rule("OPG008", "Two packets have the same number",
    "'{0}' has the number {1}, and '{2}' has had it before");

  private static DiagnosticDescriptor Rule(string id, string title, string message) =>
    new(id, title, message, "PacketGenerator", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
