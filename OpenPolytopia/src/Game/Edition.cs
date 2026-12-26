namespace OpenPolytopia;

using Common;
using Common.Network.Packets;

/// <summary>
/// A tribe the way somebody plays it: as everybody knows it, or out of the box of its special edition, where it is what it says about itself in its
/// oldest story. Wherever it's only about the tribe, the usual one is meant.
/// </summary>
public readonly record struct Edition(TribeType Tribe, bool IsSpecial = false) {
  public Edition(TribeType tribe, Kit kit) : this(tribe, kit.IsSpecial(tribe)) { }

  public static implicit operator Edition(TribeType tribe) => new(tribe);
  public static Edition Of(GamePlayerData player) => new((TribeType)player.Tribe, player.Kit);
  public static Edition Of(LobbyPlayerData player) => new((TribeType)player.Tribe, player.Kit);
  public static Edition Of(GamePlayerInfo player) => new((TribeType)player.Tribe, player.Kit);
  public static Edition Of(ReplayPlayerMeta player) => new((TribeType)player.Tribe, player.Kit);

  /// <summary>What its head, its hall and its houses are called, and the folder with its bodies.</summary>
  public string File => ModelLibrary.TribeFile(Tribe) + (IsSpecial ? "_special" : "");
}
