using OpenPolytopia.Updates;

// Plays the part of the game for the tests of the updates: it does what the game does when it starts and when it closes, and it
// has no engine that would take its time. Its versions are only different in their package. Besides the arguments of a Rehearsal,
// --stay=<milliseconds> says how long somebody plays with it.

var game = Installation.Of(Environment.ProcessPath!);
var version = game.Card?.Version ?? "none";
var manners = Rehearsal.MannersOf(game);

if (Errand.In(args) is { } errand) {
  if (errand.Kind == ErrandKind.Install) new Handover(Installation.Of(errand.Target), errand.Log).Run(errand);
  else if (manners != "mute") Handover.Say(errand, version);
  return 0;
}

if (Rehearsal.In(args) is not { } rehearsal) return 2;
var hold = game.Hold();
var handover = new Handover(game, rehearsal.Log);
if (handover.Arrive(args, () => hold?.Dispose(), rehearsal.Patience) == Arrival.Leave) return 0;
Say($"PLAYING {version}");
if (manners == "crash") return 1;
if (manners == "hang") Thread.Sleep(Timeout.Infinite);
Thread.Sleep(50);
if (handover.Pass()) Say($"PASSED {version}");

using (var keys = Keyring.Of(rehearsal.Key)) {
  await using var updater = new Updater(game, "1", rehearsal.Feed, keys, Habit.OnTheirOwn, rehearsal.Log) { FirstLook = TimeSpan.Zero, IsBlind = rehearsal.IsBlind };
  updater.Start();
  // Nobody waits for ever, not even in a test.
  for (var end = DateTime.UtcNow.AddMinutes(1); updater.WhatNow == WhatNow.Wait && DateTime.UtcNow < end;) Thread.Sleep(20);
  if (rehearsal.IsNow && updater.WhatNow == WhatNow.Restart && updater.Restart(args, free => { if (free) hold?.Dispose(); else hold = game.Hold(); }, rehearsal.Patience)) return 0;
  Say(Rehearsal.Verdict(version, updater.Status));
  updater.Leave();
}
Thread.Sleep(int.TryParse(args.FirstOrDefault(argument => argument.StartsWith("--stay=", StringComparison.Ordinal))?["--stay=".Length..], out var stay) ? stay : 0);
Say($"CLOSED {version}");
return 0;

void Say(string line) => Handover.Write(rehearsal.Log, line);
