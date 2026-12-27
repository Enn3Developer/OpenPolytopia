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
    (Skill.Persist, "Persist", "attacks again after every victory"),
    (Skill.DoubleAttack, "Double Strike", "can attack twice each turn"),
    (Skill.Convert, "Convert", "wins an enemy unit over to your side"),
    (Skill.Infiltrate, "Infiltrate", "slips into an enemy city, steals its coins, and starts a revolt"),
    (Skill.Splash, "Splash", "also hits enemies next to the target"),
    (Skill.Stomp, "Stomp", "damages every enemy around the tile it stops on"),
    (Skill.Tentacles, "Tentacles", "stings enemies as soon as they come close"),
    (Skill.Explode, "Explode", "blows itself up (even after attacking) to damage and poison nearby enemies"),
    (Skill.Eat, "Eat", "grows a new segment with every victory"),
    (Skill.Grow, "Grow", "turns into something bigger after a few turns"),
    (Skill.Heal, "Heal", "can heal friendly units next to it"),
    (Skill.Boost, "Boost", "speeds up friendly units next to it"),
    (Skill.FreezeArea, "Freeze Area", "can freeze everything around it"),
    (Skill.AutoFreeze, "Auto-Freeze", "freezes everything around it wherever it moves"),
    (Skill.Freeze, "Freeze", "leaves its target frozen for 1 turn"),
    (Skill.Poison, "Poison", "poisons the enemy it attacks"),
    (Skill.Drench, "Drench", "can flood a land tile you pick, empty or not"),
    (Skill.AutoFlood, "Flood", "floods any land tile it walks on"),
    (Skill.Algae, "Algae", "leaves algae where it swims"),
    (Skill.Surprise, "Surprise", "enemies cannot strike back"),
    (Skill.Stiff, "Stiff", "cannot counterattack"),
    (Skill.Fortify, "Fortify", "defends better in your own cities"),
    (Skill.Scout, "Scout", "sees 2 tiles away"),
    (Skill.Hide, "Hide", "hidden until an enemy is next to it"),
    (Skill.Detect, "Detect", "spots hidden units"),
    (Skill.Fly, "Fly", "flies over any terrain"),
    (Skill.Amphibious, "Amphibious", "swims and walks; dry land ends its move"),
    (Skill.Water, "Water", "moves on water"),
    (Skill.Carry, "Carry", "lands on shore or ice as the unit on board"),
    (Skill.Skate, "Skate", "moves 1 extra tile on ice; 1 tile at a time on land"),
    (Skill.Creep, "Creep", "forests don't slow it, roads don't help it"),
    (Skill.Sneak, "Sneak", "nearby enemies cannot block it"),
    (Skill.Independent, "Independent", "takes up no room in a city"),
    (Skill.Static, "Static", "cannot become a veteran"),
  ];

  /// <summary>What the rulebook says about them, in a sentence or two. Numbers stay out of it: they come from the data.</summary>
  private static readonly Dictionary<TroopType, string> _stories = new() {
    [TroopType.Warrior] = "Every empire begins with one small person walking straight into trouble.",
    [TroopType.Archer] = "Brave from two tiles away. Less keen on meeting anyone close enough to shake hands.",
    [TroopType.Defender] = "Behind that huge shield sits a calm fellow who packed sandwiches for a siege.",
    [TroopType.Rider] = "Arrives uninvited, leaves a bruise, and sends a postcard from the far side of the forest.",
    [TroopType.Cloak] = "Carries no sword at all. Just a quiet voice, a dark hood, and strong opinions about your taxes.",
    [TroopType.Dagger] = "Yesterday, a baker. Today, a kitchen knife and no patience for speeches.",
    [TroopType.MindBender] = "Mends broken bones before lunch and gently rearranges loyalties before tea.",
    [TroopType.Swordsman] = "The dependable sort you put in front when everyone else has suddenly remembered an errand.",
    [TroopType.Catapult] = "Built of fine timber and rope, meant to flatten armies and lose fights with small dogs.",
    [TroopType.Knight] = "Finds it rude to stop after just one enemy when there is a whole neat row of them.",
    [TroopType.Giant] = "Cannot be hired for money. You simply build a very nice town and one wanders in to help.",
    [TroopType.Raft] = "Barely more than a floating door, yet every proud navy starts on one before finding a friendly shore.",
    [TroopType.Scout] = "A spyglass with a boat nailed to the bottom.",
    [TroopType.Rammer] = "Steering around another boat was considered, briefly, and voted down by the whole crew.",
    [TroopType.Bomber] = "Expensive, unhurried, and so generous with its gunpowder that the neighbors get some too.",
    [TroopType.Juggernaut] = "Too large for subtlety, so it simply parks in the middle and lets the waves do the rest.",
    [TroopType.Dinghy] = "An empty rowboat drifting to port. Pay no mind to the oars moving on their own.",
    [TroopType.Pirate] = "Started the week mending nets, ended it waving a knife from a borrowed boat.",
    [TroopType.Mooni] = "Wherever it wanders, the waves go quiet, the birds go south, and the enemy stops mid-step.",
    [TroopType.IceArcher] = "Shoots a tiny icicle that calmly cancels your plans for the whole turn.",
    [TroopType.BattleSled] = "Graceful on ice. On grass it moves like a wooden table being dragged by reluctant cousins.",
    [TroopType.IceFortress] = "Somebody put steel runners under a watchtower and forgot to add brakes.",
    [TroopType.Gaami] = "Brings its own weather wherever it goes, and never once checks the forecast.",
    [TroopType.Amphibian] = "Part steed, part tadpole, and completely at home where the dry road ends.",
    [TroopType.Tridention] = "Carries three prongs on one stick and never seems to run out of throws.",
    [TroopType.Crab] = "Walks onto dry land, decides it looks a bit parched, and leaves a fresh pond behind.",
    [TroopType.Shaman] = "Half marching band, half persuasive neighbor, and somehow both halves work on giant beetles.",
    [TroopType.Hexapod] = "Too small to respect a roadblock and too fast to care about trees.",
    [TroopType.Raychi] = "Why saw planks when a big flat sea beast swims faster and needs no dock?",
    [TroopType.Doomux] = "Even when you finally stop it, you may wish you had done so from further away.",
    [TroopType.Centipede] = "Eats one soldier, grows another carriage, and soon needs half the field to turn around.",
    [TroopType.Segment] = "Just along for the ride behind the hungry end, quietly packed with enough trouble to take the whole tail with it.",
    [TroopType.Polytaur] = "A forest animal that heard one speech about liberty and picked up a very sharp stick.",
    [TroopType.DragonEgg] = "Looks like a fancy painted stone. Give it time and stand back.",
    [TroopType.BabyDragon] = "No fire yet, only wings, sharp milk teeth, and a strong opinion about shiny helmets.",
    [TroopType.FireDragon] = "Aims at one unlucky soldier and kindly toasts everyone standing close enough to watch.",
    [TroopType.Kiton] = "Striking it feels like kicking a boulder that calmly bites your ankle.",
    [TroopType.Phychi] = "Polite enough to hover back and check twice that the venom went in properly.",
    [TroopType.Exida] = "Spits across half the board with enough splash to make standing near friends a mistake.",
    [TroopType.Mantis] = "Looks calm and thoughtful on the grass. Do not mistake stillness for good manners.",
    [TroopType.Moth] = "Drawn to city lights, where it unpacks a whole nursery before dawn.",
    [TroopType.Larva] = "Fresh out of the shell, hungry for ankles, and already dreaming of wings.",
    [TroopType.InsectEgg] = "Sits peacefully in the garden until you forget about it, at which point it hatches.",
    [TroopType.Boomchi] = "Waddles ashore with a round belly and a very short career plan.",
    [TroopType.LivingIsland] = "Sailors keep putting it on maps, then wondering why the island moved south and left green soup behind.",
    [TroopType.Mermaid] = "Needs no boat to cross the bay and no boots to cross the beach.",
    [TroopType.MermaidArcher] = "Waits neck-deep in the tide until an enemy forgets the sea can shoot back.",
    [TroopType.MermaidDefender] = "Neither tide nor enemy army has yet persuaded her to step aside.",
    [TroopType.Swordsmaid] = "Heavy steel, shiny tail, and zero patience for fish jokes.",
    [TroopType.MermaidDagger] = "Swims up between the moored boats with wet hair, a sharp blade, and a long list of harbor complaints.",
    [TroopType.Scuba] = "Walks out of the harbor dripping wet and somehow unnoticed by every watchman.",
    [TroopType.Siren] = "One soft tune mends a broken arm; a second one changes your flag for good.",
    [TroopType.Shark] = "Calm water, a gray shape, then fewer boats.",
    [TroopType.Jelly] = "Has no brain, no plan, and still ruins the afternoon for anyone who swims too close.",
    [TroopType.Puffer] = "Likes its peace and quiet, and will gladly drown your favorite meadow from three tiles off.",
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
