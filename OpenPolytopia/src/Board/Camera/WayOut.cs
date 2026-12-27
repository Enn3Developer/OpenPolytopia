namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Finds out how far a tile has to go on the screen to come out from below a card.</summary>
internal static class WayOut {
  /// <summary>Room between a tile and what has just covered it.</summary>
  private const float BESIDE = 10f;

  /// <param name="middle">Where the middle of the tile is.</param>
  /// <param name="scale">How many pixels a unit of the board has.</param>
  /// <param name="screen">The whole screen.</param>
  /// <param name="cards">What has opened.</param>
  /// <param name="others">Where else the tile couldn't be seen.</param>
  /// <returns>The shortest way, or nothing if it can be seen already, or nowhere.</returns>
  public static Vector2? Find(Vector2 middle, float scale, Rect2 screen, IReadOnlyCollection<Rect2> cards, IReadOnlyCollection<Rect2> others) {
    Rect2 Around(float left, float top, float width, float height) => new(middle - (new Vector2(left, top) * scale), new Vector2(width, height) * scale);
    // The middle of the tile and whoever stands on it. A card that only touches the edge isn't worth moving everything.
    var heart = Around(0.28f, 0.60f, 0.56f, 0.78f);
    if (!cards.Any(card => card.Intersects(heart))) return null;

    // What is off the screen already doesn't have to get in.
    var seen = Around(0.72f, 0.95f, 1.44f, 1.45f).Intersection(screen);
    List<Rect2> covers = [.. cards, .. others];
    bool IsFree(Vector2 way) => new Rect2(seen.Position + way, seen.Size) is var there && screen.Encloses(there) && !covers.Any(other => other.Intersects(there));
    return covers.SelectMany(cover => (Vector2[])[
        new(0f, cover.Position.Y - seen.End.Y - BESIDE), new(0f, cover.End.Y - seen.Position.Y + BESIDE),
        new(cover.End.X - seen.Position.X + BESIDE, 0f), new(cover.Position.X - seen.End.X - BESIDE, 0f)])
      .Where(IsFree).Cast<Vector2?>().MinBy(way => way!.Value.LengthSquared());
  }
}
