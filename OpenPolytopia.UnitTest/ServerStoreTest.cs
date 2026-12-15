namespace OpenPolytopia;

using Server;
using Shouldly;

public class ServerStoreTest : IDisposable {
  private const string USERNAME = "Tester";
  private const string PASSWORD = "correct horse battery";
  private readonly TempDatabase _db = new();

  private ServerStore Open(TimeProvider? time = null) => new(_db.Path, time);
  public void Dispose() { GC.SuppressFinalize(this); _db.Dispose(); }

  [Fact]
  public void RegisterReturnsAccountSessionDistinctIdsAndRejectsDuplicates() {
    using var store = Open();
    var reg = store.Register(USERNAME, PASSWORD);
    (reg.Account.Id, reg.Account.Username, reg.Account.DisplayName).ShouldBe((1u, "tester", USERNAME));
    reg.Token.ShouldNotBeNullOrWhiteSpace();
    store.Resume(reg.Token).ShouldNotBeNull().Id.ShouldBe(reg.Account.Id);
    store.Register("second_user", PASSWORD).Account.Id.ShouldNotBe(reg.Account.Id);
    Should.Throw<ArgumentException>(() => store.Register("tEsTeR", PASSWORD));
    Should.Throw<ArgumentException>(() => store.Register("TESTER", "a different password"));
    store.Login("tester", PASSWORD).ShouldNotBeNull().Account.Id.ShouldBe(reg.Account.Id);
    store.Login("tester", "a different password").ShouldBeNull();
    store.Register("shortest", new string('x', 12)).ShouldNotBeNull();
    store.Register("longest", new string('x', 128)).ShouldNotBeNull();

    var login = store.Login("TESTER", PASSWORD).ShouldNotBeNull();
    (login.Account.Id, login.Account.DisplayName, login.Token != reg.Token).ShouldBe((reg.Account.Id, USERNAME, true));
    store.Resume(login.Token).ShouldNotBeNull();
    store.Resume(reg.Token).ShouldNotBeNull();
  }

  [Theory]
  [InlineData("")]
  [InlineData("ab")]
  [InlineData("this_username_is_way_too_long_to_be_accepted")]
  [InlineData("has space")]
  [InlineData("has-dash")]
  [InlineData("\u00fc\u00f1\u00ef\u00e7\u00f6\u00e9")]
  public void RegisterRejectsAnInvalidUsername(string username) {
    using var store = Open();
    Should.Throw<ArgumentException>(() => store.Register(username, PASSWORD));
  }

  [Theory]
  [InlineData(0)]
  [InlineData(5)]
  [InlineData(11)]
  [InlineData(129)]
  public void RegisterRejectsInvalidPasswordLength(int length) {
    using var store = Open();
    Should.Throw<ArgumentException>(() => store.Register(USERNAME, new string('x', length)));
  }

  [Theory]
  [InlineData(USERNAME, "wrong password!")]
  [InlineData("nobody", PASSWORD)]
  [InlineData("ab", PASSWORD)]
  [InlineData("has space", PASSWORD)]
  [InlineData(USERNAME, "short")]
  public void LoginRejectsInvalidCredentialsWithoutThrowing(string username, string password) {
    using var store = Open();
    store.Register(USERNAME, PASSWORD);
    store.Login(username, password).ShouldBeNull();
  }

  [Fact]
  public void SessionsValidateTokensLogoutAndExpiration() {
    var clock = new ManualTimeProvider(DateTimeOffset.UnixEpoch);
    string expiredToken;
    using (var store = Open(clock)) {
      var reg = store.Register(USERNAME, PASSWORD);
      var other = store.Login(USERNAME, PASSWORD).ShouldNotBeNull();
      string[] badTokens = [
        "", "not base64 at all!", Convert.ToBase64String(new byte[16]),
        Convert.ToBase64String(new byte[32]), (reg.Token[0] == 'A' ? 'B' : 'A') + reg.Token[1..]
      ];
      foreach (var bad in badTokens) store.Resume(bad).ShouldBeNull();
      (store.Logout(reg.Token), store.Resume(reg.Token) == null, store.Logout(reg.Token), store.Logout("garbage"))
        .ShouldBe((true, true, false, false));
      store.Resume(other.Token).ShouldNotBeNull();

      clock.Advance(ServerStore.SessionLifetime - TimeSpan.FromMinutes(1));
      store.Resume(other.Token).ShouldNotBeNull();
      clock.Advance(TimeSpan.FromMinutes(2));
      store.Resume(other.Token).ShouldBeNull();
      var renewed = store.Login(USERNAME, PASSWORD).ShouldNotBeNull();
      store.Resume(renewed.Token).ShouldNotBeNull();
      expiredToken = renewed.Token;
    }
    clock.Advance(ServerStore.SessionLifetime + TimeSpan.FromDays(1));
    using var restarted = Open(clock);
    restarted.Resume(expiredToken).ShouldBeNull();
  }

  [Fact]
  public void AccountsIdsStateSchemaAndDisposal() {
    uint accountId;
    string token;
    using (var store = Open()) {
      store.LoadState().ShouldBeNull();
      var reg = store.Register(USERNAME, PASSWORD);
      (accountId, token) = (reg.Account.Id, reg.Token);
      store.SaveState("""{"turn":1}""");
      store.SaveState("""{"turn":12,"games":[]}""");
      store.LoadState().ShouldBe("""{"turn":12,"games":[]}""");
    }
    using (Open()) { }
    var restarted = Open();
    var resumed = restarted.Resume(token).ShouldNotBeNull();
    (resumed.Id, resumed.Username, resumed.DisplayName).ShouldBe((accountId, "tester", USERNAME));
    restarted.Login(USERNAME, PASSWORD).ShouldNotBeNull().Account.Id.ShouldBe(accountId);
    restarted.Login(USERNAME, "wrong password!").ShouldBeNull();
    restarted.Register("second_user", PASSWORD).Account.Id.ShouldBeGreaterThan(accountId);
    restarted.LoadState().ShouldBe("""{"turn":12,"games":[]}""");
    restarted.Dispose();
    restarted.Dispose();
    Should.Throw<ObjectDisposedException>(() => restarted.LoadState());
    _db.ExecSql($"PRAGMA user_version = {ServerStore.SCHEMA_VERSION + 1};");
    Should.Throw<InvalidOperationException>(() => Open());
  }
}
