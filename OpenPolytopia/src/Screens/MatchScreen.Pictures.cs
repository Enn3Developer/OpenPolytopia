namespace OpenPolytopia;

using System.Globalization;
using System.Linq;
using Godot;

/// <summary>Pictures of the table, without anything in front of it.</summary>
public partial class MatchScreen {
  private Postcard _postcard = null!;

  private void BuildCamera() {
    var layer = new CanvasLayer { Name = "PostcardLayer", Layer = 15 };
    AddChild(layer);
    _postcard = new Postcard();
    layer.AddChild(_postcard);
    _postcard.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
  }

  /// <summary>How the match of the day went, for those who weren't there.</summary>
  private async void ShareResult() {
    if (_postcard.IsBusy || _hud.Ending.Result is not { } result) return;
    var shared = await _postcard.ShareAsync(result);
    if (shared == Shared.Nothing || !IsInstanceValid(this) || !IsInsideTree()) return;
    _hud.ShowToast(shared switch {
      Shared.Picture => "Now paste it wherever you like",
      Shared.WordsAndFile => "Only the words can be pasted here: the picture is with the others of this computer",
      _ => "Only the words can be pasted here"
    }, UiTheme.BrassLight);
  }

  private async void TakePicture() {
    // What somebody else can't see must not end up in a picture either.
    if (_postcard.IsBusy || _lid.IsDown || _state.GameId == 0) return;
    var (hud, card) = (_hud.Visible, _postcard.Visible);
    (_hud.Visible, _postcard.Visible) = (false, false);
    for (var i = 0; i < 2; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
    if (!IsInstanceValid(this) || !IsInsideTree()) return;
    var picture = GetViewport().GetTexture().GetImage();
    (_hud.Visible, _postcard.Visible) = (hud, card);
    SoundManager.Instance?.PlayClick();

    var name = _session.MyGames.FirstOrDefault(game => game.GameId == _state.GameId)?.Name is { Length: > 0 } known ? known : "OpenPolytopia";
    var date = TableClock.Now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
    if (await _postcard.MakeAsync(picture, name, $"Turn {_state.Turn}, {date}") is null) _hud.ShowToast("There is no place for this picture", UiTheme.Danger);
    else _hud.AddActivity("The picture is with the others of this computer", UiTheme.Sea);
  }
}
