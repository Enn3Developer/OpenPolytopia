namespace OpenPolytopia;

using Common.Network.Packets;
using Server;
using Shouldly;

public class AuthenticationFlowTest {
  [Fact]
  public async Task DuplicateLoginKeepsSessionAndLogoutRevokesToken() {
    await using var server = await TestServer.StartTempAsync();
    using var client = await server.RegisterAsync("duplicate_login", unique: false);
    var (playerId, token) = (client.AccountId, client.Token);

    var repeated = await client.LoginAsync("duplicate_login");
    (repeated.Ok, repeated.PlayerId, repeated.Token).ShouldBe((true, playerId, token));
    (await client.GetLobbiesAsync()).Lobbies.ShouldBeEmpty();

    (await client.RequestAsync<AuthenticationPacket>(new LogoutPacket())).Ok.ShouldBeFalse();
    (await client.ResumeAsync(token)).Ok.ShouldBeFalse();
    (await client.LoginAsync("duplicate_login")).Ok.ShouldBeTrue();
  }

  [Fact]
  public async Task RateLimitedResumeIsRetryableAndDoesNotRevokeTheToken() {
    using var db = new TempDatabase();
    AuthResult registered;
    using (var store = new ServerStore(db.Path)) registered = store.Register("retry_player", TestGames.PASSWORD);

    await using var server = await TestServer.StartAsync(db.Path);
    using var client = await server.ConnectAsync();
    for (var i = 0; i < 60; i++) {
      var invalid = await client.ResumeAsync("invalid");
      (invalid.Ok, invalid.Retryable).ShouldBe((false, false));
    }

    var limited = await client.ResumeAsync(registered.Token);
    (limited.Ok, limited.Retryable).ShouldBe((false, true));
    using var check = new ServerStore(db.Path);
    check.Resume(registered.Token)!.Id.ShouldBe(registered.Account.Id);
  }
}
