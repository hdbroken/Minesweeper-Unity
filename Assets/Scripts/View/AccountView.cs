using System;
using System.Threading;
using System.Threading.Tasks;
using Minesweeper.Accounts;
using Minesweeper.Persistence;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Renders the optional account flow from the saved menu and cancels work on navigation.</summary>
public sealed class AccountView : MonoBehaviour
{
    [SerializeField] private MainMenuView _menu;
    [SerializeField] private TMP_Text _status;
    [SerializeField] private Button _signIn;
    [SerializeField] private Button _signOut;
    [SerializeField] private Button _link;
    [SerializeField] private Button _delete;
    [SerializeField] private Button _confirm;
    [SerializeField] private Button _cancel;
    [SerializeField] private Button _back;

    private enum Confirmation
    {
        None,
        Link,
        Delete
    }

    private AccountSession _session;
    private CancellationTokenSource _request;
    private Confirmation _confirmation;
    private AccountState _displayedState;
    private string _notice;
    private bool _initialized;
    private int _pageVisit;

    private void Awake()
    {
        _signIn.onClick.AddListener(SignIn);
        _signOut.onClick.AddListener(SignOut);
        _link.onClick.AddListener(AskToLink);
        _delete.onClick.AddListener(AskToDelete);
        _confirm.onClick.AddListener(Confirm);
        _cancel.onClick.AddListener(Cancel);
        _back.onClick.AddListener(_menu.CloseAccount);
    }

    private void OnEnable()
    {
        _session ??= new AccountSession(GuestProfileSession.GetLocalDirectory(), ReadConfirmedGuestId());
        _notice = null;
        if (!_initialized && _request == null)
        {
            _initialized = true;
            _ = RunAsync(_session.InitializeAsync);
        }
        else
        {
            Render();
        }
    }

    private void OnDisable()
    {
        _pageVisit++;
        _request?.Cancel();
        _confirmation = Confirmation.None;
    }

    private void Update()
    {
        if (_session.State != _displayedState)
        {
            _confirmation = Confirmation.None;
            _notice = null;
            Render();
        }
    }

    private static Guid ReadConfirmedGuestId()
    {
        GuestProfileSession guest = GuestProfileSession.Current;
        return guest != null && guest.HasConfirmedSnapshot ? guest.Snapshot.GuestId : Guid.Empty;
    }

    private void SignIn()
    {
        if (_signIn.isActiveAndEnabled && _signIn.interactable)
        {
            _ = RunAsync(_session.SignInAsync);
        }
    }

    private void SignOut()
    {
        if (_signOut.isActiveAndEnabled)
        {
            _ = RunAsync(_session.SignOutAsync);
        }
    }

    private void AskToLink()
    {
        if (_link.isActiveAndEnabled)
        {
            _confirmation = Confirmation.Link;
            Render();
        }
    }

    private void AskToDelete()
    {
        if (_delete.isActiveAndEnabled)
        {
            _confirmation = Confirmation.Delete;
            Render();
        }
    }

    private void Confirm()
    {
        if (_confirmation == Confirmation.None || _request != null)
        {
            return;
        }

        Confirmation confirmed = _confirmation;
        _confirmation = Confirmation.None;
        if (confirmed == Confirmation.Delete)
        {
            _ = RunAsync(token => _session.DeleteAccountAsync(confirmed: true, token), deleting: true);
            return;
        }

        _notice = _session.ConfirmLocalAssociation() switch
        {
            AssociationResult.Linked or AssociationResult.AlreadyLinked => "Local guest profile linked.",
            AssociationResult.Conflict => "This guest profile already has a different local link.",
            AssociationResult.StorageUnavailable => "Local link could not be saved.",
            _ => "Sign in again to link this guest profile."
        };
        Render();
    }

    private void Cancel()
    {
        _request?.Cancel();
        _confirmation = Confirmation.None;
        Render();
    }

    private async Task RunAsync(Func<CancellationToken, Task<AccountResult>> operation, bool deleting = false)
    {
        if (_request != null || !isActiveAndEnabled)
        {
            return;
        }

        using CancellationTokenSource request = new CancellationTokenSource();
        int pageVisit = _pageVisit;
        _request = request;
        _notice = null;
        try
        {
            Task<AccountResult> pending = operation(request.Token);
            Render();
            AccountResult result = await pending;
            if (this && isActiveAndEnabled && pageVisit == _pageVisit)
            {
                _notice = result switch
                {
                    AccountResult.Deleted => "Provider confirmed account deletion. Local game data is still on this device.",
                    AccountResult.Cancelled when deleting => "Deletion interrupted. Check account status with the provider.",
                    AccountResult.TimedOut when deleting => "Deletion could not be confirmed. Check account status with the provider.",
                    AccountResult.Cancelled => "Request cancelled. You can keep playing offline.",
                    AccountResult.NoNetwork => "No network connection. Try again or keep playing offline.",
                    AccountResult.TimedOut => "The request timed out. Try again or keep playing offline.",
                    _ => null
                };
            }
        }
        finally
        {
            _request = null;
            if (this && isActiveAndEnabled)
            {
                Render();
            }
        }
    }

    private void Render()
    {
        AccountState state = _session.State;
        _displayedState = state;
        bool busy = _request != null;
        bool confirming = _confirmation != Confirmation.None;
        bool verified = state == AccountState.Verified;
        bool actionsVisible = !busy && !confirming;
        bool linked = verified && actionsVisible && _session.HasMatchingLocalAssociation;

        _signIn.gameObject.SetActive(actionsVisible && !verified);
        _signIn.interactable = state != AccountState.Unavailable;
        _signOut.gameObject.SetActive(actionsVisible && (verified || state == AccountState.Unverified));
        _link.gameObject.SetActive(actionsVisible && verified && !linked);
        _delete.gameObject.SetActive(actionsVisible && _session.CanDelete);
        _confirm.gameObject.SetActive(confirming);
        _cancel.gameObject.SetActive(confirming || busy);
        _status.text = _confirmation switch
        {
            Confirmation.Link => "Link this guest profile to the verified account? Its game data stays on this device.",
            Confirmation.Delete => "Delete the provider account? You may need to sign in again. Local link and game data will stay.",
            _ => _notice ?? (state switch
            {
                AccountState.Initializing => "Checking account status...",
                AccountState.Working => "Account request in progress...",
                AccountState.Verified when linked => "Account verified. Local guest profile linked.",
                AccountState.Verified => "Account verified.",
                AccountState.Unverified => "Account needs verification. You can keep playing offline.",
                AccountState.Error => "Account request failed. Try again or keep playing offline.",
                AccountState.Unavailable => "Playing as guest. Sign-in is unavailable on this build.",
                _ => "Playing as guest. Signing in is optional."
            })
        };
    }
}
