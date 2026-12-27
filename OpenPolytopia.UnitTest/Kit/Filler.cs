namespace OpenPolytopia;

using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Godot;

/// <summary>
/// Writes something into every field of a thing. What it is only depends on the name of the field: whoever turns a field into a property,
/// or puts it somewhere else in its class, gets the same.
/// </summary>
internal static class Filler {
  /// <summary>Things in things in things. Nothing that is sent goes deeper than this.</summary>
  private const int DEEP_ENOUGH = 5;

  public static T Fill<T>(T thing) where T : class {
    FillAll(thing, 0);
    return thing;
  }

  private static object FillAll(object thing, int depth) {
    foreach (var member in thing.GetType().GetMembers(BindingFlags.Public | BindingFlags.Instance)) {
      if (member is FieldInfo { IsInitOnly: false } field) {
        if (ValueFor(field.FieldType, field.Name, depth) is { } value) field.SetValue(thing, value);
      }
      else if (member is PropertyInfo { SetMethod.IsPublic: true } property && property.GetIndexParameters().Length == 0) {
        if (ValueFor(property.PropertyType, property.Name, depth) is { } value) property.SetValue(thing, value);
      }
    }
    return thing;
  }

  private static object? ValueFor(Type type, string name, int depth) {
    if (depth > DEEP_ENOUGH) return null;
    var number = SHA256.HashData(Encoding.UTF8.GetBytes(name))[0] % 100;
    type = Nullable.GetUnderlyingType(type) ?? type;
    if (type == typeof(string)) return $"{name} è {number}";
    if (type == typeof(bool)) return true;
    if (type == typeof(Vector2I)) return new Vector2I(number % 11, -number);
    if (type.IsEnum) return Enum.GetValues(type).GetValue(number % Enum.GetValues(type).Length);
    if (type.IsPrimitive) return Convert.ChangeType(number + 1, type, System.Globalization.CultureInfo.InvariantCulture);
    if (type.IsArray) {
      var array = Array.CreateInstance(type.GetElementType()!, 3);
      for (var i = 0; i < array.Length; i++) array.SetValue(ValueFor(type.GetElementType()!, $"{name}{i}", depth + 1), i);
      return array;
    }
    if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>)) {
      var list = (IList)Activator.CreateInstance(type)!;
      for (var i = 0; i < 2; i++) list.Add(ValueFor(type.GetGenericArguments()[0], $"{name}{i}", depth + 1));
      return list;
    }
    return type.IsValueType || type.GetConstructor(Type.EmptyTypes) != null ? FillAll(Activator.CreateInstance(type)!, depth + 1) : null;
  }
}
