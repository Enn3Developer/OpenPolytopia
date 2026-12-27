namespace OpenPolytopia.PacketGenerator;

using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

/// <summary>A member that goes over the wire: who writes and reads it, and as what.</summary>
/// <param name="name">What it's called.</param>
/// <param name="type">What it is, without a question mark.</param>
/// <param name="helper">The class with the Serialize and the Read for it.</param>
/// <param name="number">For enums, the number that they are.</param>
/// <param name="isOptional">Whether there may be nothing: that is said first.</param>
/// <param name="isValue">Whether there is a <c>Value</c> to ask for, if there may be nothing.</param>
internal sealed class WireMember(string name, string type, string helper, string? number, bool isOptional, bool isValue) {
  private const string LIST = "System.Collections.Generic.List<T>";
  private readonly string _name = SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

  /// <summary>Finds out how something is written. Null if nobody knows, and then <paramref name="why"/> says it.</summary>
  public static WireMember? Of(ISymbol member, INamedTypeSymbol serializable, INamedTypeSymbol? wire, out DiagnosticDescriptor? why) {
    var type = member is IFieldSymbol field ? field.Type : ((IPropertySymbol)member).Type;
    var isValue = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
    var isOptional = isValue || (type.IsReferenceType && type.NullableAnnotation == NullableAnnotation.Annotated);
    if (isValue) type = ((INamedTypeSymbol)type).TypeArguments[0];
    else if (isOptional) type = type.WithNullableAnnotation(NullableAnnotation.NotAnnotated);

    bool IsSerializable(ITypeSymbol some) => some.AllInterfaces.Contains(serializable, SymbolEqualityComparer.Default) ||
      some.GetAttributes().Any(mark => SymbolEqualityComparer.Default.Equals(mark.AttributeClass, wire));

    why = Diagnostics.UnknownType;
    var (number, helper) = ((string?)null, HelperOf(type));
    if (type is INamedTypeSymbol { EnumUnderlyingType: { } underlying }) (number, helper) = (NameOf(underlying), HelperOf(underlying));
    else if (helper == null) {
      var element = type is INamedTypeSymbol { IsGenericType: true } list && list.ConstructedFrom.ToDisplayString() == LIST
        ? list.TypeArguments[0] : null;
      if (!IsSerializable(element ?? type)) return null;
      if (!CanBeMade(element ?? type)) {
        why = Diagnostics.NoConstructor;
        return null;
      }
      helper = element == null ? "WireSerialization" : "ListSerialization";
      return new WireMember(member.Name, NameOf(element ?? type), helper, "", isOptional, isValue);
    }
    if (helper == null) return null;
    why = null;
    return new WireMember(member.Name, NameOf(type), helper, number, isOptional, isValue);
  }

  /// <summary>Who takes care of everything that is no <c>INetworkSerializable</c>.</summary>
  private static string? HelperOf(ITypeSymbol type) => type.SpecialType switch {
    SpecialType.System_Boolean => "BoolSerialization",
    SpecialType.System_Byte => "ByteSerialization",
    SpecialType.System_SByte => "SByteSerialization",
    SpecialType.System_Int16 => "ShortSerialization",
    SpecialType.System_UInt16 => "UShortSerialization",
    SpecialType.System_Int32 => "IntSerialization",
    SpecialType.System_UInt32 => "UIntSerialization",
    SpecialType.System_Int64 => "LongSerialization",
    SpecialType.System_UInt64 => "ULongSerialization",
    SpecialType.System_String => "StringSerialization",
    _ => type.ToDisplayString() switch {
      "byte[]" => "ByteArraySerialization",
      "uint[]" => "UIntArraySerialization",
      "ulong[]" => "ULongArraySerialization",
      "System.Collections.Generic.List<uint>" => "UIntListSerialization",
      "System.Collections.Generic.List<string>" => "StringListSerialization",
      "Godot.Vector2I" => "Vector2ISerialization",
      _ => null
    }
  };

  private static bool CanBeMade(ITypeSymbol type) => type.IsValueType || (type is INamedTypeSymbol { IsAbstract: false } named &&
    named.InstanceConstructors.Any(maker => maker.Parameters.Length == 0 && maker.DeclaredAccessibility == Accessibility.Public));

  private static string NameOf(ITypeSymbol type) => type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

  /// <summary>Adds the lines that write it.</summary>
  public void Write(StringBuilder code) {
    var value = isOptional && isValue ? $"{_name}.Value" : _name;
    var line = $"{helper}.Serialize({(string.IsNullOrEmpty(number) ? "" : $"({number})")}{value}, bytes);";
    code.Append(isOptional
      ? $"    BoolSerialization.Serialize({_name} != null, bytes);\n    if ({_name} != null) {line}\n"
      : $"    {line}\n");
  }

  /// <summary>Adds the line that reads it again.</summary>
  public void Read(StringBuilder code) {
    // A type of ours has to be named, and an enum turned back into one.
    var read = number == "" ? $"{helper}.Read<{type}>(bytes, ref index)"
      : $"{(number == null ? "" : $"({type})")}{helper}.Read(bytes, ref index)";
    code.Append($"    {_name} = {(isOptional ? $"BoolSerialization.Read(bytes, ref index) ? {read} : null" : read)};\n");
  }
}
