namespace OpenPolytopia;

using System;
using System.Linq;
using Godot;

/// <summary>Something that opens below the menu button.</summary>
internal abstract partial class SidePanel : PanelContainer {
  private const float WIDTH = 360f;

  /// <summary>Somebody wants another one instead of this, or none at all.</summary>
  public event Action<SidePanel?>? Chosen;

  /// <summary>How far below the upper edge it hangs.</summary>
  internal virtual float Top => 94f;

  /// <summary>Lays out what there is to see. It's only called while somebody is looking.</summary>
  /// <param name="state">The match.</param>
  /// <param name="selected">The tile that the player has picked.</param>
  public virtual void Refresh(ClientGameState state, Vector2I? selected) { }
  /// <summary>Somebody has opened it.</summary>
  public virtual void Opened() { }

  protected void Choose(SidePanel? panel) => Chosen?.Invoke(panel);

  /// <summary>A sheet with its name on a plate, and a way to close it.</summary>
  protected void Lay(string title, Control content) {
    AddChild(Ui.Column(8, Ui.Row(8, Ui.NamePlate(Ui.Text(title), 34f), Ui.IconButton("close", () => Choose(null), "Close")), content));
    CustomMinimumSize = new Vector2(WIDTH, 0f);
    Visible = false;
  }

  /// <summary>A sheet that is only as wide as it has to be.</summary>
  protected void LayPlain(Control content, float width = 0f) {
    AddChild(content);
    CustomMinimumSize = new Vector2(width, 0f);
    SizeFlagsHorizontal = SizeFlags.ShrinkEnd;
    Visible = false;
  }
}

/// <summary>The place below the menu button. One panel at a time is open there, or none.</summary>
internal sealed partial class SidePanels : VBoxContainer {
  private ClientGameState? _state;
  private Vector2I? _selected;

  /// <summary>Another panel is open now, or none.</summary>
  public event Action<SidePanel?>? Changed;

  public SidePanel? Shown => GetChildren().Cast<SidePanel>().FirstOrDefault(panel => panel.Visible);

  public SidePanels(params SidePanel[] panels) {
    MouseFilter = MouseFilterEnum.Ignore;
    AddThemeConstantOverride("separation", 0);
    foreach (var panel in panels) {
      panel.Chosen += Open;
      AddChild(panel);
    }
  }

  /// <summary>Opens a panel and closes the others; null closes them all.</summary>
  public void Open(SidePanel? panel) {
    foreach (var each in GetChildren()) ((SidePanel)each).Visible = each == panel;
    if (panel != null) {
      OffsetTop = OffsetBottom = panel.Top;
      panel.Opened();
      if (_state != null) panel.Refresh(_state, _selected);
    }
    Changed?.Invoke(panel);
  }

  public void Toggle(SidePanel panel) => Open(panel.Visible ? null : panel);

  /// <returns>Whether there was anything to close.</returns>
  public bool Close() {
    if (Shown == null) return false;
    Open(null);
    return true;
  }

  public void Refresh(ClientGameState state, Vector2I? selected) {
    (_state, _selected) = (state, selected);
    Shown?.Refresh(state, selected);
  }
}
