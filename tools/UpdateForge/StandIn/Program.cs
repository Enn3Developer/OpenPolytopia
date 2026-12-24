using OpenPolytopia.Updates;

// Plays the part of the game for the tests of the updates: it does what the game does when it starts and when it closes, and it
// has no engine that would take its time. Its versions are only different in their package. Besides the arguments of a Rehearsal,
// --stay=<milliseconds> says how long somebody plays with it, and --late=<milliseconds> how long it thinks about what it is before
// it looks around.

var game = Installation.Of(Environment.ProcessPath!);
var born = game.Card?.Version;
var manners = Rehearsal.MannersOf(game)?.Split(' ') ?? [];

// What an engine does before the first line of the game: it takes its time, and with some graphics cards it falls over, or never comes
// back. Without a window it needs no graphics card at all: whoever tries it like that finds nothing wrong with it.
Thread.Sleep(Milliseconds("engine="));
if (Errand.In(args) == null) {
  if (manners.Contains("falls")) return 139;
  if (manners.Contains("stuck")) Thread.Sleep(Timeout.Infinite);
}
// The game only reads its note now, and by now it can be the one of another version.
game = Installation.Of(Environment.ProcessPath!);
var version = game.Card?.Version ?? "none";

if (Errand.In(args) is { } errand) {
  // Something has happened to it since it was tried.
  if (manners.Contains("lost") && errand.Kind == ErrandKind.Install) return 1;
  if (errand.Kind == ErrandKind.Install) new Handover(Installation.Of(errand.Target), errand.Log).Run(errand);
  else if (!manners.Contains("mute")) Handover.Say(errand, version);
  return 0;
}

if (Rehearsal.In(args) is not { } rehearsal) return 2;
Thread.Sleep(Number("--late="));
var hold = game.Hold();
var handover = new Handover(game, rehearsal.Log, born);
if (handover.Arrive(args, LetGo, rehearsal.Patience) == Arrival.Leave) {
  // An engine also takes its time to close.
  Thread.Sleep(Milliseconds("leave="));
  return 0;
}
Say($"PLAYING {version}{(born == version ? "" : $", and it was {born} when it was started")}");
if (manners.Contains("crash")) return 1;
if (manners.Contains("hang")) Thread.Sleep(Timeout.Infinite);
// How long it takes until there is something to see.
Thread.Sleep(Milliseconds("screen="));
var hasPassed = handover.Pass();
// If it couldn't be written down, somebody tries again as long as the game is open.
using var again = new Timer(_ => { lock (handover) hasPassed = hasPassed || handover.Pass(); }, null, 200, 200);

using (var keys = Keyring.Of(rehearsal.Key)) {
  await using var updater = new Updater(game, "1", rehearsal.Feed, keys, Habit.OnTheirOwn, rehearsal.Log) { FirstLook = TimeSpan.Zero, IsBlind = rehearsal.IsBlind };
  updater.Start();
  // Nobody waits for ever, not even in a test.
  for (var end = DateTime.UtcNow.AddMinutes(1); updater.WhatNow == WhatNow.Wait && DateTime.UtcNow < end;) Thread.Sleep(20);
  if (rehearsal.IsNow && updater.WhatNow == WhatNow.Restart && updater.Restart(args, LetGo, rehearsal.Patience)) return 0;
  Say(Rehearsal.Verdict(version, updater.Status));
  updater.Leave();
}
Thread.Sleep(Number("--stay="));
Say($"CLOSED {version}");
return 0;

void Say(string line) => Handover.Write(rehearsal.Log, line);

int Number(string name) => int.TryParse(args.FirstOrDefault(argument => argument.StartsWith(name, StringComparison.Ordinal))?[name.Length..], out var number) ? number : 0;

void LetGo(bool isFree) {
  hold?.Dispose();
  hold = isFree ? null : game.Hold();
}

// Manners can have numbers: "engine=1000 screen=500".
int Milliseconds(string what) => manners.FirstOrDefault(word => word.StartsWith(what, StringComparison.Ordinal)) is { } word ? int.Parse(word[what.Length..], System.Globalization.CultureInfo.InvariantCulture) : 0;
