namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.Json.Serialization;

/// <summary>Immutable shape of a tech tree shared across players.</summary>
public class TechTreeDefinition {
  private readonly Dictionary<BranchType, ReadOnlyCollection<string>> _branches;
  private readonly Dictionary<string, string> _variants;

  public IReadOnlyList<string> this[BranchType branch] =>
    _branches.TryGetValue(branch, out var nodes)
      ? nodes
      : throw new ArgumentOutOfRangeException(nameof(branch), branch, "branch is invalid");

  private TechTreeDefinition(Dictionary<BranchType, string[]> branches, Dictionary<string, string>? variants = null) {
    _branches = branches.ToDictionary(b => b.Key, b => Array.AsReadOnly(b.Value));
    _variants = variants ?? [];
  }

  /// <summary>
  /// The node that does the job of <paramref name="id"/> in this tree: itself, or what a tribe has in its place.
  /// </summary>
  public string Resolve(string id) => _variants.GetValueOrDefault(id, id);

  /// <summary>What everybody else has in the place of a node of this tree: the same node, unless a tribe has put its own there.</summary>
  public string OriginalOf(string id) => _variants.FirstOrDefault(variant => variant.Value == id).Key ?? id;

  public bool Contains(string id) => _branches.Values.Any(nodes => nodes.Contains(id));

  public static TechTreeDefinition FromSerializedData(TechTreeSerializedData data) {
    ArgumentNullException.ThrowIfNull(data);
    ArgumentNullException.ThrowIfNull(data.Branches);

    var branches = new Dictionary<BranchType, string[]>(data.Branches.Count);
    foreach (var branch in data.Branches) {
      ArgumentNullException.ThrowIfNull(branch);
      if (!Enum.IsDefined(branch.Type))
        throw new ArgumentException($"branch {branch.Type} isn't a valid branch", nameof(data));
      ArgumentNullException.ThrowIfNull(branch.Nodes);
      if (branch.Nodes.Any(string.IsNullOrWhiteSpace))
        throw new ArgumentException($"branch {branch.Type} has a node without an id", nameof(data));
      if (branch.Nodes.Count != SubTreeTech.MAX_NODES)
        throw new ArgumentException(
          $"branch {branch.Type} has {branch.Nodes.Count} nodes; every branch needs exactly {SubTreeTech.MAX_NODES} nodes",
          nameof(data));
      if (!branches.TryAdd(branch.Type, [.. branch.Nodes]))
        throw new ArgumentException($"branch {branch.Type} is declared more than once", nameof(data));
    }

    foreach (var branch in Enum.GetValues<BranchType>()) {
      if (!branches.ContainsKey(branch))
        throw new ArgumentException($"branch {branch} is missing", nameof(data));
    }

    var duplicate = branches.Values.SelectMany(n => n).GroupBy(id => id).FirstOrDefault(g => g.Count() > 1);
    if (duplicate != null)
      throw new ArgumentException($"node {duplicate.Key} is declared more than once", nameof(data));

    return new TechTreeDefinition(branches);
  }

  public TechTreeDefinition Override(IEnumerable<TechOverride> overrides) {
    ArgumentNullException.ThrowIfNull(overrides);

    var branches = _branches.ToDictionary(b => b.Key, b => b.Value.ToArray());
    var variants = new Dictionary<string, string>(_variants);
    foreach (var o in overrides) {
      ArgumentNullException.ThrowIfNull(o, nameof(overrides));
      if (string.IsNullOrWhiteSpace(o.Replaces))
        throw new ArgumentException($"the override with id {o.Id} doesn't replace anything", nameof(overrides));
      if (string.IsNullOrWhiteSpace(o.Id))
        throw new ArgumentException($"the override of {o.Replaces} doesn't have an id", nameof(overrides));

      var (branch, index) = Find(branches, o.Replaces) ??
                            throw new ArgumentException($"node {o.Replaces} isn't in the tree", nameof(overrides));
      if (o.Id != o.Replaces && Find(branches, o.Id) != null)
        throw new ArgumentException($"node {o.Id} is already in the tree", nameof(overrides));
      branches[branch][index] = o.Id;
      if (o.Id != o.Replaces) variants[o.Replaces] = o.Id;
    }

    return new TechTreeDefinition(branches, variants);
  }

  /// <summary>The tree as a tribe sees it, with its own nodes in place.</summary>
  public TechTreeDefinition ForTribe(Tribe? tribe) =>
    tribe?.TechOverrides is { Count: > 0 } overrides ? Override(overrides) : this;

  public TechTree CreateTechTree(Tribe? tribe = null) {
    if (tribe == null) return new TechTree(this);
    var definition = ForTribe(tribe);
    var techTree = new TechTree(definition);
    if (tribe.StartingBranch is not { } branch) return techTree;
    var start = definition.Resolve(tribe.StartingTech ?? this[branch][0]);
    if (!techTree[branch].Research(start))
      throw new ArgumentException($"{start} isn't in the {branch} branch", nameof(tribe));
    return techTree;
  }

  private static (BranchType, int)? Find(Dictionary<BranchType, string[]> branches, string id) {
    foreach (var (branch, nodes) in branches) {
      var index = Array.IndexOf(nodes, id);
      if (index != -1) return (branch, index);
    }
    return null;
  }
}

/// <summary>Per-player tech tree tracking researched state.</summary>
public class TechTree {
  private readonly Dictionary<BranchType, SubTreeTech> _branches;
  /// <summary>The same nodes by their names: the rules ask for them all the time.</summary>
  private readonly Dictionary<string, NodeTech> _nodes;

  public TechTreeDefinition Definition { get; }

  public SubTreeTech this[BranchType branch] =>
    _branches.TryGetValue(branch, out var subTree)
      ? subTree
      : throw new ArgumentOutOfRangeException(nameof(branch), branch, "branch is invalid");

  public TechTree(TechTreeDefinition definition) {
    ArgumentNullException.ThrowIfNull(definition);
    Definition = definition;
    _branches = Enum.GetValues<BranchType>().ToDictionary(b => b, b => new SubTreeTech(definition[b]));
    _nodes = _branches.Values.SelectMany(branch => branch.Nodes).ToDictionary(node => node.Id);
  }

  public NodeTech? Find(string id) => _nodes.GetValueOrDefault(id);
  public bool HasResearched(string id) => Find(id)?.Researched ?? false;
  /// <summary>Whether what <paramref name="id"/> gives is available, through that node or the tribe's own version.</summary>
  public bool Unlocks(string id) => HasResearched(id) || HasResearched(Definition.Resolve(id));
  public bool CanResearch(string id) => _branches.Values.Any(b => b.CanResearch(id));
  /// <summary>Whether knowledge comes a third cheaper.</summary>
  public bool HasLiteracy => Unlocks(TechIds.PHILOSOPHY);
  public uint? ComputeCost(string id, uint cities) {
    var cost = _branches.Values.Select(b => b.ComputeCost(id, cities)).FirstOrDefault(c => c != null);
    return HasLiteracy ? ((cost * 2) + 2) / 3 : cost;
  }
  public bool Research(string id) => _branches.Values.Any(b => b.Research(id));
  /// <summary>One for every technology that grows by itself, two or three for those that need others first.</summary>
  public int Depth => _branches.Values.Sum(branch => branch.Nodes.Where(node => node.Researched).Sum(node => (int)node.Tier + 1));
  public IEnumerable<string> ResearchedIds() =>
    Enum.GetValues<BranchType>().SelectMany(b => this[b].Nodes).Where(n => n.Researched).Select(n => n.Id);
}

public static class TechIds {
  public const string CLIMBING = "climbing";
  public const string MEDITATION = "meditation";
  public const string PHILOSOPHY = "philosophy";
  public const string SMITHERY = "smithery";
  public const string FISHING = "fishing";
  public const string SAILING = "sailing";
  public const string RAMMING = "ramming";
  public const string NAVIGATION = "navigation";
  public const string AQUATISM = "aquatism";
  public const string HUNTING = "hunting";
  public const string ARCHERY = "archery";
  public const string FORESTRY = "forestry";
  public const string SPIRITUALISM = "spiritualism";
  public const string FREE_SPIRIT = "free_spirit";
  public const string TRADE = "trade";
  public const string CHIVALRY = "chivalry";
  public const string CONSTRUCTION = "construction";
  public const string DIPLOMACY = "diplomacy";
  public const string FARMING = "farming";

  public const string ORGANIZATION = "organization";
  public const string ROADS = "roads";
  public const string RIDING = "riding";
  public const string MATHEMATICS = "mathematics";
  public const string MINING = "mining";
  public const string STRATEGY = "strategy";

  /// <summary>What Elyrion do in the place of hunting.</summary>
  public const string FOREST_MAGIC = "forest_magic";
}

[JsonConverter(typeof(CamelCaseEnumConverter<BranchType>))]
public enum BranchType {
  [EnumMember(Value = "climbing")] Climbing,
  [EnumMember(Value = "fishing")] Fishing,
  [EnumMember(Value = "hunting")] Hunting,
  [EnumMember(Value = "riding")] Riding,
  [EnumMember(Value = "organization")] Organization,
}

public class TechOverride {
  public required string Replaces { get; init; }
  public required string Id { get; init; }
}

/// <summary>A single 5-node tech branch (slot 0: tier 0; slots 1-2: tier 1; slots 3-4: tier 2).</summary>
public class SubTreeTech {
  public const int MAX_NODES = 5;
  private readonly NodeTech[] _nodes;

  public IReadOnlyList<NodeTech> Nodes => _nodes;
  public NodeTech? this[string id] => Array.Find(_nodes, node => node.Id == id);

  public SubTreeTech(IReadOnlyList<string> ids) {
    ArgumentNullException.ThrowIfNull(ids);
    if (ids.Count != MAX_NODES)
      throw new ArgumentException($"a branch needs exactly {MAX_NODES} nodes, got {ids.Count}", nameof(ids));
    if (ids.Any(string.IsNullOrWhiteSpace))
      throw new ArgumentException("a branch can't have a node without an id", nameof(ids));
    if (ids.Distinct().Count() != ids.Count)
      throw new ArgumentException("a branch can't have the same node id twice", nameof(ids));
    _nodes = [.. ids.Select((id, index) => new NodeTech { Id = id, Tier = TierOf(index) })];
  }

  public static uint TierOf(int index) => index switch {
    0 => 0,
    1 or 2 => 1,
    3 or 4 => 2,
    _ => throw new ArgumentOutOfRangeException(nameof(index), index, $"index must be between 0 and {MAX_NODES - 1}"),
  };

  public static int ParentOf(int index) => index switch {
    0 => -1,
    1 or 2 => 0,
    3 => 1,
    4 => 2,
    _ => throw new ArgumentOutOfRangeException(nameof(index), index, $"index must be between 0 and {MAX_NODES - 1}"),
  };

  public bool HasResearched(string id) => this[id]?.Researched ?? false;
  public uint? ComputeCost(string id, uint cities) => this[id] is { } node ? (cities * (node.Tier + 1)) + 4 : null;
  public int IndexOf(string id) => Array.FindIndex(_nodes, node => node.Id == id);

  public bool Research(string id) {
    if (this[id] is not { } tech) return false;
    tech.Researched = true;
    return true;
  }

  /// <summary>
  /// Whether somebody can learn a technology now: a branch is climbed one step after the other, and whoever starts from the top
  /// may just as well climb down.
  /// </summary>
  public bool CanResearch(string id) {
    var index = IndexOf(id);
    if (index == -1 || _nodes[index].Researched) return false;
    var parent = ParentOf(index);
    return parent == -1 || _nodes[parent].Researched ||
           Array.Exists(_nodes, node => node.Researched && ParentOf(IndexOf(node.Id)) == index);
  }
}

public class NodeTech {
  public bool Researched { get; internal set; }
  public required string Id { get; init; }
  public uint Tier { get; internal init; }
}

public class BranchSerializedData {
  public required BranchType Type { get; init; }
  public required List<string> Nodes { get; init; }
}

public class TechTreeSerializedData {
  public required List<BranchSerializedData> Branches { get; init; }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(TechOverride))]
[JsonSerializable(typeof(BranchSerializedData))]
[JsonSerializable(typeof(TechTreeSerializedData))]
public partial class TechTreeGenerationContext : JsonSerializerContext;
