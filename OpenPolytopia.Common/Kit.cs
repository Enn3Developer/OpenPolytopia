namespace OpenPolytopia.Common;

using System.Collections.Generic;
using Network;

/// <summary>What is carved in the middle of a crest. The numbers are saved with the accounts: new ones go to the end.</summary>
public enum CrestSymbol : byte {
  None, Star, Crown, Sun, Moon, Flame, Wave, Mountain, Tree, Leaf, Flower, Mushroom, Wheat, Sword, Axe, Bow, Hammer, Anchor, Ship, Wheel, Key,
  Tower, Cup, Die, Heart, Fish, Whale, Bird, Owl, Fox, Bear, Snail, Crab,
}

/// <summary>The board that a crest is painted on.</summary>
public enum CrestShape : byte { Shield, Round, Banner, Hexagon, Square }

/// <summary>How the second paint of a crest is laid over the first one.</summary>
public enum CrestPattern : byte { Plain, Half, Split, Slant, Quarters, Stripes, Bars, Chevron, Cross, Border }

/// <summary>The wood that pieces stand on.</summary>
public enum StandWood : byte { Walnut, Birch, Cherry, Ebony, Driftwood, Brass, Slate, Marble }

/// <summary>What pieces do when their match is won.</summary>
public enum Cheer : byte { Hop, Twirl, Wave, Bow, Somersault, Drum }

/// <summary>
/// What makes a set of pieces somebody's own. Everybody at the table can see it: the favorite paint, the wood below the pieces, the crest over
/// the capital, and how they celebrate. Whatever has never been chosen is 0, and looks like it always did.
/// </summary>
public record struct Kit : INetworkSerializable {
  /// <summary>The favorite of the <see cref="Paints"/>, 0 for whatever is left.</summary>
  public byte Paint;
  public StandWood Stand;
  public CrestShape Shape;
  public CrestPattern Pattern;
  /// <summary>The paint of the pattern. The rest of the crest has the one of the pieces.</summary>
  public byte SecondPaint;
  public CrestSymbol Symbol;
  /// <summary>The paint of the symbol.</summary>
  public byte Ink;
  public Cheer Cheer;
  /// <summary>Tribes whose pieces come out of the box of their special edition, a bit for each. The server only believes it of whoever has the key.</summary>
  public ushort Special;

  /// <summary>Whether somebody plays a tribe with its special edition.</summary>
  public readonly bool IsSpecial(TribeType tribe) => (Special & (1 << (int)tribe)) != 0;
  public readonly Kit With(TribeType tribe, bool isSpecial) => this with { Special = (ushort)(isSpecial ? Special | (1 << (int)tribe) : Special & ~(1 << (int)tribe)) };

  /// <summary>Whether everything in it can be found in the box. What comes over the network could be anything.</summary>
  public readonly bool IsValid =>
    Paint <= Paints.COUNT && SecondPaint <= Paints.COUNT && Ink <= Paints.COUNT && Enum.IsDefined(Stand) && Enum.IsDefined(Shape) && Enum.IsDefined(Pattern) &&
    Enum.IsDefined(Symbol) && Enum.IsDefined(Cheer);

  public readonly void Serialize(List<byte> bytes) => bytes.AddRange([Paint, (byte)Stand, (byte)Shape, (byte)Pattern, SecondPaint, (byte)Symbol, Ink, (byte)Cheer, (byte)Special, (byte)(Special >> 8)]);

  public void Deserialize(byte[] bytes, ref uint index) {
    Paint.Deserialize(bytes, ref index);
    Stand = (StandWood)ByteSerialization.Read(bytes, ref index);
    Shape = (CrestShape)ByteSerialization.Read(bytes, ref index);
    Pattern = (CrestPattern)ByteSerialization.Read(bytes, ref index);
    SecondPaint.Deserialize(bytes, ref index);
    Symbol = (CrestSymbol)ByteSerialization.Read(bytes, ref index);
    Ink.Deserialize(bytes, ref index);
    Cheer = (Cheer)ByteSerialization.Read(bytes, ref index);
    Special = (ushort)(ByteSerialization.Read(bytes, ref index) | (ByteSerialization.Read(bytes, ref index) << 8));
  }
}
