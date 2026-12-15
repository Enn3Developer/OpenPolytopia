namespace OpenPolytopia.Common;

using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>Reads and writes enums as camelCase names (ignoring EnumMemberAttribute).</summary>
public class CamelCaseEnumConverter<TEnum>() : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.CamelCase)
  where TEnum : struct, Enum;
