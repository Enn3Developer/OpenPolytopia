namespace OpenPolytopia;

using System.Globalization;
using Updates;

/// <summary>The one thing that makes sense to do with a parcel at a certain moment.</summary>
internal enum ParcelDeed { None, BringIt, PutItIn, Restart, TryNow, TryAgain, ShowByHand, Download }

/// <summary>What is said about a new version. Nobody has to know what a protocol is, and nobody gets to see an error of the computer.</summary>
internal static class ParcelWords {
  private const double MEGABYTE = 1_000_000.0;

  private static string New(Delivery delivery) => delivery.Update.News?.Version ?? "the new version";

  /// <summary>How much of something, for people: whole megabytes, unless there is less than one.</summary>
  public static string Size(long bytes) => bytes < MEGABYTE ? "under 1 MB" : string.Create(CultureInfo.InvariantCulture, $"{bytes / MEGABYTE:0} MB");

  private static string Progress(UpdateStatus update) => string.Create(CultureInfo.InvariantCulture, $"{update.Done / MEGABYTE:0} of {Size(update.Total)}");

  /// <summary>Where things are, in one line.</summary>
  public static string Line(Delivery delivery) => delivery.Update switch {
    _ when WhatIsInTheWay(delivery) is { } reason => reason,
    { Trouble: not Trouble.None } => WhatWentWrong(delivery),
    { Stage: Stage.Looking } => "Checking for updates...",
    { Stage: Stage.Counting } => "Going over the files. One moment.",
    { Stage: Stage.Found } => $"We have {New(delivery)} waiting for your OK.",
    { Stage: Stage.Arriving, IsRepair: true } => "A few files were damaged. Downloading fresh ones now.",
    { Stage: Stage.Arriving, Total: 0 } => "Seeing which files you already have.",
    { Stage: Stage.Arriving } update => $"{Progress(update)} downloaded. Play on while it finishes.",
    { Stage: Stage.Trying } => "Everything is here. Making sure the new version starts.",
    { Stage: Stage.Ready, IsRepair: true } => "Fresh files are ready. They'll swap in next time you open the game.",
    { Stage: Stage.Ready } when delivery.IsWelcome => "Update ready. It installs itself the next time you open the game.",
    { Stage: Stage.Ready } => "Downloaded, still wrapped until you say yes.",
    { Count: { Broken: 0 } count } => $"All {count.Files} files are here, not a scratch on them.",
    { Looked: { } looked } => string.Create(CultureInfo.InvariantCulture, $"You have the latest version. Checked the door at {looked:HH:mm}."),
    _ when delivery.Habit == Habit.Never => "Auto-checks are off. Check whenever you like.",
    _ => "Haven't checked yet.",
  };

  /// <summary>Why this copy stays as it is, and what to do about it. Null if it doesn't have to.</summary>
  private static string? WhatIsInTheWay(Delivery delivery) => delivery.Obstacle switch {
    Obstacle.NotAPackage => "This copy was built by hand, so it won't auto-update.",
    Obstacle.SomebodyElses => "Your package manager brought this copy, so it handles updates too.",
    Obstacle.Translocated => "macOS runs this copy from a temporary spot. Move it to Applications with Finder for auto-updates.",
    Obstacle.PrivateFolder => "The game won't touch this folder without permission. Move it to Applications for auto-updates.",
    Obstacle.NotWritable => "This folder is read-only. Move the game to a folder you can write in for auto-updates.",
    _ => null,
  };

  private static string WhatWentWrong(Delivery delivery) => delivery.Update.Trouble switch {
    Trouble.Offline when delivery.Update.Total > 0 => "Connection dropped. We kept what arrived; the rest resumes once you're online.",
    Trouble.Offline => "No reply from the server. We'll try again.",
    Trouble.Missing => "Files are missing from this parcel. Not your fault. We'll try again on our own.",
    Trouble.Forged => "This parcel didn't match the order, so we kept none of it. We'll try again.",
    Trouble.NoRoom => "Out of disk space. Free some room to pick up right where you left off.",
    Trouble.NotWritable => "The game lost write access to its folder. Move it to a folder you can write in.",
    Trouble.Held => "Another app has the game files locked (maybe an antivirus). Nothing changed; we'll try again.",
    Trouble.Forbidden => "Your system won't let the game replace itself. Close it and swap the old copy for the new one by hand.",
    Trouble.InTheWay => "One of your files in the game folder is in the way of a new update file. Move it elsewhere.",
    Trouble.DoesNotStart => $"Couldn't start {New(delivery)} on this computer. {delivery.Version} is still intact, nothing lost.",
    Trouble.OpenTwice => "Two copies of the game are open. Close the other one.",
    _ => "Something went wrong on the way. Nothing changed.",
  };

  /// <summary>Why this one isn't like the others: people who play together have to change together. Null if it's like the others.</summary>
  public static string? Warning(Delivery delivery) => delivery is { IsForeign: true, Update.Stage: not Stage.Returned } ? "You can only play online with players and servers on the same version." : null;

  /// <summary>What the button does, and what is written on it.</summary>
  public static (ParcelDeed Deed, string Text) Button(Delivery delivery) => delivery.Update switch {
    _ when delivery.Obstacle is Obstacle.NotAPackage or Obstacle.SomebodyElses => (ParcelDeed.None, ""),
    { News: null } => (ParcelDeed.None, ""),
    _ when delivery.Obstacle != Obstacle.None => (ParcelDeed.Download, "Open download page"),
    { Trouble: Trouble.Forbidden } => (ParcelDeed.ShowByHand, "Show me"),
    { Stage: Stage.Returned, Trouble: Trouble.DoesNotStart } => (ParcelDeed.TryAgain, "Try again"),
    // Nothing interrupts a match, not even whoever wants to.
    { Stage: Stage.Ready } when delivery.IsPlaying => (ParcelDeed.None, ""),
    { Stage: Stage.Ready } => (ParcelDeed.Restart, "Restart now"),
    { Trouble: not Trouble.None } => (ParcelDeed.TryNow, "Try now"),
    { Stage: Stage.Found } => (ParcelDeed.BringIt, "Download now"),
    _ => (ParcelDeed.None, ""),
  };
}
