namespace OpenPolytopia.Common.Network.Packets;

using Gameplay;
using Godot;

/// <summary>The owner of a city wants to call it something else. Without a name it gets its old one back.</summary>
[Packet(119)]
public partial class RenameCityPacket : IPacket {
  public ulong GameId;
  public Vector2I Position;
  public string Name = "";
}

/// <summary>A city has another name; without one it's the old one again. The answer to whoever has asked for it is the same.</summary>
[Packet(120)]
public partial class CityRenamedPacket : IMatchNews {
  public GameActionResult Result;
  public ulong GameId { get; set; }
  public uint PlayerId;
  public Vector2I Position;
  public string Name = "";
}
