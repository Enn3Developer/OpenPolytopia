namespace OpenPolytopia;

using System;
using System.Linq;
using System.Threading.Tasks;
using Common;
using Godot;

/// <summary>Node wrapper around <see cref="Common.TerrainGeneration"/> for scene-based map generation.</summary>
[GlobalClass]
public partial class TerrainGenerationNode : Node {
  [Signal] public delegate void MapGeneratedEventHandler();

  [Export(PropertyHint.Range, "4,64,1")] public int GridSize { get; set; } = 16;
  [Export] public int Seed { get; set; }
  [Export(PropertyHint.Range, "0,1,0.01")] public float InitialLand { get; set; } = 0.5f;
  [Export(PropertyHint.Range, "0,8,1")] public int Smoothing { get; set; } = 3;
  [Export(PropertyHint.Range, "3,6,1")] public int Relief { get; set; } = 4;
  [Export(PropertyHint.Range, "0,1,0.01")] public float WaterRate { get; set; } = 0.05f;
  [Export] public int[] PlayerTribes { get; set; } = [(int)TribeType.Imperius, (int)TribeType.Bardur];
  [Export] public bool GenerateOnReady { get; set; } = true;

  public Grid? Grid { get; private set; }
  public CityManager? CityManager { get; private set; }
  public Player[]? Players { get; private set; }
  public TribeManager TribeManager { get; set; } = new();
  private Task? _generation;

  public override void _Ready() {
    if (GenerateOnReady) _ = GenerateAndReportAsync();
  }

  /// <summary>Generates a new map with the current parameters, chaining after any in-flight generation.</summary>
  public async Task GenerateMapAsync() {
    var current = GenerateAfterAsync(_generation);
    _generation = current;
    try { await current; }
    finally { if (_generation == current) _generation = null; }
  }

  private async Task GenerateAfterAsync(Task? previous) {
    if (previous != null) {
      try { await previous; }
      catch (Exception) { }
    }
    if (TribeManager.Tribes.Count == 0) {
      if (EmbeddedResources.LoadTribes() is { } tribes) TribeManager.RegisterTribes(tribes);
      else GD.PushWarning("no tribes data found; terrain generation will use the base rates");
    }

    var players = PlayerTribes.Select((tribe, i) => new Player((TribeType)tribe, i + 1)).ToArray();
    var grid = new Grid((uint)Math.Max(GridSize, 1));
    var cityManager = new CityManager(grid);
    await new TerrainGeneration(grid, cityManager, TribeManager, players, Seed == 0 ? null : Seed) {
      InitialLand = InitialLand, Smoothing = Smoothing, Relief = Relief, WaterRate = WaterRate
    }.GenerateMapAsync();

    Players = players;
    Grid = grid;
    CityManager = cityManager;
    EmitSignal(SignalName.MapGenerated);
  }

  private async Task GenerateAndReportAsync() {
    try { await GenerateMapAsync(); }
    catch (Exception e) { GD.PushError($"terrain generation failed: {e}"); }
  }
}
