namespace OpenPolytopia;

using System;
using System.Collections.Generic;
using Godot;

/// <summary>What is woven into the cloth. The shader of the table has them in the same order.</summary>
public enum Weave { WindRose, Plain, Picnic, Stars, Waves, Argyle }

/// <summary>What there is to drink.</summary>
public enum Drink { Mug, Tea, Espresso, Lemonade, Stein, Nothing }

/// <summary>Something green that nobody has to water.</summary>
public enum Plant { None, Cactus, Bonsai }

/// <summary>Who sleeps on the table.</summary>
public enum Cat { None, Ginger, Black, White, Gray, Brown }

/// <summary>A cloth of felt.</summary>
/// <param name="Name">What it says on the label.</param>
/// <param name="Felt">Its color.</param>
/// <param name="Print">The color of what is woven into it.</param>
internal sealed record Cloth(string Name, Color Felt, Color Print) {
  /// <summary>What the first one looks like in the dark, compared with the light.</summary>
  private static readonly Color _usual = Color.FromHtml("#436A68");

  /// <summary>How much of its color it loses in the light of a flame: a red one would look as if it were burning.</summary>
  public float Calm => Mathf.Clamp((Felt.R - Mathf.Max(Felt.G, Felt.B)) * 2.7f, 0f, 0.72f);

  /// <summary>Dresses the material of a table in it.</summary>
  public void Dress(ShaderMaterial table, Weave weave) {
    table.SetShaderParameter(_felt, Felt);
    table.SetShaderParameter(_print, Print);
    table.SetShaderParameter(_hue, new Vector3(Hue.R, Hue.G, Hue.B));
    table.SetShaderParameter(_calm, Calm);
    table.SetShaderParameter(_weave, (int)weave);
  }

  private static readonly StringName _felt = "felt_color", _print = "print_color", _hue = "hue", _calm = "calm", _weave = "weave";

  /// <summary>What it does to the dark at the end of the table: a red cloth ends in a red dark.</summary>
  public Color Hue {
    get {
      static float Share(float mine, float usual) => Mathf.Clamp(mine / usual, 0.35f, 2.4f);
      var light = (Felt.R * 0.3f) + (Felt.G * 0.6f) + (Felt.B * 0.1f);
      var evener = ((_usual.R * 0.3f) + (_usual.G * 0.6f) + (_usual.B * 0.1f)) / light;
      return new Color(Share(Felt.R * evener, _usual.R), Share(Felt.G * evener, _usual.G), Share(Felt.B * evener, _usual.B));
    }
  }
}

/// <summary>
/// What the table looks like that somebody plays on: it's theirs, whoever they play with, and nobody else ever sees it.
/// </summary>
internal readonly record struct TableLook(int Cloth, Weave Weave, Drink Drink, Plant Plant, Cat Cat) {
  /// <summary>The first one was there before one could choose.</summary>
  public static readonly IReadOnlyList<Cloth> CLOTHS = [
    new("Sea Fog", Color.FromHtml("#436A68"), Color.FromHtml("#6B8E86")),
    new("Spilled Wine", Color.FromHtml("#74303B"), Color.FromHtml("#A25A62")),
    new("Blueberry Mishap", Color.FromHtml("#32456E"), Color.FromHtml("#5E77A6")),
    new("Forgotten Pesto", Color.FromHtml("#566A3B"), Color.FromHtml("#84965C")),
    new("Plum Jam", Color.FromHtml("#5A426F"), Color.FromHtml("#866C9F")),
    new("Curry Night", Color.FromHtml("#97722F"), Color.FromHtml("#C19D55")),
    new("Tipped Flower Pot", Color.FromHtml("#94533A"), Color.FromHtml("#BD7E60")),
    new("Dust Bunnies", Color.FromHtml("#53575D"), Color.FromHtml("#7D8289")),
    new("Grandma's Linen", Color.FromHtml("#A99B80"), Color.FromHtml("#CFC4AB")),
  ];

  /// <summary>How the table is laid until somebody has something to say about it.</summary>
  public static TableLook Usual => new(0, Weave.WindRose, Drink.Mug, Plant.None, Cat.Ginger);

  public Cloth ClothOf => CLOTHS[Cloth];

  /// <summary>As it was written down, with whatever nobody knows any more left out.</summary>
  public static TableLook From(int cloth, int weave, int drink, int plant, int cat) => new(
    cloth >= 0 && cloth < CLOTHS.Count ? cloth : Usual.Cloth, Known((Weave)weave, Usual.Weave), Known((Drink)drink, Usual.Drink), Known((Plant)plant, Usual.Plant), Known((Cat)cat, Usual.Cat));

  private static T Known<T>(T value, T usual) where T : struct, Enum => Enum.IsDefined(value) ? value : usual;
}
