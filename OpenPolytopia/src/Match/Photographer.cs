namespace OpenPolytopia;

using System.Threading.Tasks;
using Godot;

/// <summary>Takes pictures of the table, without anything in front of it.</summary>
internal sealed partial class Photographer : CanvasLayer {
  private const int OVER_THE_INTERFACE = 15;

  private readonly Postcard _postcard = new();

  public Photographer() {
    (Name, Layer) = ("Photographer", OVER_THE_INTERFACE);
    this.Cover(_postcard);
  }

  /// <summary>Whether there is a picture in the works.</summary>
  public bool IsBusy => _postcard.IsBusy;

  /// <summary>How the match of the day went, for those who weren't there.</summary>
  public Task<Shared> ShareAsync(ResultCard.Result result) => _postcard.ShareAsync(result);

  /// <summary>Takes a picture of what is on the table now.</summary>
  /// <param name="hud">What hangs in front of it, and has to go for a moment.</param>
  /// <param name="title">What is written below the picture.</param>
  /// <param name="when">The same, in smaller letters.</param>
  /// <returns>Whether there was a place for it; nothing if everybody has left in the meantime.</returns>
  public async Task<bool?> TakeAsync(CanvasLayer hud, string title, string when) {
    var (isInFront, isOpen) = (hud.Visible, _postcard.Visible);
    (hud.Visible, _postcard.Visible) = (false, false);
    for (var i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    if (!IsInstanceValid(this) || !IsInsideTree()) return null;
    var picture = GetViewport().GetTexture().GetImage();
    (hud.Visible, _postcard.Visible) = (isInFront, isOpen);
    SoundManager.Instance?.PlayClick();
    return await _postcard.MakeAsync(picture, title, when) is not null;
  }
}
