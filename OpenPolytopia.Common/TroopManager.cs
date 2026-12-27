namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Godot;

/// <summary>Who stands where on a board, one at most on every tile.</summary>
/// <param name="size">How many tiles the board has on each side.</param>
/// <param name="catalog">The kinds of units that there are.</param>
public class TroopManager(uint size, TroopCatalog catalog) {
  /// <summary>The extra health of a veteran.</summary>
  public const uint VETERAN_HP = 5;

  private readonly TroopData[] _grid = new TroopData[size * size];

  public uint Size => size;
  public TroopCatalog Catalog => catalog;

  public TroopData this[Vector2I position] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _grid[GridPositionToIndex(position)];
  }

  public TroopData this[uint index] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => _grid[index];
  }

  public Troop this[TroopType type] {
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    get => catalog[type];
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint GridPositionToIndex(Vector2I position) => (uint)((position.Y * size) + position.X);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public uint GridPositionToIndex(int x, int y) => (uint)((y * size) + x);

  /// <inheritdoc cref="TroopCatalog.Contains"/>
  public bool IsRegistered(TroopType type) => catalog.Contains(type);

  public void SpawnTroop(Vector2I position, uint player, uint city, TroopType type) {
    var index = GridPositionToIndex(position);
    if (_grid[index].IsValid())
      throw new ArgumentException("position argument isn't valid because there already is a troop there", nameof(position));
    _grid[index] = new TroopData { Type = type, Hp = catalog[type].MaxHp, Player = player, City = city };
  }

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public TroopData DeleteTroop(Vector2I position) {
    var index = GridPositionToIndex(position);
    var troop = _grid[index];
    _grid[index].Delete();
    return troop;
  }

  /// <summary>Only the piece itself: what else there is to a troop is up to the <see cref="Gameplay.Board"/>.</summary>
  public void MoveTroop(Vector2I originalPosition, Vector2I newPosition) {
    var newIndex = GridPositionToIndex(newPosition);
    if (_grid[newIndex].IsValid())
      throw new ArgumentException("newPosition argument isn't valid because there already is a troop there", nameof(newPosition));
    _grid[newIndex] = DeleteTroop(originalPosition);
  }

  /// <summary>The most health that a troop can have, or whoever is on board of it.</summary>
  public uint MaxHpOf(TroopData troop, TroopType? passenger = null) =>
    catalog[passenger ?? troop.Type].MaxHp + (troop.Veteran ? VETERAN_HP : 0u);

  /// <summary>Makes a veteran out of a troop: more health, and all of it back.</summary>
  public void SetVeteran(Vector2I position) {
    var index = GridPositionToIndex(position);
    if (!_grid[index].IsValid()) return;
    _grid[index].Veteran = true;
    _grid[index].Hp = MaxHpOf(_grid[index]);
  }

  /// <inheritdoc cref="TroopCatalog.VariantFor"/>
  public TroopType VariantFor(TribeType tribe, TroopType type) => catalog.VariantFor(tribe, type);

  /// <inheritdoc cref="TroopCatalog.BelongsTo"/>
  public bool BelongsTo(TribeType tribe, TroopType type) => catalog.BelongsTo(tribe, type);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyTroop(Vector2I position, ActionRef<TroopData> callback) =>
    callback(ref _grid[GridPositionToIndex(position)]);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void ModifyTroop(uint index, ActionRef<TroopData> callback) => callback(ref _grid[index]);

  [MethodImpl(MethodImplOptions.AggressiveInlining)]
  public void SetRaw(uint index, uint raw) => _grid[index].Raw = raw;

  public IEnumerable<(uint Index, TroopData Troop)> Troops() {
    for (var index = 0u; index < _grid.Length; index++) {
      if (_grid[index].IsValid()) yield return (index, _grid[index]);
    }
  }
}
