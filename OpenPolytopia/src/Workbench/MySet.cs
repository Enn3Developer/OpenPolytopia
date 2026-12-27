namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Common;
using Godot;

/// <summary>
/// The pieces of whoever is playing, as they have painted them. Every account has its own set, kept on this computer and on its server: whichever
/// has been painted last is the one that counts, so nobody has to do it twice.
/// </summary>
public static class MySet {
  /// <summary>Where they are kept. Tests have a file of their own.</summary>
  internal static string FilePath { get; set; } = "user://sets.cfg";
  private const string KIT = "kit", CHANGED_AT = "changed_at";
  private static readonly JsonSerializerOptions _json = new() { IncludeFields = true };

  private static string? _owner;
  private static (Kit Kit, long ChangedAt)? _set;

  /// <summary>Somebody has painted something, or somebody else has sat down.</summary>
  public static event Action? Changed;

  public static Kit Kit => Set.Kit;
  /// <summary>Whether they have ever painted anything.</summary>
  public static bool IsPainted => Set.ChangedAt > 0;
  /// <summary>The paint of the pieces where there is no match that says something else.</summary>
  public static Color Color => Kit.Paint > 0 ? Palette.OfPaint(Kit.Paint) : Palette.OfSeat(1);

  private static Profile? Latest => Profiles.All is [var latest, ..] ? latest : null;
  private static (Kit Kit, long ChangedAt) Set => _set ??= Load(_owner ?? OwnerOf(Latest)) ?? default;

  /// <summary>Paints the set again. It's saved right away, and the server hears about it.</summary>
  public static void Paint(Kit kit) {
    if (kit == Kit) return;
    // Two changes in the same millisecond are still one after the other.
    var now = Math.Max(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(), Set.ChangedAt + 1);
    Keep(kit, now);
    Session.Current.SendKit(kit, now);
    Changed?.Invoke();
  }

  /// <summary>
  /// Somebody has come in: their server says what it knows about their pieces. Returns what it doesn't know yet, if there is anything.
  /// </summary>
  internal static (Kit Kit, long ChangedAt)? Meet(Profile profile, Kit known, long changedAt) {
    var owner = OwnerOf(profile);
    // A new account of somebody who has another one already: they don't have to begin from bare wood.
    return Meet(owner, Load(owner) ?? (changedAt == 0 ? Newest() : null), known, changedAt);
  }

  /// <summary>
  /// Somebody else sits down at the same computer, or its owner is back: from now on it's about their pieces. What the owner has painted is
  /// none of their business, however bare their own wood is.
  /// </summary>
  /// <param name="seat">Who sits there now, as if it was a profile of this computer.</param>
  /// <param name="known">What the server knows about their pieces.</param>
  /// <param name="changedAt">Since when.</param>
  internal static (Kit Kit, long ChangedAt)? SitDown(Profile seat, Kit known, long changedAt) => Meet(OwnerOf(seat), Load(OwnerOf(seat)), known, changedAt);

  private static (Kit Kit, long ChangedAt)? Meet(string owner, (Kit Kit, long ChangedAt)? mine, Kit known, long changedAt) {
    _owner = owner;
    var ours = mine is { } set && set.ChangedAt > changedAt ? mine : null;
    var now = ours ?? (known, changedAt);
    _set = now;
    if (now.ChangedAt > 0) Keep(now.Kit, now.ChangedAt);
    Changed?.Invoke();
    return ours;
  }

  /// <summary>Forgets who is there: the next one is asked for their name again.</summary>
  internal static void Leave() => (_owner, _set) = (null, null);

  private static string OwnerOf(Profile? profile) => profile == null ? "nobody" : $"{profile.Name.ToLowerInvariant()}@{profile.Server}";

  private static ConfigFile Open() {
    var file = new ConfigFile();
    file.Load(FilePath);
    return file;
  }

  private static (Kit Kit, long ChangedAt)? Load(string owner) => Read(Open(), owner);

  private static (Kit Kit, long ChangedAt)? Read(ConfigFile file, string owner) {
    if (!file.HasSection(owner)) return null;
    try {
      var kit = JsonSerializer.Deserialize<Kit>(file.GetValue(owner, KIT, "{}").AsString(), _json);
      return kit.IsValid ? (kit, file.GetValue(owner, CHANGED_AT, 0L).AsInt64()) : null;
    }
    // Somebody has had their hands in it.
    catch (JsonException) { return null; }
  }

  private static (Kit Kit, long ChangedAt)? Newest() {
    var file = Open();
    IEnumerable<(Kit Kit, long ChangedAt)?> all = file.GetSections().Select(owner => Read(file, owner));
    // Keys stay where they have been earned: what comes along are the paints.
    return all.Where(set => set != null).MaxBy(set => set!.Value.ChangedAt) is { } newest ? (newest.Kit with { Special = 0 }, newest.ChangedAt) : null;
  }

  private static void Keep(Kit kit, long changedAt) {
    _owner ??= OwnerOf(Latest);
    _set = (kit, changedAt);
    var file = Open();
    file.SetValue(_owner, KIT, JsonSerializer.Serialize(kit, _json));
    file.SetValue(_owner, CHANGED_AT, changedAt);
    if (file.Save(FilePath) is var error && error != Error.Ok) GD.PushError($"Cannot save the pieces: {error}");
  }
}
