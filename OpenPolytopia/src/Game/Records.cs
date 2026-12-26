namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Common;
using Godot;

/// <summary>A record next to the gramophone.</summary>
/// <param name="Tune">The name of its file.</param>
/// <param name="Title">What is written on the label.</param>
/// <param name="Paint">The color of the label.</param>
/// <param name="Token">The miniature on its sleeve, when it isn't about a tribe.</param>
/// <param name="Tribe">Whom it is about: they bring it to every match.</param>
internal sealed record Record(string Tune, string Title, Color Paint, string Token = "", TribeType? Tribe = null);

/// <summary>All the music there is, in the order in which it stands on the shelf. The titles are the ones that the files tell, too.</summary>
internal static class Records {
  public const string THEME = "opening_the_box", WAR = "splinters", VICTORY = "last_piece_standing", DEFEAT = "back_in_the_box", EVENING = "sleep_on_it", WINTER = "happily_snowed_in";

  public static readonly IReadOnlyList<Record> ALL = [
    Of(TribeType.XinXi, "tea_before_swords", "Tea Before Swords", "#C5443D"),
    Of(TribeType.Imperius, "all_roads_lead_here", "All Roads Lead Here", "#3E6BD0"),
    Of(TribeType.Bardur, "bear_with_me", "Bear With Me", "#8A5A35"),
    Of(TribeType.Oumaji, "sand_in_the_dice", "Sand in the Dice", "#E0AE3A"),
    Of(TribeType.Kickoo, "high_tide_low_stakes", "High Tide, Low Stakes", "#32A66A"),
    Of(TribeType.Hoodrick, "mushrooms_for_dinner", "Mushrooms for Dinner", "#67813A"),
    Of(TribeType.Luxidoor, "purple_is_expensive", "Purple Is Expensive", "#8B50B4"),
    Of(TribeType.Vengir, "no_hard_feelings", "No Hard Feelings", "#4B4553"),
    Of(TribeType.Zebasi, "sunburn_season", "Sunburn Season", "#E4752E"),
    Of(TribeType.AiMo, "breathe_in_end_turn", "Breathe In, End Turn", "#3BA898"),
    Of(TribeType.Quetzali, "feathers_on_the_stairs", "Feathers on the Stairs", "#1F8A5B"),
    Of(TribeType.Yadakk, "the_road_is_the_point", "The Road Is the Point", "#B4475C"),
    Of(TribeType.Aquarion, "mind_the_water", "Mind the Water", "#2C7DB8"),
    Of(TribeType.Elyrion, "antlers_in_the_way", "Antlers in the Way", "#D9609F"),
    Of(TribeType.Polaris, "ice_age_your_move", "Ice Age, Your Move", "#86BFDC"),
    Of(TribeType.Cymanti, "something_moved", "Something Moved", "#9DBE3C"),
    new(THEME, "Opening the Box", Color.FromHtml("#D9A441"), "parcel"),
    new("one_more_turn", "One More Turn", Color.FromHtml("#3DA3BC"), "hourglass"),
    new("firewood", "Firewood", Color.FromHtml("#C4632E"), "campfire"),
    new("the_painted_sea", "The Painted Sea", Color.FromHtml("#2E8C94"), "whale"),
    new(EVENING, "Sleep on It", Color.FromHtml("#4A4F8C"), "torch"),
    new(WINTER, "Happily Snowed In", Color.FromHtml("#B9D6E3"), "snowflake"),
    new(WAR, "Splinters", Color.FromHtml("#A8322F"), "axe"),
    new(VICTORY, "Last Piece Standing", Color.FromHtml("#EBC04A"), "trophy"),
    new(DEFEAT, "Back in the Box", Color.FromHtml("#7D7468"), "leftovers"),
  ];

  private static Record Of(TribeType tribe, string tune, string title, string paint) => new(tune, title, Color.FromHtml(paint), Tribe: tribe);

  public static Record? Find(string tune) => ALL.FirstOrDefault(record => record.Tune == tune);
  public static string TuneOf(TribeType tribe) => ALL.First(record => record.Tribe == tribe).Tune;
}
