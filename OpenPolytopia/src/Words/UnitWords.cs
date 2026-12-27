namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Common.Gameplay;

/// <summary>What there is to say about the units, and what their skills mean.</summary>
internal static class UnitWords {
  /// <summary>Skills in the words of the rule book, the ones that matter most in play first.</summary>
  private static readonly (Skill Skill, string Name, string Meaning)[] _skills = [
    (Skill.Dash, "Dash", "can attack after moving"),
    (Skill.Escape, "Escape", "can move again after attacking"),
    (Skill.Persist, "Persist", "attacks again every time it kills"),
    (Skill.DoubleAttack, "Double Strike", "attacks twice every turn"),
    (Skill.Convert, "Convert", "brings an enemy unit to your side"),
    (Skill.Infiltrate, "Infiltrate", "slips into an enemy city, takes its coins and starts a revolt"),
    (Skill.Splash, "Splash", "also reaches the enemies next to the target"),
    (Skill.Stomp, "Stomp", "hurts every enemy around the tile where it stops"),
    (Skill.Tentacles, "Tentacles", "hurts enemies as soon as they are close"),
    (Skill.Explode, "Explode", "blows up, also after an attack: it hurts and poisons the enemies around it"),
    (Skill.Eat, "Eat", "grows a new segment with every kill"),
    (Skill.Grow, "Grow", "turns into something bigger after a few turns"),
    (Skill.Heal, "Heal", "can heal the friendly units around it"),
    (Skill.Boost, "Boost", "can make the friendly units around it faster"),
    (Skill.FreezeArea, "Freeze Area", "can freeze everything around it"),
    (Skill.AutoFreeze, "Auto-Freeze", "freezes everything around it wherever it goes"),
    (Skill.Freeze, "Freeze", "whoever it attacks is frozen for a turn"),
    (Skill.Poison, "Poison", "whoever it attacks is poisoned"),
    (Skill.Drench, "Drench", "floods the ground it hits, with or without somebody on it"),
    (Skill.AutoFlood, "Flood", "floods the ground it walks on"),
    (Skill.Algae, "Algae", "leaves algae where it swims"),
    (Skill.Surprise, "Surprise", "enemies cannot strike back"),
    (Skill.Stiff, "Stiff", "does not strike back"),
    (Skill.Fortify, "Fortify", "defends better inside your cities"),
    (Skill.Scout, "Scout", "sees two tiles away"),
    (Skill.Hide, "Hide", "enemies see it only from the next tile"),
    (Skill.Detect, "Detect", "sees hidden units"),
    (Skill.Fly, "Fly", "flies over everything"),
    (Skill.Amphibious, "Amphibious", "walks and swims, but dry land stops it"),
    (Skill.Water, "Water", "moves on water"),
    (Skill.Carry, "Carry", "lands on shore or ice as the unit on board"),
    (Skill.Skate, "Skate", "goes a tile farther on ice, and one at a time on land"),
    (Skill.Creep, "Creep", "forests don't stop it, roads don't help it"),
    (Skill.Sneak, "Sneak", "enemies nearby don't stop it"),
    (Skill.Independent, "Independent", "takes up no room in a city"),
    (Skill.Static, "Static", "never becomes a veteran"),
  ];

  /// <summary>What the rulebook says about them, in a sentence or two. Numbers stay out of it: they come from the data.</summary>
  private static readonly Dictionary<TroopType, string> _stories = new() {
    [TroopType.Warrior] = "The first piece of almost every army. Cheap, brave, and happy to go first.",
    [TroopType.Archer] = "Shoots from two tiles away, where swords can't answer. Keep somebody sturdy in front of it.",
    [TroopType.Defender] = "A shield with legs. It hits like a pillow, but few can move it out of a city.",
    [TroopType.Rider] = "Rides in, strikes, and rides away before the dust settles. Always the first to know what is behind the hill.",
    [TroopType.Cloak] = "Nobody sees it until it's next door. It doesn't fight: it slips into a city and lets the people do the rest.",
    [TroopType.Dagger] = "An angry citizen who comes out of a revolt, strikes without warning and answers to nobody.",
    [TroopType.MindBender] = "Heals its friends and talks enemies into changing sides. It never learned to throw a punch.",
    [TroopType.Swordsman] = "The most solid soldier that coins can buy. It hits hard, and takes a lot of convincing to fall.",
    [TroopType.Catapult] = "Breaks almost anything, from three tiles away. Up close it's a heap of wood on wheels.",
    [TroopType.Knight] = "Far in one ride, and another charge after every enemy that falls. One of them can empty a field.",
    [TroopType.Giant] = "The biggest piece in the box. Nobody can buy one: it's the gift of a city that has grown enough.",
    [TroopType.Raft] = "What most units float on after they go aboard. It can't fight, but in your waters it can become something better.",
    [TroopType.Scout] = "A quick ship with a small sting and very good eyes.",
    [TroopType.Rammer] = "A pointed ship that goes straight at the others. It's as good at taking blows as at giving them.",
    [TroopType.Bomber] = "Slow, expensive, and worth it: its shots go far and hurt whoever is standing next to the target.",
    [TroopType.Juggernaut] = "A Giant gone to sea. Wherever it stops, the wave alone hurts the enemies around it.",
    [TroopType.Dinghy] = "The Cloak at sea: as hard to see as on land, and just as unwelcome in a city by the shore.",
    [TroopType.Pirate] = "The Dagger at sea. When a city revolts and there is water around it, some of the rebels come by boat.",
    [TroopType.Mooni] = "Everything it walks past turns to ice, water and enemies alike. The sea becomes a road for all the others.",
    [TroopType.IceArcher] = "Its arrows hardly scratch, but whoever they hit stands frozen for a turn.",
    [TroopType.BattleSled] = "Slides in, strikes, and slides away. On ice nobody keeps up with it, on land it has to be pushed.",
    [TroopType.IceFortress] = "A castle on runners. It shoots, looks far, and slides off again.",
    [TroopType.Gaami] = "The giant of the ice. The cold comes along with it, and when it wants it freezes the land too.",
    [TroopType.Amphibian] = "The Rider of the lagoon, at home on the beach as well as in the waves.",
    [TroopType.Tridention] = "Throws its trident two tiles away, and throws it again after every kill.",
    [TroopType.Crab] = "The giant of the sea. The ground it walks on turns into water, and hardly anything gets through its shell.",
    [TroopType.Shaman] = "Its drum makes the insects around it run, and its words bring enemies over to the swarm.",
    [TroopType.Hexapod] = "Small, quick and mean. Forests don't slow it down and nobody can block its way.",
    [TroopType.Raychi] = "The ship of a people who build no ships. It hunts, it swims, and it needs no port.",
    [TroopType.Doomux] = "Runs like a horse and hits like a knight. When things go wrong it blows itself up.",
    [TroopType.Centipede] = "It grows a new segment with everything it eats. The longer it gets, the slower it goes.",
    [TroopType.Segment] = "A piece of a Centipede that follows the one in front. It can't attack, but it can blow up with all the ones behind it.",
    [TroopType.Polytaur] = "An animal of the woods that has found a cause. It costs little, asks for no city, and hits like a swordsman.",
    [TroopType.DragonEgg] = "It doesn't look like much. Keep it safe for a few turns.",
    [TroopType.BabyDragon] = "It already flies over everything, and it already bites. The fire comes later.",
    [TroopType.FireDragon] = "The end of many plans. It flies over walls and burns everybody around its target.",
    [TroopType.Kiton] = "The shield of the swarm: hard to crush, and its bite is poisonous.",
    [TroopType.Phychi] = "Flies over everything and stings twice a turn. The sting is nothing: the poison is.",
    [TroopType.Exida] = "Spits poison three tiles away, and whoever stands near the target gets some too.",
    [TroopType.Mantis] = "The Swordsman of the swarm. It seems to be praying, right up to the moment when it isn't.",
    [TroopType.Moth] = "Flies into an enemy city at night and leaves its eggs around it.",
    [TroopType.Larva] = "Hatches from the eggs of a Moth, bites whoever is close, and has a Moth to become.",
    [TroopType.InsectEgg] = "What a Moth leaves around a city. It hatches soon, unless somebody steps on it first.",
    [TroopType.Boomchi] = "It swims, it walks, it blows up. It was never meant to come back.",
    [TroopType.LivingIsland] = "Sailors take it for land. Algae grow where it has been, and whoever is close when it stops regrets it.",
    [TroopType.Mermaid] = "The Warrior of the lagoon: as good in the water as on land.",
    [TroopType.MermaidArcher] = "An Archer who shoots from the waves just as well as from the beach.",
    [TroopType.MermaidDefender] = "The shield of the lagoon. It holds a beach as well as a city.",
    [TroopType.Swordsmaid] = "A Swordsman with a tail. Nobody has laughed about it twice.",
    [TroopType.MermaidDagger] = "The angry citizen of somebody else's harbor. It comes up between the boats, and it isn't there to swim.",
    [TroopType.Scuba] = "The Cloak of the lagoon. It comes out of the water where nobody is looking.",
    [TroopType.Siren] = "Heals its friends and sings to its enemies, who never go home again.",
    [TroopType.Shark] = "By the time they see the fin, it's late.",
    [TroopType.Jelly] = "It just floats there. Whoever comes close gets stung, no matter whose turn it is.",
    [TroopType.Puffer] = "Spits water three tiles away, and leaves a puddle where there was a field. It hates company.",
  };

  public static string NameOf(TroopType type) => Phrases.Spaced(type.ToString());
  public static string StoryOf(TroopType type) => _stories.GetValueOrDefault(type, "");

  /// <summary>The skills of a unit with their meaning, in the order of the rule book.</summary>
  public static IEnumerable<(string Name, string Meaning)> SkillsOf(Troop troop) => _skills.Where(skill => troop.Skills.HasSkill(skill.Skill)).Select(skill => (skill.Name, skill.Meaning));

  /// <summary>Who rises up in a city when an agent gets there: it depends on whether the agent flies, or swims.</summary>
  public static string RebelsOf(Troop agent) =>
    agent.Skills.HasSkill(Skill.Fly) ? "Insect Eggs" : agent.Skills.HasSkill(Skill.Amphibious) ? "Mermaid Daggers" : agent.Skills.HasSkill(Skill.Water) ? "Pirates" : "Daggers";

  /// <summary>The numbers of a unit, spelled out.</summary>
  public static string NumbersOf(Troop troop) => $"Attack {Phrases.Number(troop.Attack)}, defense {Phrases.Number(troop.Defense)}, movement {troop.Movement}, range {troop.Range}";
}
