namespace OpenPolytopia;

using System;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>Makes the noises that go with a match, as long as anybody can listen to them, and shakes the table when something heavy comes down on it.</summary>
internal sealed class Foley {
  /// <summary>What the bellflowers over a ruin are tuned to.</summary>
  private static readonly float[] _notes = [0.75f, 0.84375f, 1f, 1.125f, 1.265625f, 1.5f, 1.6875f];

  /// <summary>Whether it goes by too fast to be listened to.</summary>
  public bool IsSilent { get; set; }
  private SoundManager? Sounds => IsSilent ? null : SoundManager.Instance;

  /// <summary>A blow that makes the table tremble: how much, and for how long.</summary>
  public event Action<float, float>? OnShake;

  // What happens on the board ----------------------------------------------------------------------------------------------------------

  public void Hear(Noise noise, float value) {
    switch (noise) {
      case Noise.Splash or Noise.Plunge: Sounds?.PlaySplash(); break;
      case Noise.Crack:
        Sounds?.PlayGlass(0.8f, 0.8f);
        OnShake?.Invoke(0.05f, 0.14f);
        break;
      case Noise.Frost: Sounds?.PlayGlass(0.32f, 1.35f); break;
      case Noise.Hammer: Sounds?.PlayBuild(); break;
      case Noise.Knock: Sounds?.PlayKnock(value); break;
      case Noise.Bang:
        Sounds?.PlayKnock(1f, 0.55f);
        Sounds?.PlayTinkle(0.4f, 1.6f);
        OnShake?.Invoke(0.07f, 0.16f);
        break;
      case Noise.Sprout: Sounds?.PlayRustle(1f); break;
      // The more of them there are, the happier it sounds.
      case Noise.MovedIn: Sounds?.PlayKnock(0.5f, 1.2f + (0.10f * Math.Min(value, 8f))); break;
      // Too far away to hear more than that.
      case Noise.Smoke: Sounds?.PlayFarBattle(); break;
      case Noise.Bell: Sounds?.PlayTinkle(0.34f, _notes[(int)value % _notes.Length]); break;
    }
  }

  // What the pieces do ---------------------------------------------------------------------------------------------------------------------

  /// <summary>A piece goes somewhere.</summary>
  /// <param name="swims">Whether that's through the water.</param>
  public void March(bool swims) {
    if (swims) Sounds?.PlaySplash();
    else Sounds?.PlayMove();
  }

  public void Train() => Sounds?.PlayTrain();
  /// <summary>A blow that hurts, one that only leaves a puddle, a song that makes somebody change their mind, and the end of somebody.</summary>
  public void Hit() => Sounds?.PlayAttack();
  public void Drench() => Sounds?.PlaySplash();
  public void Convert() => Sounds?.PlayConvert();
  public void Fall() {
    Sounds?.PlayKill();
    OnShake?.Invoke(0.09f, 0.18f);
  }

  // What somebody does -----------------------------------------------------------------------------------------------------------------

  /// <summary>Water splashes, ice breaks, plants rustle, and everything else is done with a hammer.</summary>
  public void Do(TileActionKind action) {
    switch (action) {
      case TileActionKind.Disembark or TileActionKind.HarvestStarfish: Sounds?.PlaySplash(); break;
      // The water makes its own noise, when it gets there.
      case TileActionKind.Flood or TileActionKind.Drain: Sounds?.PlayMove(); break;
      // It cracks when somebody comes down on it, and not before.
      case TileActionKind.BreakIce: break;
      case TileActionKind.FreezeArea: Sounds?.PlayGlass(0.8f, 0.8f); break;
      case TileActionKind.GrowForest or TileActionKind.Fertilize or TileActionKind.Decompose: Sounds?.PlayRustle(1f); break;
      case TileActionKind.Explode:
        Sounds?.PlayBuild();
        OnShake?.Invoke(0.08f, 0.16f);
        break;
      default: Sounds?.PlayBuild(); break;
    }
  }

  /// <summary>Something is picked, hunted or built where nobody sees it going up.</summary>
  public void Build(BuildingType what) {
    switch (what) {
      case BuildingType.Fruit or BuildingType.Hunting: Sounds?.PlayRustle(1f); break;
      case BuildingType.Fishing or BuildingType.Algae: Sounds?.PlaySplash(); break;
      default: Sounds?.PlayBuild(); break;
    }
  }

  public void Agree(DiplomacyAction action) {
    switch (action) {
      case DiplomacyAction.EstablishEmbassy or DiplomacyAction.AcceptPeace: Sounds?.PlayTech(); break;
      case DiplomacyAction.BreakPeace: Sounds?.PlayError(); break;
      default: Sounds?.PlayClick(); break;
    }
  }

  public void Learn() => Sounds?.PlayTech();
  public void Conquer() {
    Sounds?.PlayCapture();
    OnShake?.Invoke(0.11f, 0.22f);
  }
  /// <summary>It's the player's turn.</summary>
  public void Call() => Sounds?.PlayYourTurn();

  // What becomes of it -----------------------------------------------------------------------------------------------------------------

  /// <summary>Something has become better than it was.</summary>
  public void Rise() => Sounds?.PlayLevelUp();
  /// <summary>Something old has come to light.</summary>
  public void Discover() => Sounds?.PlayRuin();
  public void DropParcel() => Sounds?.PlayKnock(1f, 0.7f);
}
