namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// A window in the middle of the screen, with everything else in the dark behind it. Escape sends it away, and so does a click next to it.
/// </summary>
internal abstract partial class Dialog : Control {
  private Control? _stage;

  protected Dialog() => MouseFilter = MouseFilterEnum.Ignore;

  private bool IsUp => _stage is { Visible: true };

  /// <summary>Whether it's on the screen.</summary>
  public virtual bool Shown => IsUp;

  /// <summary>Raised when somebody sends it away.</summary>
  public event Action? Closed;

  /// <summary>Says what is in the middle of the screen while it's open. Whatever was there before is thrown away.</summary>
  protected void Furnish(Control window) {
    _stage?.QueueFree();
    _stage = this.Cover(Ui.Stage(window, Close));
  }

  /// <summary>The same for most of them: a sheet with its name nailed on top.</summary>
  /// <param name="title">The name.</param>
  /// <param name="separation">Room between one part and the next.</param>
  /// <param name="parts">What is below it, from the top to the bottom.</param>
  protected PanelContainer Furnish(Label title, int separation, params Control[] parts) {
    var window = Ui.Panel("Modal", Ui.Column(separation, [Ui.NamePlate(title, 56f, centered: true, room: 6f), .. parts]));
    Furnish(window);
    return window;
  }

  /// <summary>The button that most of them end with.</summary>
  protected Button Done(float height = 50f) {
    var done = Ui.Button("Done", "PrimaryButton", Close);
    done.CustomMinimumSize = new Vector2(150f, height);
    return done;
  }

  protected void Appear() => _stage!.Visible = true;

  public void Close() {
    if (!IsUp) return;
    Vanish();
    Closed?.Invoke();
  }

  /// <summary>Whatever it listens to has to be let go, also when the whole screen goes away below it.</summary>
  public override void _ExitTree() {
    if (IsUp) Vanish();
  }

  private void Vanish() {
    _stage!.Visible = false;
    OnVanished();
  }

  /// <summary>What has to be put away with it.</summary>
  protected virtual void OnVanished() { }

  public sealed override void _Input(InputEvent @event) {
    if (IsUp && @event is InputEventKey { Pressed: true } key && Takes(key)) GetViewport().SetInputAsHandled();
  }

  /// <summary>What a key does while it's open.</summary>
  /// <returns>Whether nobody else has to hear of it.</returns>
  protected virtual bool Takes(InputEventKey key) {
    if (key.Echo || key.Keycode != Key.Escape) return false;
    Close();
    return true;
  }
}
