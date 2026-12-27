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
      Advice.Move => Any($"I'd park {The(state, from)} on that tile.", $"{Capital(Your(state, from))} is growing roots. Move there.", $"Go there. {Capital(Your(state, from))} has sat here all day."),
      Advice.Attack when !state.IsInside(to) || !state.Troops[to].IsValid() => $"Tell {Your(state, from)} to spit there. Bad manners, yes, yet a good puddle works like a road.",
      Advice.Attack => Any($"Attack {The(state, to)} with {Your(state, from)} now. Second place hurts more.", $"Let {Your(state, from)} strike {The(state, to)} first. Being polite loses pieces.",
        $"Deal with {The(state, to)}. Send {Your(state, from)} to say hello."),
      Advice.Train => Any($"Hire a fresh {Unit(advice)} in {Place(state, to)}.", $"Train a spare {Unit(advice)} in {Place(state, to)}. Trouble walks fast.", $"Get a new {Unit(advice)} in {Place(state, to)}. Peace rarely lasts."),
      Advice.Build => Build((BuildingType)advice.Subject),
      Advice.Capture when state.GetCityAt(to) is { Owner: > 0 } => $"Take {state.CityNameAt(to)}. They did not lock the gate.",
      Advice.Capture => $"Take that village. {Capital(Your(state, from))} is on the square, and nobody is arguing.",
      Advice.Research => Any($"Learn {TechWords.NameOf(advice.Tech)}. Pays for itself.", $"{TechWords.NameOf(advice.Tech)} looks dull until you need it. Learn it now.", $"Read up on {TechWords.NameOf(advice.Tech)}. Saves trouble."),
      Advice.Reward => $"{Place(state, to)} grew. Take the {(advice.Subject == 0 ? "first" : "second")} gift before the council changes its mind.",
      Advice.Act => Act(state, from, (TileActionKind)advice.Subject),
      Advice.Diplomacy => Diplomacy(state.GetPlayer(advice.Target)?.Name ?? "them", (DiplomacyAction)advice.Subject),
      _ => Any("Nothing left worth doing. End your turn and lean back.", "That will do. Let the next one try.", "End your turn. Moving more now would only make it worse."),
    };
  }

  private static string Build(BuildingType building) {
    var name = BuildingWords.NameOf(building);
    return building switch {
      BuildingType.Fruit => Any("Pick that fruit. The birds already saw it.", "Pick that fruit. Jam builds empires."),
      BuildingType.Hunting => Any("Hunt that beast. Supper will not hop into the pot.", "Hunt there. The city is tired of plain bread."),
      BuildingType.Fishing => Any("Fish there. Even a bad net wins here.", "Catch fish there. Soup night."),
      BuildingType.Algae or BuildingType.Fungi or BuildingType.Mycelium => $"Grow {name.ToLowerInvariant()} there. Looks damp.",
      BuildingType.AltarOfPeace or BuildingType.EmperorsTomb or BuildingType.EyeOfGod or BuildingType.GateOfPower or BuildingType.GrandBazaar or BuildingType.ParkOfFortune or BuildingType.TowerOfWisdom or BuildingType.CultOfCiru =>
        $"Build the {name} on that tile. Neighbors ought to know who is winning.",
      _ => Any($"Empty tile. {Capital(A(name))} fixes that nicely.", $"Put {A(name)} there. I win games like this.", $"{Capital(A(name))} fits right there. Tidy choice."),
    };
  }

  private static string Act(ClientGameState state, Vector2I at, TileActionKind action) => action switch {
    TileActionKind.Recover => $"{Capital(Your(state, at))} looks chewed up. Let it rest.",
    TileActionKind.Promote => $"Make {Your(state, at)} a veteran. Three down, still standing.",
    TileActionKind.HealOthers => $"Ask {Your(state, at)} to heal the others. Free clinic.",
    TileActionKind.Swarm => $"{Capital(Your(state, at))} can boost the neighbors. Do it before they wander off.",
    TileActionKind.ExamineRuin => $"A {(Construction.IsParcel(state, at) ? "parcel" : "ruin")} sits right under {Your(state, at)}. Poke it and find out.",
    TileActionKind.HarvestStarfish => "Grab that starfish now. Everyone at this table saw it.",
    TileActionKind.Flood => $"Flood the tile under {Your(state, at)}. Nobody enjoys marching with wet socks.",
    TileActionKind.Drain => $"Drain that tile. {Capital(Your(state, at))} was not made to live in a pond.",
    TileActionKind.Disembark => $"Step ashore there. {Capital(Your(state, at))} is turning a bit green.",
    TileActionKind.Fertilize => "Fertilize that field. Crops will not grow on kind words.",
    TileActionKind.Decompose => "Decompose that thing there. You are done with it, and coins are lighter to carry.",
    TileActionKind.ClearForest => "Cut those trees for coins. Squirrels pay none.",
    _ => $"Go with \"{ActionWords.NameOf(action)}\" there. I would, in your seat.",
  };

  private static string Diplomacy(string name, DiplomacyAction action) => action switch {
    DiplomacyAction.EstablishEmbassy => $"Open an embassy with {name}. Talk pays well.",
    DiplomacyAction.OfferPeace or DiplomacyAction.AcceptPeace => $"Make peace with {name}. One headache at a time, please.",
    DiplomacyAction.BreakPeace => $"Break peace with {name}. It was a lovely afternoon.",
    _ => $"Watch {name}. Hide the silver.",
  };

  private static string Unit(AdvicePacket advice) => UnitWords.NameOf((TroopType)advice.Subject);
  /// <summary>Veterans are called by their name.</summary>
  private static string Call(ClientGameState state, Vector2I pos, string article) =>
    !state.IsInside(pos) || !state.Troops[pos].IsValid() ? $"{article} unit" : state.VeteranNameAt(pos) ?? $"{article} {UnitWords.NameOf(state.Troops[pos].Type)}";
  private static string The(ClientGameState state, Vector2I pos) => Call(state, pos, "the");
  private static string Your(ClientGameState state, Vector2I pos) => Call(state, pos, "your");
  private static string Place(ClientGameState state, Vector2I pos) => state.IsInside(pos) ? state.CityNameAt(pos) : "Your city";
  private static string A(string thing) => (thing[0] is 'A' or 'E' or 'I' or 'O' or 'U' ? "an " : "a ") + thing;
  private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];
  private static string Any(params string[] words) => words[Random.Shared.Next(words.Length)];
}
