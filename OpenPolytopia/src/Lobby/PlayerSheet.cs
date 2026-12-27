namespace OpenPolytopia;

using System;
using Common;
using Common.Network.Packets;
using Godot;

/// <summary>Who the player is going to be: their tribe, and the way to the workbench where their pieces are painted.</summary>
internal sealed partial class PlayerSheet : PanelContainer {
  private const float HEAD = 110f, CREST = 62f;

  private readonly Medallion _head = new(HEAD, UiTheme.PaperShade);
  private readonly Label _name = Ui.Text("", "Title"), _note = Ui.Paragraph("", "Caption");
  private readonly TextureRect _crest = Ui.Picture(Crests.Picture(MySet.Kit, MySet.Color), CREST, CREST), _news = Ui.NewsDot();
  private readonly Button _paint;

  public event Action? TribePressed, WorkbenchPressed;

  public PlayerSheet() {
    var words = Ui.Column(4, _name, _note).Grow();
    words.CustomMinimumSize = new Vector2(0f, 88f);
    // Their coat of arms leans against the portrait.
    var portrait = Ui.Overhang(_head, new Vector2(104f, 102f), new Vector2(-6f, -2f));
    portrait.AddChild(_crest);
    (_crest.Position, _crest.Size) = (new Vector2(-16f, 54f), _crest.CustomMinimumSize);
    _paint = Ui.Button(WorkbenchWindow.INVITATION, "SmallButton", () => WorkbenchPressed?.Invoke()).Grow();
    _paint.AddChild(_news);
    this.Lay("You play as", Ui.Column(12, Ui.Row(16, portrait, words), Ui.Row(8, Ui.Button("Change tribe", "SmallButton", () => TribePressed?.Invoke()).Grow(), _paint)));
  }

  public void Show(TribeType tribe) {
    (_head.Disc, _head.Portrait) = (MySet.Color, PortraitStudio.Head(new Edition(tribe, MySet.Kit), MySet.Color));
    (_name.Text, _note.Text) = (TechCatalog.TribeName(tribe), TechCatalog.TribeStory(tribe));
    PortraitStudio.Hang(_crest, Crests.Picture(MySet.Kit, MySet.Color));
    _paint.Dress(WorkbenchWindow.Sign, 24);
  }

  /// <summary>Whether there is something at the workbench that nobody has looked at yet.</summary>
  public void Show(MedalsPacket shelf) => _news.Visible = WorkbenchWindow.HasNews(shelf);
}
