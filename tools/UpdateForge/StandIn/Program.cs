using OpenPolytopia.Updates;

// Plays the part of the game for the tests of the updates: it does what the game does when it starts and when it closes, and it
// has no engine that would take its time. The versions of it are only different in their package.
//
//   --log=<file>       where it says what happens
//   --stay=<ms>        how long somebody plays with it
//   --feed= --key=     where the updates come from, and who signs them
//   --restart          "Restart now" as soon as there is something new; without this it's put in place on the way out
//   --blind            the new version isn't tried first

var game = Installation.Of(Environment.ProcessPath!);
var version = game.Card?.Version ?? "none";
var manners = game.CardFile is { } card && Path.Combine(Path.GetDirectoryName(card)!, "manners.txt") is var file && File.Exists(file) ? File.ReadAllText(file).Trim() : "";
var log = Option("--log=");

if (Errand.In(args) is { } errand) {
  if (errand.Kind == ErrandKind.Install) new Handover(Installation.Of(errand.Target), errand.Log).Run(errand);
  else if (manners != "mute") Handover.Say(errand, version);
  return 0;
}

var hold = game.Hold();
var handover = new Handover(game, log);
if (handover.Arrive(args, () => hold?.Dispose(), Patience()) == Arrival.Leave) return 0;
Handover.Write(log, $"PLAYING {version}");
if (manners == "crash") return 1;
if (manners == "hang") Thread.Sleep(Timeout.Infinite);
Thread.Sleep(50);
if (handover.Pass()) Handover.Write(log, $"PASSED {version}");

if (Option("--feed=") is { } address) {
  using var keys = Keyring.Of(Option("--key=")!);
  await using var updater = new Updater(game, "1", Feed.ForTest(address)!, keys, Habit.OnTheirOwn, log) { FirstLook = TimeSpan.Zero, IsBlind = args.Contains("--blind") };
  updater.Start();
  while (updater.WhatNow == WhatNow.Wait) Thread.Sleep(20);
  if (updater.WhatNow == WhatNow.Restart && args.Contains("--restart") && updater.Restart(args, free => { if (free) hold?.Dispose(); else hold = game.Hold(); }, Patience())) return 0;
  Handover.Write(log, $"DONE {version} {updater.Status.Stage} {updater.Status.News?.Version} {updater.Status.Trouble}");
  updater.Leave();
}
else handover.TidyUp();
Thread.Sleep(int.TryParse(Option("--stay="), out var stay) ? stay : 0);
Handover.Write(log, $"CLOSED {version}");
return 0;

int Patience() => int.TryParse(Option("--patience="), out var seconds) ? seconds : 20;
string? Option(string name) => args.FirstOrDefault(argument => argument.StartsWith(name, StringComparison.Ordinal))?[name.Length..];
