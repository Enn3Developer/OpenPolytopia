namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Common.Network;
using Godot;

/// <summary>An account on a server, as this computer knows it.</summary>
/// <param name="Server">Where the account is.</param>
/// <param name="Name">Its username. Older versions of the game didn't keep it: then it is empty until the server says it.</param>
/// <param name="Token">What the server accepts instead of the password, which is never kept. Empty when the password is needed.</param>
public sealed record Profile(ServerAddress Server, string Name, string Token = "") {
  public bool NeedsPassword => Token.Length == 0;

  /// <summary>Upper and lower case make no difference in a username.</summary>
  public bool IsSameAccount(Profile other) => Server == other.Server && string.Equals(Name, other.Name, StringComparison.OrdinalIgnoreCase);

  /// <summary>The token opens the door to the account: it must not end up in a log.</summary>
  public override string ToString() => Name.Length > 0 ? $"{Name} on {Server}" : Server.ToString();
}

/// <summary>The profiles of this computer, the last one used first.</summary>
public static class Profiles {
  /// <summary>Where they are kept. Tests have a file of their own.</summary>
  internal static string FilePath { get; set; } = "user://sessions.cfg";

  public static IReadOnlyList<Profile> All {
    get {
      var file = new ConfigFile();
      if (file.Load(FilePath) != Error.Ok) return [];
      var (all, old) = (new List<Profile>(), new List<Profile>());
      foreach (var section in file.GetSections()) {
        string Read(string key, string missing = "") => file.GetValue(section, key, missing).AsString();
        if (!ServerAddress.TryParse(Read("server", section), out var server)) continue;
        if (file.HasSectionKey(section, "server")) all.Add(new Profile(server, Read("name"), Read("token")));
        // Older versions had a section for each server, always with the port, and nothing but the token in it.
        else old.Add(new Profile(server.Port == NetworkConstants.DEFAULT_PORT ? server with { Port = null } : server, "", Read("token")));
      }
      // They started from the official server, whatever was the last one.
      return [.. all, .. old.OrderBy(profile => profile.Server != ServerAddress.Official)];
    }
  }

  /// <summary>Puts a profile before the others, in place of what was known about the same account.</summary>
  public static void Keep(Profile profile) =>
    Write([profile, .. All.Where(other => !other.IsSameAccount(profile) && (other.Server != profile.Server || other.Name.Length > 0))]);

  public static void Forget(Profile profile) => Write([.. All.Where(other => !other.IsSameAccount(profile))]);

  private static void Write(IReadOnlyList<Profile> profiles) {
    var file = new ConfigFile();
    for (var i = 0; i < profiles.Count; i++) {
      var section = $"profile{i + 1}";
      file.SetValue(section, "server", profiles[i].Server.ToString());
      file.SetValue(section, "name", profiles[i].Name);
      file.SetValue(section, "token", profiles[i].Token);
    }
    if (file.Save(FilePath) is var error && error != Error.Ok) {
      GD.PushError($"Cannot save the profiles: {error}");
      return;
    }
    if (OperatingSystem.IsWindows()) return;
    // Nobody else on this computer has to read the tokens.
    try { File.SetUnixFileMode(ProjectSettings.GlobalizePath(FilePath), UnixFileMode.UserRead | UnixFileMode.UserWrite); }
    catch (Exception e) { GD.PushWarning($"Cannot restrict the permissions of the profiles: {e.Message}"); }
  }
}
