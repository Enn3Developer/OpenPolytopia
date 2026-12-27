namespace OpenPolytopia;

using System;
using Godot;

/// <summary>
/// All the sound effects: short recordings of wood, paper, water and a few musicians, made with <c>tools/TuneForge</c> and
/// played through a few players on the bus of the effects. It is always in the tree, so that menus have sounds too, see
/// <c>project.godot</c>.
/// </summary>
public partial class SoundManager : Node {
  public static SoundManager? Instance { get; private set; }

  private const string FOLDER = "res://assets/sounds/";
  private const int POOL_SIZE = 8;

  private static readonly StringName _bus = "Effects";

  /// <summary>Everything that can be heard. The files have the same names, in snake case.</summary>
  internal enum SoundClip {
    Click,
    Knock,
    Select,
    Move,
    Splash,
    Attack,
    Kill,
    Convert,
    Build,
    Train,
    Tech,
    Capture,
    LevelUp,
    Ruin,
    YourTurn,
    Error,
    Victory,
    Defeat,
    Clink,
    Glass,
    Tinkle,
    Rustle,
    Card,
    Page,
    Book,
    Shut,
    Match,
    Breath,
    Ring,
    Purr,
    Needle,
    Crank,
  }

  private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[POOL_SIZE];
  private readonly Random _random = new();
  private readonly AudioStream[][] _takes = new AudioStream[Enum.GetValues<SoundClip>().Length][];
  private readonly int[] _lastTakes = new int[Enum.GetValues<SoundClip>().Length];

  private int _nextPlayerIndex;

  /// <summary>How many times a sound was recorded: what is heard often is never twice the same.</summary>
  internal static int TakesOf(SoundClip clip) => clip switch {
    SoundClip.Click or SoundClip.Knock or SoundClip.Move or SoundClip.Attack or SoundClip.Splash or SoundClip.Page => 4,
    SoundClip.Select or SoundClip.Kill or SoundClip.Build or SoundClip.YourTurn or SoundClip.Clink or SoundClip.Glass or SoundClip.Tinkle or SoundClip.Rustle or SoundClip.Card or SoundClip.Book => 3,
    SoundClip.Train or SoundClip.Tech or SoundClip.LevelUp or SoundClip.Error or SoundClip.Match or SoundClip.Breath or SoundClip.Purr or SoundClip.Needle => 2,
    _ => 1,
  };

  /// <param name="clip">What is heard.</param>
  /// <param name="take">Which of its takes, counting from 0.</param>
  internal static string PathOf(SoundClip clip, int take) =>
    $"{FOLDER}{clip.ToString().ToSnakeCase()}{(TakesOf(clip) > 1 ? $"_{take + 1}" : "")}.wav";

  public override void _EnterTree() => Instance ??= this;

  public override void _Ready() {
    for (var i = 0; i < POOL_SIZE; i++) AddChild(_players[i] = new AudioStreamPlayer { Bus = _bus });
    foreach (var clip in Enum.GetValues<SoundClip>()) {
      var takes = _takes[(int)clip] = new AudioStream[TakesOf(clip)];
      for (var take = 0; take < takes.Length; take++) takes[take] = GD.Load<AudioStream>(PathOf(clip, take));
    }
  }

  public override void _ExitTree() {
    if (Instance == this) Instance = null;
  }

  /// <summary>Plays a fingertip on a small piece of wood: a button.</summary>
  public void PlayClick() => PlayClip(SoundClip.Click, 0.025f);

  /// <summary>Plays wood that falls on wood, from 1 for a good knock to almost nothing. The smaller it is, the higher.</summary>
  public void PlayKnock(float strength, float pitch = 1f) => PlayClip(SoundClip.Knock, pitch == 1f ? 0.06f : 0.01f, Mathf.LinearToDb(strength), pitch);

  /// <summary>Plays china that touches wood, from 1 to almost nothing. The smaller it is, the higher.</summary>
  public void PlayClink(float strength, float pitch = 1f) => PlayClip(SoundClip.Clink, 0.03f, Mathf.LinearToDb(strength), pitch);

  /// <summary>Plays two glasses that touch, or two baubles when they are small, from 1 to almost nothing.</summary>
  public void PlayGlass(float strength, float pitch = 1f) => PlayClip(SoundClip.Glass, 0.02f, Mathf.LinearToDb(strength), pitch);

  /// <summary>Plays a medal that touches something, from 1 to almost nothing.</summary>
  public void PlayTinkle(float strength, float pitch = 1f) => PlayClip(SoundClip.Tinkle, pitch == 1f ? 0.04f : 0f, Mathf.LinearToDb(strength), pitch);

  /// <summary>Plays paper, straw or needles that are moved, from 1 to almost nothing.</summary>
  public void PlayRustle(float strength) => PlayClip(SoundClip.Rustle, 0.05f, Mathf.LinearToDb(strength));

  /// <summary>Plays a card that is taken from the deck, and lands a bit more than half a second later.</summary>
  public void PlayCard() => PlayClip(SoundClip.Card, 0.02f);

  /// <summary>Plays a sheet of paper that is turned over and falls on the others, from 1 to almost nothing.</summary>
  public void PlayPage(float strength = 1f) => PlayClip(SoundClip.Page, 0.03f, Mathf.LinearToDb(strength));

  /// <summary>Plays a book, or anything with that many pages, that is put on the table, from 1 to almost nothing.</summary>
  public void PlayBook(float strength = 1f) => PlayClip(SoundClip.Book, 0.04f, Mathf.LinearToDb(strength));

  /// <summary>Plays a book that is closed.</summary>
  public void PlayShut() => PlayClip(SoundClip.Shut, 0.04f);

  /// <summary>Plays a match that is struck.</summary>
  public void PlayMatch() => PlayClip(SoundClip.Match, 0.04f);

  /// <summary>Plays a breath that puts out a flame.</summary>
  public void PlayBreath() => PlayClip(SoundClip.Breath, 0.06f);

  /// <summary>Plays the two bells of an alarm clock.</summary>
  public void PlayRing() => PlayClip(SoundClip.Ring, 0f, -5f);

  /// <summary>Plays a cat that is content with the way things are going.</summary>
  public void PlayPurr() => PlayClip(SoundClip.Purr, 0.05f, -4f);

  /// <summary>Plays the needle that comes down on a record.</summary>
  public void PlayNeedle() => PlayClip(SoundClip.Needle, 0.03f, -4f);

  /// <summary>Plays somebody who winds up the gramophone.</summary>
  public void PlayCrank() => PlayClip(SoundClip.Crank, 0.04f, -4f);

  /// <summary>Plays a finger on a piece, and the piece that comes up.</summary>
  public void PlaySelect() => PlayClip(SoundClip.Select, 0.0f);

  /// <summary>Plays a piece that hops from a tile to the next.</summary>
  public void PlayMove() => PlayClip(SoundClip.Move, 0.03f);

  /// <summary>Plays something that falls in the water.</summary>
  public void PlaySplash() => PlayClip(SoundClip.Splash, 0.03f);

  /// <summary>Plays a piece that hits another one.</summary>
  public void PlayAttack() => PlayClip(SoundClip.Attack, 0.025f);

  /// <summary>Plays blows that fall at the other end of the map.</summary>
  public void PlayFarBattle() => PlayClip(SoundClip.Attack, 0.03f, -15f, 0.62f);

  /// <summary>Plays a blow, and the piece that falls over because of it.</summary>
  public void PlayKill() => PlayClip(SoundClip.Kill, 0.0f);

  /// <summary>Plays a harp that makes somebody change their mind.</summary>
  public void PlayConvert() => PlayClip(SoundClip.Convert, 0.0f);

  /// <summary>Plays three blows of a hammer on a nail.</summary>
  public void PlayBuild() => PlayClip(SoundClip.Build, 0.02f);

  /// <summary>Plays a new piece that comes down on the board, and the drum that greets it.</summary>
  public void PlayTrain() => PlayClip(SoundClip.Train, 0.0f);

  /// <summary>Plays an idea: a guitar that gets there one note at a time.</summary>
  public void PlayTech() => PlayClip(SoundClip.Tech, 0.0f);

  /// <summary>Plays drums and all the strings of a guitar: a city has been taken.</summary>
  public void PlayCapture() => PlayClip(SoundClip.Capture, 0.0f);

  /// <summary>Plays steps up a marimba: something has grown.</summary>
  public void PlayLevelUp() => PlayClip(SoundClip.LevelUp, 0.0f);

  /// <summary>Plays a stone that is moved, and something that glitters behind it.</summary>
  public void PlayRuin() => PlayClip(SoundClip.Ruin, 0.0f);

  /// <summary>Plays two notes that call whoever has to play.</summary>
  public void PlayYourTurn() => PlayClip(SoundClip.YourTurn, 0.0f);

  /// <summary>Plays two dull knocks, the second one lower: no.</summary>
  public void PlayError() => PlayClip(SoundClip.Error, 0.0f);

  /// <summary>Plays short, short, long, with everybody at the table, for who has won.</summary>
  public void PlayVictory() => PlayClip(SoundClip.Victory, 0.0f);

  /// <summary>Plays three notes that go down and a king that tips over, for who hasn't.</summary>
  public void PlayDefeat() => PlayClip(SoundClip.Defeat, 0.0f);

  private void PlayClip(SoundClip clip, float pitchJitter, float volume = 0f, float pitch = 1f) {
    // The first free player, or the one that has been busy for longer.
    var chosen = _nextPlayerIndex;
    for (var i = 0; i < POOL_SIZE; i++) {
      var candidate = (_nextPlayerIndex + i) % POOL_SIZE;
      if (_players[candidate].Playing) continue;
      chosen = candidate;
      break;
    }
    _nextPlayerIndex = (chosen + 1) % POOL_SIZE;

    var player = _players[chosen];
    player.Stream = Choose(clip);
    player.VolumeDb = volume;
    player.PitchScale = pitch * (1f + (((_random.NextSingle() * 2f) - 1f) * pitchJitter));
    player.Play();
  }

  /// <summary>One of the takes, but never the same one twice in a row.</summary>
  private AudioStream Choose(SoundClip clip) {
    var (takes, last) = (_takes[(int)clip], _lastTakes[(int)clip]);
    if (takes.Length > 1) last = (last + 1 + _random.Next(takes.Length - 1)) % takes.Length;
    return takes[_lastTakes[(int)clip] = last];
  }
}
