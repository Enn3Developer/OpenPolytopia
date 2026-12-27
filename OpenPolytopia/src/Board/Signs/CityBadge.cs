namespace OpenPolytopia;

using Godot;

/// <summary>What the sign of a city says.</summary>
internal sealed record CityBadge(string Name, Color Color, int Level, bool Capital, bool Connected, bool RewardWaiting, byte TeamId);

/// <summary>A piece, as far as the signs are concerned: they give way to it.</summary>
/// <param name="Place">Where it stands once it has got there.</param>
/// <param name="Height">How tall it is.</param>
/// <param name="Ring">How wide its stand is, compared with the one of a warrior.</param>
/// <param name="HasDial">Whether there is something to read at its feet.</param>
internal readonly record struct Bystander(Vector3 Place, float Height, float Ring, bool HasDial);
