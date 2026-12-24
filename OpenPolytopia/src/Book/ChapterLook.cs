namespace OpenPolytopia;

using Godot;

/// <summary>How a chapter presents itself: the name on its tab, its miniature, its color, and what it promises.</summary>
internal static class ChapterLook {
  private static readonly (string Tab, string Title, string Token, Color Paint, string Promise)[] _looks = [
    ("Rules", "How to play", "rulebook", Color.FromHtml("#B97A1C"), "From the first turn to the last, a little at a time."),
    ("Units", "Units", "sword", Color.FromHtml("#B2453A"), "Everybody who can stand on the board, and a few who float."),
    ("Buildings", "Buildings", "hammer", Color.FromHtml("#C0662A"), "What a city can do with its land."),
    ("Land", "Land", "sapling", Color.FromHtml("#4F8037"), "What is under your feet, and what grows on it."),
    ("Tech", "Technologies", "book", Color.FromHtml("#2F6F93"), "What there is to learn, and what it's good for."),
    ("Tribes", "Tribes", "crown", Color.FromHtml("#7A4F96"), "Who is who, and what they have brought along."),
  ];

  public static string TabOf(this Chapter chapter) => _looks[(int)chapter].Tab;
  public static string TitleOf(this Chapter chapter) => _looks[(int)chapter].Title;
  public static string TokenOf(this Chapter chapter) => _looks[(int)chapter].Token;
  /// <summary>Dark enough to be written with on paper, and to write on with light letters.</summary>
  public static Color PaintOf(this Chapter chapter) => _looks[(int)chapter].Paint;
  public static string PromiseOf(this Chapter chapter) => _looks[(int)chapter].Promise;
}
