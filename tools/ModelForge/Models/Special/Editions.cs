using ModelForge.Kit;

namespace ModelForge.Models.Special;

/// <summary>All the special editions, one per tribe. Each has a file of its own in this folder.</summary>
public static class Editions {
  public static IReadOnlyList<Edition> Known { get; } = [new Luxidoor(), new Hoodrick(), new Kickoo(), new XinXi(), new AiMo(), new Oumaji(), new Cymanti(), new Zebasi(), new Quetzali(), new Aquarion(), new Polaris(), new Yadakk(), new Bardur(), new Imperius(), new Vengir(), new Elyrion()];

  public static IEnumerable<Model> All() {
    foreach (var edition in Known) {
      var name = $"{edition.Tribe}_special";
      yield return Heads.Head(name, edition.Head());
      yield return new Model($"cities/{name}_hall", edition.Hall()) { Reach = .26 };
      yield return new Model($"cities/{name}_house", edition.House()) { Reach = .22 };
      foreach (var figure in edition.Cast()) {
        var model = new Model($"units/{name}/{figure.Unit}", figure.Body) { Reach = .26, Wades = Units.Wades(figure.Unit) };
        yield return figure.Neck is { } neck ? model.Socket("head", neck, figure.Size, figure.Look) : model;
      }
    }
  }
}
