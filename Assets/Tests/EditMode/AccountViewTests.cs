using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Minesweeper.Accounts;
using Minesweeper.Persistence;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

public sealed class AccountViewTests : ProfilePlayModeTests
{
    private const string Issuer = "fake-provider";
    private const string Subject = "synthetic-account";
    private static readonly DateTimeOffset Now = new DateTimeOffset(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [UnityTest]
    public IEnumerator SavedAccountMenuHandlesOfflineCancellationNavigationAndDeletion()
    {
        PrepareProfileRoot();
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            "Assets/Scenes/MainScene.unity", new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        // Create captured locals after EnterPlayMode has reloaded the test domain.
        IEnumerator steps = ExerciseAccountMenu();
        while (steps.MoveNext())
        {
            yield return steps.Current;
        }
    }

    private static IEnumerator ExerciseAccountMenu()
    {
        MonoBehaviour menu = null;
        yield return Until(() =>
        {
            menu = FindMenu();
            return menu != null;
        });
        GameObject page = Reference<GameObject>(menu, "_accountPage");
        Type viewType = Type.GetType("AccountView, Assembly-CSharp", throwOnError: true);
        Click(menu, "_accountButton");
        MonoBehaviour view = (MonoBehaviour)page.GetComponent(viewType);
        Assert.That(view != null, Is.True, "Saved AccountView component");
        TMP_Text status = Reference<TMP_Text>(view, "_status");
        Assert.That(view.isActiveAndEnabled, Is.True);
        const BindingFlags InstanceField = BindingFlags.Instance | BindingFlags.NonPublic;
        var localSession = (AccountSession)viewType.GetField("_session", InstanceField).GetValue(view);
        var localAssociation = typeof(AccountSession).GetField("_association", InstanceField).GetValue(localSession);
        string localPath = (string)localAssociation.GetType().GetField("_path", InstanceField).GetValue(localAssociation);
        Assert.That(localPath, Is.EqualTo(Path.Combine(ProfileRoot, "account-association.bin")));
        Assert.That(status.text, Does.Contain("guest").And.Contain("unavailable"));
        Assert.That(Reference<Button>(view, "_signIn").interactable, Is.False);
        Assert.That(Reference<Button>(view, "_delete").gameObject.activeSelf, Is.False);
        Click(view, "_back");
        Assert.That(page.activeSelf, Is.False);

        GuestProfileSession guest = GuestProfileSession.Current;
        string primary = Path.Combine(ProfileRoot, "guest.json");
        byte[] guestBytes = File.ReadAllBytes(primary);
        TestProvider provider = new TestProvider();
        TaskCompletionSource<AccountReply> first = new TaskCompletionSource<AccountReply>();
        TaskCompletionSource<AccountReply> late = new TaskCompletionSource<AccountReply>();
        provider.SignIns.Enqueue(first.Task);
        provider.SignIns.Enqueue(late.Task);
        provider.SignIns.Enqueue(Task.FromResult(new AccountReply(AccountResult.NoNetwork)));
        provider.SignIns.Enqueue(Task.FromResult(new AccountReply(AccountResult.Failed)));
        provider.SignIns.Enqueue(Task.FromResult(Verified(Subject)));
        provider.SignIns.Enqueue(Task.FromResult(Verified(Subject)));
        AccountSession session = new AccountSession(provider, ProfileRoot, guest.Snapshot.GuestId,
            TimeSpan.FromSeconds(3), () => Now);
        viewType.GetField("_session", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, session);
        viewType.GetField("_initialized", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(view, false);

        Click(menu, "_accountButton");
        Assert.That(status.text, Does.Contain("guest"));
        Button signIn = Reference<Button>(view, "_signIn");
        Click(view, "_signIn");
        Assert.That(status.text, Does.Contain("in progress"));
        signIn.onClick.Invoke();
        Assert.That(provider.SignInCalls, Is.EqualTo(1));
        Click(view, "_cancel");
        yield return Until(() => status.text.Contains("cancelled"));
        first.SetResult(Verified(Subject));
        Assert.That(session.State, Is.EqualTo(AccountState.Guest));

        Click(view, "_signIn");
        Click(view, "_back");
        Click(menu, "_accountButton");
        yield return Until(() => signIn.isActiveAndEnabled && signIn.interactable);
        late.SetResult(Verified(Subject));
        Assert.That(status.text, Does.Not.Contain("cancelled").And.Not.Contain("verified"));
        Click(view, "_signIn");
        Assert.That(status.text, Does.Contain("No network"));
        Click(view, "_signIn");
        Assert.That(status.text, Does.Contain("failed"));
        Click(view, "_signIn");
        Assert.That(status.text, Does.Contain("verified"));
        CheckStatusLayout(status, "verified");
        Click(view, "_signOut");
        Assert.That(status.text, Does.Contain("guest"));
        Click(view, "_signIn");

        Click(view, "_link");
        Click(view, "_confirm");
        string association = Path.Combine(ProfileRoot, "account-association.bin");
        byte[] associationBytes = File.ReadAllBytes(association);
        Click(view, "_delete");
        Assert.That(status.text, Does.Contain("provider account").And.Contain("Local link and game data"));
        CheckStatusLayout(status, "deletion-confirmation");
        Assert.That(provider.DeletionEvents, Is.Empty);
        Click(view, "_cancel");
        Assert.That(provider.DeletionEvents, Is.Empty);

        Click(view, "_delete");
        Click(view, "_confirm");
        Assert.That(status.text, Does.Contain("Provider confirmed account deletion"));
        Assert.That(provider.DeletionEvents, Is.EqualTo(new[] { "delete", "reauthenticate", "delete" }));
        Assert.That(session.State, Is.EqualTo(AccountState.Guest));
        Assert.That(File.ReadAllBytes(primary), Is.EqualTo(guestBytes));
        Assert.That(File.ReadAllBytes(association), Is.EqualTo(associationBytes));

        CheckStatusLayout(status, "deleted");
        Click(view, "_back");
        Assert.That(view.gameObject.activeSelf, Is.False);
    }

    [TestCase("different-account", false)]
    [TestCase(Subject, true)]
    public async Task DeletionRejectsDifferentIdentityAndStaleReauthentication(string subject, bool stale)
    {
        TestProvider provider = new TestProvider
        {
            Reauthentication = Verified(subject, stale ? Now.AddMinutes(-1) : Now)
        };
        string directory = Path.GetFullPath("Temp");
        AccountSession session = new AccountSession(provider, directory, Guid.NewGuid(),
            TimeSpan.FromSeconds(3), () => Now);
        provider.SignIns.Enqueue(Task.FromResult(Verified(Subject)));
        Assert.That(await session.SignInAsync(), Is.EqualTo(AccountResult.Verified));
        Assert.That(await session.DeleteAccountAsync(false), Is.EqualTo(AccountResult.ConfirmationRequired));
        Assert.That(provider.DeletionEvents, Is.Empty);
        Assert.That(await session.DeleteAccountAsync(true), Is.EqualTo(AccountResult.Failed));
        Assert.That(provider.DeletionEvents, Is.EqualTo(new[] { "delete", "reauthenticate" }));
        Assert.That(session.State, Is.EqualTo(AccountState.Error));
    }

    private static IEnumerator Until(Func<bool> ready)
    {
        float deadline = Time.realtimeSinceStartup + 4;
        while (!ready())
        {
            Assert.That(Time.realtimeSinceStartup, Is.LessThan(deadline));
            yield return null;
        }
    }

    private static void CheckStatusLayout(TMP_Text status, string state)
    {
        Canvas.ForceUpdateCanvases();
        status.ForceMeshUpdate();
        Assert.That(status.textWrappingMode, Is.EqualTo(TextWrappingModes.Normal), state);
        Assert.That(status.isTextOverflowing, Is.False, state);
    }

    private static void Click(UnityEngine.Object owner, string field)
    {
        Button button = Reference<Button>(owner, field);
        Assert.That(button.isActiveAndEnabled && button.interactable, Is.True, field);
        button.onClick.Invoke();
    }

    private static MonoBehaviour FindMenu()
    {
        return UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)
            .SingleOrDefault(behaviour => behaviour.gameObject.scene.path == "Assets/Scenes/MainScene.unity"
                && behaviour.GetType().Name == "MainMenuView");
    }

    private static T Reference<T>(UnityEngine.Object owner, string field) where T : UnityEngine.Object
    {
        Assert.That(owner != null, Is.True, "Missing owner for " + field);
        FieldInfo binding = owner.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance);
        Assert.That(binding != null, Is.True, "Missing field " + field);
        T value = (T)binding.GetValue(owner);
        Assert.That(value != null, Is.True, "Missing scene reference " + field);
        return value;
    }

    private static AccountReply Verified(string subject, DateTimeOffset authenticatedAt = default)
    {
        return new AccountReply(AccountResult.Verified, Issuer, subject, Now.AddMinutes(1), authenticatedAt);
    }

    private sealed class TestProvider : IAccountDeletionProvider
    {
        public Queue<Task<AccountReply>> SignIns { get; } = new Queue<Task<AccountReply>>();
        public List<string> DeletionEvents { get; } = new List<string>();
        public AccountReply Reauthentication { get; set; } = Verified(Subject, Now);
        public int SignInCalls { get; private set; }

        public Task<AccountReply> ExecuteAsync(AccountOperation operation, CancellationToken cancellation)
        {
            switch (operation)
            {
                case AccountOperation.SignIn:
                    SignInCalls++;
                    return SignIns.Dequeue();
                case AccountOperation.Reauthenticate:
                    DeletionEvents.Add("reauthenticate");
                    return Task.FromResult(Reauthentication);
                default:
                    return Task.FromResult(new AccountReply(AccountResult.Guest));
            }
        }

        public Task<AccountReply> DeleteAsync(AccountReply expectedIdentity, CancellationToken cancellation)
        {
            DeletionEvents.Add("delete");
            AccountResult result = AccountResult.Failed;
            if (expectedIdentity.MatchesIdentity(Issuer, Subject))
            {
                result = ReferenceEquals(expectedIdentity, Reauthentication)
                    ? AccountResult.Deleted : AccountResult.ReauthenticationRequired;
            }

            return Task.FromResult(new AccountReply(result));
        }
    }
}
