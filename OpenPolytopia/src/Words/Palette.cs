namespace OpenPolytopia;

using System;
using Common;
using Godot;

/// <summary>The colors of the players, and of the land that they play on.</summary>
internal static class Palette {
  private const uint SEATS = 16;

  /// <summary>
  /// The color of a seat where nobody has chosen one: in the menus, in the rulebook, and in matches from before there was a shelf full of paint.
  /// In a match ask <see cref="ClientGameState.ColorOf"/>.
  /// </summary>
  public static Color OfSeat(uint seat) => OfPaint((byte)(seat <= SEATS ? seat : (seat % SEATS) + 1));

  /// <summary>The color of a player who may have chosen one, and may not.</summary>
  public static Color Of(uint seat, byte paint) => paint > 0 ? OfPaint(paint) : OfSeat(seat);

  public static Color OfPaint(byte paint) => Paints.All[Math.Min(paint, Paints.COUNT)] is var pot ? new Color(pot.Red, pot.Green, pot.Blue) : default;

  /// <summary>Color of the four teams, on the board and on the signs.</summary>
  public static Color OfTeam(byte team) => team switch {
    1 => Color.FromHtml("#3FA7D6"),
    2 => Color.FromHtml("#E9A23B"),
    3 => Color.FromHtml("#4DB37E"),
    4 => Color.FromHtml("#DE6480"),
    _ => Colors.White,
  };

  public static Color GroundOf(TribeType biome) => TribeWords.Of(biome).Ground;
  public static Color ShoreOf(TribeType biome) => TribeWords.Of(biome).Shore;
  public static Color ForestOf(TribeType biome) => TribeWords.Of(biome).Forest;
}
