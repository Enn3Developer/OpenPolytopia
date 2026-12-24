namespace OpenPolytopia;

using System.Globalization;
using Updates;

/// <summary>The one thing that makes sense to do with a parcel at a certain moment.</summary>
internal enum ParcelDeed { None, BringIt, PutItIn, Restart, TryNow, TryAgain, ShowByHand, Download }

/// <summary>What is said about a new version. Nobody has to know what a protocol is, and nobody gets to see an error of the computer.</summary>
internal static class ParcelWords {
  private const double MEGABYTE = 1_000_000.0;

  private static string New(Delivery delivery) => delivery.Update.News?.Version ?? "The new version";

  /// <summary>How much of something, for people: whole megabytes, unless there is less than one.</summary>
  public static string Size(long bytes) => bytes < MEGABYTE ? "less than 1 MB" : string.Create(CultureInfo.InvariantCulture, $"{bytes / MEGABYTE:0} MB");

  private static string Progress(UpdateStatus update) => string.Create(CultureInfo.InvariantCulture, $"{update.Done / MEGABYTE:0} of {Size(update.Total)}");

  /// <summary>Where things are, in one line.</summary>
  public static string Line(Delivery delivery) => delivery.Update switch {
    _ when WhatIsInTheWay(delivery) is { } reason => reason,
    { Trouble: not Trouble.None } => WhatWentWrong(delivery),
    { Stage: Stage.Looking } => "Having a look...",
    { Stage: Stage.Counting } => "Counting. It takes a moment...",
    { Stage: Stage.Found } => $"{New(delivery)} is at the door, and waits for a yes.",
    { Stage: Stage.Arriving, IsRepair: true } => "Some pieces were broken. New ones are on their way.",
    { Stage: Stage.Arriving, Total: 0 } => "Looking for what is in the box already...",
    { Stage: Stage.Arriving } update => $"{Progress(update)} are here. It goes on while you play.",
    { Stage: Stage.Trying } => "Everything is here. Somebody is trying whether it works...",
    { Stage: Stage.Ready, IsRepair: true } => "The new pieces are here. They take their places the next time you open the game.",
    { Stage: Stage.Ready } when delivery.IsWelcome => "It unpacks itself the next time you open the game.",
    { Stage: Stage.Ready } => "It's here, and stays packed until you say so.",
    { Count: { Broken: 0 } count } => $"All {count.Files} pieces are there, and none is broken.",
    { Looked: { } looked } => string.Create(CultureInfo.InvariantCulture, $"This is the last version. Somebody has looked at {looked:HH:mm}."),
    _ when delivery.Habit == Habit.Never => "Nobody looks for new versions, unless you do.",
    _ => "Nobody has looked yet.",
  };

  /// <summary>Why this copy stays as it is, and what to do about it. Null if it doesn't have to.</summary>
  private static string? WhatIsInTheWay(Delivery delivery) => delivery.Obstacle switch {
    Obstacle.NotAPackage => "Somebody has built this copy by hand. It stays as it is.",
    Obstacle.SomebodyElses => "This copy came with a package manager, and that one brings the updates too.",
    Obstacle.Translocated => "macOS runs the game from a hiding place. Put it into Applications with the Finder, and it will update itself.",
    Obstacle.PrivateFolder => "The game doesn't touch anything in this folder without asking. Put it into Applications, and it will update itself.",
    Obstacle.NotWritable => "The game may not change anything in its own folder. Move it to a folder of yours, and it will update itself.",
    _ => null,
  };

  private static string WhatWentWrong(Delivery delivery) => delivery.Update.Trouble switch {
    Trouble.Offline when delivery.Update.Total > 0 => "The connection is gone. What has arrived stays, and the rest comes when it's back.",
    Trouble.Offline => "Nobody answers. It will try again by itself.",
    Trouble.Missing => "Something is missing in this release. It isn't your fault, and it will try again.",
    Trouble.Forged => "What arrived isn't what was promised, and none of it was used. It will try again.",
    Trouble.NoRoom => "There is no room for it on the disk. Make some, and it goes on from here.",
    Trouble.NotWritable => "The game may not change anything in its own folder any more. Move it to a folder of yours.",
    Trouble.Held => "Something was holding the files of the game, maybe an antivirus. Nothing has changed, and it will try again.",
    Trouble.Forbidden => "Your system doesn't let the game replace itself. Close it, and put the new one in the place of the old one by hand.",
    Trouble.InTheWay => "In the folder of the game there is something of yours, right where a new piece has to go. Give it another place.",
    Trouble.DoesNotStart => $"{New(delivery)} doesn't start on this computer. You still have {delivery.Version}, and nothing is lost.",
    Trouble.OpenTwice => "The game is open twice. Close the other one first.",
    _ => "Something went wrong, and nobody knows what. Everything is as it was.",
  };

  /// <summary>Why this one isn't like the others: people who play together have to change together. Null if it's like the others.</summary>
  public static string? Warning(Delivery delivery) => delivery is { IsForeign: true, Update.Stage: not Stage.Returned } ? "It speaks another language: you can only play with people, and on servers, that have it too." : null;

  /// <summary>What the button does, and what is written on it.</summary>
  public static (ParcelDeed Deed, string Text) Button(Delivery delivery) => delivery.Update switch {
    _ when delivery.Obstacle is Obstacle.NotAPackage or Obstacle.SomebodyElses => (ParcelDeed.None, ""),
    { News: null } => (ParcelDeed.None, ""),
    _ when delivery.Obstacle != Obstacle.None => (ParcelDeed.Download, "Open the download page"),
    { Trouble: Trouble.Forbidden } => (ParcelDeed.ShowByHand, "Show me"),
    { Stage: Stage.Returned, Trouble: Trouble.DoesNotStart } => (ParcelDeed.TryAgain, "Try it again"),
    // Nothing interrupts a match, not even whoever wants to.
    { Stage: Stage.Ready } when delivery.IsPlaying => (ParcelDeed.None, ""),
    { Stage: Stage.Ready } => (ParcelDeed.Restart, "Restart now"),
    { Trouble: not Trouble.None } => (ParcelDeed.TryNow, "Try now"),
    { Stage: Stage.Found } => (ParcelDeed.BringIt, "Bring it in"),
    _ => (ParcelDeed.None, ""),
  };
}
