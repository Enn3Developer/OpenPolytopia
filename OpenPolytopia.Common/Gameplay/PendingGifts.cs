namespace OpenPolytopia.Common.Gameplay;

using System.Collections.Generic;
using System.Linq;

/// <summary>
/// The gifts that cities have ready, and that nobody has chosen yet. A city has the next one written on it, where everybody can see it. The
/// ones after that are in here.
/// </summary>
internal sealed class PendingGifts(CityManager cities) {
  private readonly Dictionary<uint, Queue<int>> _later = [];

  public void Add(uint cityId, int level) {
    if (cities[cityId].PendingRewardLevel == 0) {
      cities.ModifyCity(cityId, (ref CityData city) => city.PendingRewardLevel = level);
      return;
    }
    if (!_later.TryGetValue(cityId, out var queue)) _later[cityId] = queue = new Queue<int>();
    queue.Enqueue(level);
  }

  /// <summary>Hands out the next one, and writes the one after it on the city.</summary>
  public int Take(uint cityId) {
    var (level, next) = (cities[cityId].PendingRewardLevel, 0);
    if (_later.TryGetValue(cityId, out var queue)) {
      next = queue.Dequeue();
      if (queue.Count == 0) _later.Remove(cityId);
    }
    cities.ModifyCity(cityId, (ref CityData city) => city.PendingRewardLevel = next);
    return level;
  }

  /// <summary>Whoever takes a city doesn't get what it had for somebody else.</summary>
  public void Forget(uint cityId) {
    _later.Remove(cityId);
    cities.ModifyCity(cityId, (ref CityData city) => city.PendingRewardLevel = 0);
  }

  public Dictionary<uint, int[]>? ToSnapshot() =>
    _later.Count > 0 ? _later.ToDictionary(entry => entry.Key, entry => entry.Value.ToArray()) : null;

  public void Restore(Dictionary<uint, int[]>? saved) {
    foreach (var (cityId, levels) in saved ?? []) {
      var valid = (levels ?? []).Where(level => level is >= CityGifts.FIRST_LEVEL and <= CityGifts.LAST_LEVEL).ToList();
      if (cityId >= 1 && cityId <= cities.Cities.Count && valid.Count > 0) _later[cityId] = new Queue<int>(valid);
    }
  }
}
