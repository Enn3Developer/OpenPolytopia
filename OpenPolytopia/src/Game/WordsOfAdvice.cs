namespace OpenPolytopia;

using System;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;
using OpenPolytopia.Common.Network.Packets;

/// <summary>How a bot tells what it would do in the place of the player.</summary>
public static class WordsOfAdvice {
  public static string For(ClientGameState state, AdvicePacket advice) {
    var (from, to) = (advice.From, advice.To);
    return advice.Advice switch {
      Advice.Move => Any($"I'd send {The(state, from)} over there.", $"{Capital(Your(state, from))} looks bored. Try that tile.", $"{Capital(The(state, from))}. There. Trust me."),
      Advice.Attack when !state.IsInside(to) || !state.Troops[to].IsValid() => $"Tell {Your(state, from)} to spit over there. A puddle in the right place is worth a road.",
      Advice.Attack => Any($"Hit {The(state, to)} with {Your(state, from)}, before it has the same idea.", $"Somebody has to stop {The(state, to)}. Send {Your(state, from)}."),
      Advice.Train => Any($"{Place(state, to)} could use a new {Unit(advice)}.", $"Train a new {Unit(advice)} in {Place(state, to)}. You'll need it."),
      Advice.Build => Build((BuildingType)advice.Subject),
      Advice.Capture when state.GetCityAt(to) is { Owner: > 0 } => $"{state.CityNameAt(to)} isn't going to take itself.",
      Advice.Capture => $"{Capital(Your(state, from))} is standing on a village. What are you waiting for?",
      Advice.Research => Any($"If I were you I'd learn {TechCatalog.TechDisplayName(advice.Tech)}.", $"{TechCatalog.TechDisplayName(advice.Tech)}. Everybody needs it, sooner or later."),
      Advice.Reward => $"{Place(state, to)} has grown, and wants to give you something. I'd take the {(advice.Subject == 0 ? "first" : "second")} gift.",
      Advice.Act => Act(state, from, (TileActionKind)advice.Subject),
      Advice.Diplomacy => Diplomacy(state.GetPlayer(advice.Target)?.Name ?? "them", (DiplomacyAction)advice.Subject),
      _ => Any("Nothing left that is worth doing. End your turn.", "Enough for today. Pass it on."),
    };
  }

  private static string Build(BuildingType building) {
    var name = TechCatalog.BuildingDisplayName(building);
    return building switch {
      BuildingType.Fruit => Any("Pick that fruit before it goes bad.", "Fruit makes a city grow. Pick it."),
      BuildingType.Hunting => Any("Dinner is walking around right there. Hunt it.", "Hunt that animal: your city is hungry."),
      BuildingType.Fishing => Any("The fish are biting right there.", "Fish for dinner? Right there."),
      BuildingType.Algae or BuildingType.Fungi or BuildingType.Mycelium => $"I'd grow some {name.ToLowerInvariant()} there.",
      BuildingType.AltarOfPeace or BuildingType.EmperorsTomb or BuildingType.EyeOfGod or BuildingType.GateOfPower or BuildingType.GrandBazaar or BuildingType.ParkOfFortune or BuildingType.TowerOfWisdom or BuildingType.CultOfCiru =>
        $"You've earned the {name}. Build it there, where everybody can see it!",
      _ => Any($"{Capital(A(name))} would look good right there.", $"Put {A(name)} there, and thank me later."),
    };
  }

  private static string Act(ClientGameState state, Vector2I at, TileActionKind action) => action switch {
    TileActionKind.Recover => $"{Capital(Your(state, at))} needs a rest. Let it recover.",
    TileActionKind.Promote => $"Three kills! Make a veteran out of {Your(state, at)}.",
    TileActionKind.HealOthers => $"Let {Your(state, at)} take care of the others.",
    TileActionKind.Swarm => $"{Capital(Your(state, at))} can boost the others. Do it before they leave.",
    TileActionKind.ExamineRuin => $"There is a {(Construction.IsParcel(state, at) ? "parcel" : "ruin")} under {Your(state, at)}. Aren't you curious?",
    TileActionKind.HarvestStarfish => "A starfish! Take it, before somebody else does.",
    TileActionKind.Flood => $"Let some water in below {Your(state, at)}. The others will need a towel.",
    TileActionKind.Drain => $"{Capital(Your(state, at))} has wet feet. Get that water out of there.",
    TileActionKind.Disembark => $"{Capital(Your(state, at))} has seen enough of the sea. Let them off.",
    TileActionKind.Fertilize => "That field is asking for crops. Fertilize it.",
    TileActionKind.Decompose => "Nobody needs that any more. Leave it to the microbes, and take the coins.",
    TileActionKind.ClearForest => "Cut that forest down. A coin is a coin.",
    _ => $"\"{TechCatalog.TileActionName(action)}\", right there. That's what I'd do.",
  };

  private static string Diplomacy(string name, DiplomacyAction action) => action switch {
    DiplomacyAction.EstablishEmbassy => $"Open an embassy with {name}. It pays.",
    DiplomacyAction.OfferPeace or DiplomacyAction.AcceptPeace => $"Make peace with {name}. You have enough trouble already.",
    DiplomacyAction.BreakPeace => $"That treaty with {name}? It has had a good life.",
    _ => $"I wouldn't trust {name}.",
  };

  private static string Unit(AdvicePacket advice) => TechCatalog.TroopDisplayName((TroopType)advice.Subject);
  /// <summary>Veterans are called by their name.</summary>
  private static string Call(ClientGameState state, Vector2I pos, string article) =>
    !state.IsInside(pos) || !state.Troops[pos].IsValid() ? $"{article} unit" : state.VeteranNameAt(pos) ?? $"{article} {TechCatalog.TroopDisplayName(state.Troops[pos].Type)}";
  private static string The(ClientGameState state, Vector2I pos) => Call(state, pos, "the");
  private static string Your(ClientGameState state, Vector2I pos) => Call(state, pos, "your");
  private static string Place(ClientGameState state, Vector2I pos) => state.IsInside(pos) ? state.CityNameAt(pos) : "Your city";
  private static string A(string thing) => (thing[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? "an " : "a ") + thing;
  private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
  private static string Any(params string[] words) => words[Random.Shared.Next(words.Length)];
}
