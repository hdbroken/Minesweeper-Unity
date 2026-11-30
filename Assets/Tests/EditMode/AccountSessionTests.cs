using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Minesweeper.Accounts;
using Minesweeper.Persistence;
using NUnit.Framework;

public sealed class AccountSessionTests
{
    private static readonly DateTimeOffset TestTime = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private const string SyntheticIssuer = "fake-provider";
    private const string SyntheticUser = "synthetic-user-A";
    private string _directory;
    private Guid _guestId;
    private DateTimeOffset _utcNow;
    private string AssociationPath => Path.Combine(_directory, "account-association.bin");

    [SetUp]
    public void SetUp()
    {
        _directory = Path.Combine(Path.GetTempPath(), "MinesweeperAccounts-" + Guid.NewGuid().ToString("N"));
        _guestId = Guid.NewGuid();
        _utcNow = TestTime;
        Directory.CreateDirectory(_directory);
    }

    [TearDown]
    public void TearDown()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public async Task ProductionFallbackLeavesGuestStorageUntouched()
    {
        AccountSession session = new AccountSession(_directory, _guestId);

        Assert.That(session.State, Is.EqualTo(AccountState.Guest));
        Assert.That(await session.InitializeAsync(), Is.EqualTo(AccountResult.Unavailable));
        Assert.That(session.State, Is.EqualTo(AccountState.Unavailable));
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Unavailable));
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.VerificationRequired));
        Assert.That(Directory.GetFileSystemEntries(_directory), Is.Empty);
    }

    [Test]
    public async Task RestoreSuppressesOverlapAndSignInWhileVerified()
    {
        TaskCompletionSource<AccountReply> pending = new TaskCompletionSource<AccountReply>();
        FakeProvider provider = new FakeProvider((_, _) => pending.Task);
        AccountSession session = Create(provider);

        Task<AccountResult> restore = session.InitializeAsync();
        Assert.That(session.State, Is.EqualTo(AccountState.Initializing));
        Assert.That(await session.InitializeAsync(), Is.EqualTo(AccountResult.Busy));
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Busy));
        pending.SetResult(Verified());
        Assert.That(await restore, Is.EqualTo(AccountResult.Verified));
        Assert.That(session.State, Is.EqualTo(AccountState.Verified));
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(provider.Calls, Is.EqualTo(1));
        Assert.That(File.Exists(AssociationPath), Is.False);
    }

    [Test]
    public async Task UnverifiedIdentityAndExpiredProofCannotLink()
    {
        AccountReply reply = new AccountReply(AccountResult.Unverified, SyntheticIssuer, SyntheticUser);
        AccountSession session = Create(new FakeProvider((_, _) => Task.FromResult(reply)));

        Assert.That(await session.InitializeAsync(), Is.EqualTo(AccountResult.Unverified));
        Assert.That(session.State, Is.EqualTo(AccountState.Unverified));
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.VerificationRequired));

        reply = Verified();
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        _utcNow = TestTime.AddMinutes(1);
        Assert.That(session.State, Is.EqualTo(AccountState.Unverified));
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Unverified));
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.VerificationRequired));
        Assert.That(session.HasMatchingLocalAssociation, Is.False);
        Assert.That(File.Exists(AssociationPath), Is.False);
    }

    [Test]
    public async Task CancellationReturnsToGuestAndIgnoresLateSuccess()
    {
        TaskCompletionSource<AccountReply> pending = new TaskCompletionSource<AccountReply>();
        AccountSession session = Create(new FakeProvider((_, _) => pending.Task));
        using (CancellationTokenSource cancellation = new CancellationTokenSource())
        {
            Task<AccountResult> signIn = session.SignInAsync(cancellation.Token);
            Assert.That(session.State, Is.EqualTo(AccountState.Working));
            Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Busy));
            cancellation.Cancel();
            Assert.That(await signIn, Is.EqualTo(AccountResult.Cancelled));
        }

        pending.SetResult(Verified());
        Assert.That(session.State, Is.EqualTo(AccountState.Guest));
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.VerificationRequired));
    }

    [Test]
    public async Task TimeoutDiscardsLateSuccessAfterNewSignIn()
    {
        TaskCompletionSource<AccountReply> late = new TaskCompletionSource<AccountReply>();
        Task<AccountReply> next = late.Task;
        CancellationToken providerToken = default;
        AccountSession session = Create(new FakeProvider((_, token) =>
        {
            providerToken = token;
            return next;
        }), TimeSpan.FromMilliseconds(50));

        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.TimedOut));
        Assert.That(providerToken.IsCancellationRequested, Is.True);
        Assert.That(session.State, Is.EqualTo(AccountState.Error));

        next = Task.FromResult(Verified("synthetic-user-B"));
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        late.SetResult(Verified());
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.Linked));
        AccountSession obsolete = Create(new FakeProvider((_, _) => Task.FromResult(Verified())));
        Assert.That(await obsolete.InitializeAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(obsolete.HasMatchingLocalAssociation, Is.False);
    }

    [Test]
    public async Task ProviderFailureAndLateFaultExposeOnlySanitizedResult()
    {
        TaskCompletionSource<AccountReply> pending = new TaskCompletionSource<AccountReply>();
        FakeProvider provider = new FakeProvider((_, _) => pending.Task);
        AccountSession session = Create(provider, TimeSpan.FromMilliseconds(50));
        string log = string.Empty;
        UnityEngine.Application.LogCallback capture = (message, stack, _) => log += message + stack;
        UnityEngine.Application.logMessageReceived += capture;
        try
        {
            Assert.That(await session.InitializeAsync(), Is.EqualTo(AccountResult.TimedOut));
            pending.SetException(new InvalidOperationException(SyntheticUser));
            provider.Handler = (_, _) => throw new InvalidOperationException(SyntheticUser);
            Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Failed));
            Assert.That(session.State, Is.EqualTo(AccountState.Error));
            Assert.That(log, Does.Not.Contain(SyntheticUser));
        }
        finally
        {
            UnityEngine.Application.logMessageReceived -= capture;
        }
    }

    [Test]
    public async Task ProviderCancellationReturnsToGuestAndFailedSignOutRevokesLocalProof()
    {
        AccountReply reply = new AccountReply(AccountResult.Cancelled);
        AccountSession session = Create(new FakeProvider((_, _) => Task.FromResult(reply)));

        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Cancelled));
        Assert.That(session.State, Is.EqualTo(AccountState.Guest));
        reply = Verified();
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.Linked));

        reply = new AccountReply(AccountResult.Failed);
        Assert.That(await session.SignOutAsync(), Is.EqualTo(AccountResult.Failed));
        Assert.That(session.State, Is.EqualTo(AccountState.Error));
        Assert.That(session.HasMatchingLocalAssociation, Is.False);
        Assert.That(File.Exists(AssociationPath), Is.True);
    }

    [Test]
    public async Task ExplicitLinkSurvivesRestartAndSwitchWithoutChangingGuestOrPreferences()
    {
        GuestProfileSession profile = GuestProfileSession.Open(_directory);
        _guestId = profile.Snapshot.GuestId;
        Guid matchId = Guid.NewGuid();
        MatchConfiguration configuration = new MatchConfiguration(MatchDifficulty.Custom, LegacyThemeIds.Space, 6, 7, 12);
        SavedMatchState match = new SavedMatchState(SavedMatchState.CurrentSchemaVersion, matchId, configuration, 0,
            Board.GenerationVersion, null, 0, CellInteractionMode.Question, false,
            Array.Empty<int>(), new[] { 41 }, new[] { 40 });
        Assert.That(profile.TryCreatePendingMatch(match), Is.True);
        PlayerPreferencesSession preferences = PlayerPreferencesSession.Open(_directory);
        Assert.That(preferences.TryCommit(), Is.True);
        string profilePath = Path.Combine(_directory, "guest.json");
        string preferencesPath = Path.Combine(_directory, "preferences.json");
        byte[] profileBytes = File.ReadAllBytes(profilePath);
        byte[] backupBytes = File.ReadAllBytes(profilePath + ".bak");
        byte[] preferenceBytes = File.ReadAllBytes(preferencesPath);

        AccountReply reply = Verified();
        FakeProvider provider = new FakeProvider((operation, _) => Task.FromResult(operation == AccountOperation.SignOut
            ? new AccountReply(AccountResult.Guest) : reply));
        AccountSession session = Create(provider);

        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(session.HasMatchingLocalAssociation, Is.False);
        Assert.That(File.Exists(AssociationPath), Is.False);
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.Linked));
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.AlreadyLinked));
        byte[] associationBytes = File.ReadAllBytes(AssociationPath);
        Assert.That(Encoding.UTF8.GetString(associationBytes), Does.Not.Contain(SyntheticUser));
        Assert.That(Encoding.UTF8.GetString(associationBytes), Does.Not.Contain(SyntheticIssuer));
        Assert.That(await session.SignOutAsync(), Is.EqualTo(AccountResult.Guest));
        Assert.That(session.HasMatchingLocalAssociation, Is.False);

        session = Create(provider);
        Assert.That(session.State, Is.EqualTo(AccountState.Guest));
        Assert.That(session.HasMatchingLocalAssociation, Is.False);
        Assert.That(await session.InitializeAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(session.HasMatchingLocalAssociation, Is.True);

        Assert.That(await session.SignOutAsync(), Is.EqualTo(AccountResult.Guest));
        reply = Verified("synthetic-user-B");
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(session.HasMatchingLocalAssociation, Is.False);
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.Conflict));
        Assert.That(File.ReadAllBytes(AssociationPath), Is.EqualTo(associationBytes));
        Assert.That(File.ReadAllBytes(profilePath), Is.EqualTo(profileBytes));
        Assert.That(File.ReadAllBytes(profilePath + ".bak"), Is.EqualTo(backupBytes));
        Assert.That(File.ReadAllBytes(preferencesPath), Is.EqualTo(preferenceBytes));

        GuestProfileSession restored = GuestProfileSession.Open(_directory);
        Assert.That(restored.Snapshot.GuestId, Is.EqualTo(_guestId));
        Assert.That(restored.PendingMatch.MatchId, Is.EqualTo(matchId));
    }

    [Test]
    public async Task DifferentGuestAndCorruptRecordsFailClosed()
    {
        FakeProvider provider = new FakeProvider((_, _) => Task.FromResult(Verified()));
        AccountSession session = Create(provider);
        await session.SignInAsync();
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.Linked));

        _guestId = Guid.NewGuid();
        AccountSession differentGuest = Create(provider);
        await differentGuest.SignInAsync();
        Assert.That(differentGuest.HasMatchingLocalAssociation, Is.False);
        Assert.That(differentGuest.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.Conflict));

        byte[] corrupt = { 2 };
        File.WriteAllBytes(AssociationPath, corrupt);
        Assert.That(session.HasMatchingLocalAssociation, Is.False);
        Assert.That(session.ConfirmLocalAssociation(), Is.EqualTo(AssociationResult.StorageUnavailable));
        Assert.That(File.ReadAllBytes(AssociationPath), Is.EqualTo(corrupt));
    }

    private AccountSession Create(FakeProvider provider, TimeSpan? timeout = null)
    {
        return new AccountSession(provider, _directory, _guestId, timeout ?? TimeSpan.FromSeconds(3), () => _utcNow);
    }

    private static AccountReply Verified(string user = SyntheticUser)
    {
        return new AccountReply(AccountResult.Verified, SyntheticIssuer, user, TestTime.AddMinutes(1));
    }

    private sealed class FakeProvider : IAccountProvider
    {
        public Func<AccountOperation, CancellationToken, Task<AccountReply>> Handler { get; set; }
        public int Calls { get; private set; }

        public FakeProvider(Func<AccountOperation, CancellationToken, Task<AccountReply>> handler)
        {
            Handler = handler;
        }

        public Task<AccountReply> ExecuteAsync(AccountOperation operation, CancellationToken cancellation)
        {
            Calls++;
            return Handler(operation, cancellation);
        }
    }
}
