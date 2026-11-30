using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Minesweeper.Accounts
{
    public enum AccountState
    {
        Guest,
        Initializing,
        Working,
        Verified,
        Unverified,
        Error,
        Unavailable
    }

    public enum AccountOperation
    {
        Restore,
        SignIn,
        SignOut
    }

    public enum AccountResult
    {
        Guest,
        Verified,
        Unverified,
        Unavailable,
        Cancelled,
        Failed,
        TimedOut,
        Busy
    }

    /// <summary>Contains the minimum identity information supplied by the trusted provider adapter.</summary>
    public sealed class AccountReply
    {
        public AccountResult Result { get; }
        internal string Issuer { get; }
        internal string UserId { get; }
        internal DateTimeOffset VerifiedUntil { get; }

        public AccountReply(AccountResult result, string issuer = null, string userId = null,
            DateTimeOffset verifiedUntil = default)
        {
            Result = result;
            Issuer = issuer;
            UserId = userId;
            VerifiedUntil = verifiedUntil;
        }
    }

    /// <summary>Owns provider I/O and verification. Implementations must return promptly, honor cancellation,
    /// discard obsolete native callbacks, and keep credentials and raw diagnostics inside the adapter.</summary>
    public interface IAccountProvider
    {
        Task<AccountReply> ExecuteAsync(AccountOperation operation, CancellationToken cancellation);
    }

    internal sealed class UnavailableAccountProvider : IAccountProvider
    {
        public Task<AccountReply> ExecuteAsync(AccountOperation operation, CancellationToken cancellation)
        {
            return Task.FromResult(new AccountReply(AccountResult.Unavailable));
        }
    }

    /// <summary>Coordinates optional authentication on the owning thread, independently of the guest profile.</summary>
    public sealed class AccountSession
    {
        private static readonly UTF8Encoding IdentityEncoding = new UTF8Encoding(false, true);
        private readonly IAccountProvider _provider;
        private readonly LocalAccountAssociation _association;
        private readonly TimeSpan _timeout;
        private readonly Func<DateTimeOffset> _utcNow;
        private AccountState _state = AccountState.Guest;
        private AccountReply _identity;
        private bool _busy;

        public AccountState State
        {
            get
            {
                if (_state == AccountState.Verified && _identity.VerifiedUntil <= _utcNow())
                {
                    _identity = null;
                    _state = AccountState.Unverified;
                }

                return _state;
            }
        }

        public AccountSession(string directory, Guid guestId)
            : this(new UnavailableAccountProvider(), directory, guestId, TimeSpan.FromSeconds(15))
        {
        }

        public AccountSession(IAccountProvider provider, string directory, Guid guestId, TimeSpan timeout,
            Func<DateTimeOffset> utcNow = null)
        {
            if (timeout < TimeSpan.FromMilliseconds(1) || timeout.TotalMilliseconds > int.MaxValue)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            _provider = provider ?? throw new ArgumentNullException(nameof(provider));
            _association = new LocalAccountAssociation(directory, guestId);
            _timeout = timeout;
            _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
        }

        public Task<AccountResult> InitializeAsync(CancellationToken cancellation = default)
        {
            return ExecuteAsync(AccountOperation.Restore, cancellation);
        }

        public Task<AccountResult> SignInAsync(CancellationToken cancellation = default)
        {
            return ExecuteAsync(AccountOperation.SignIn, cancellation);
        }

        public Task<AccountResult> SignOutAsync(CancellationToken cancellation = default)
        {
            return ExecuteAsync(AccountOperation.SignOut, cancellation);
        }

        /// <summary>Checks the current verified identity against the saved pseudonymous association.</summary>
        public bool HasMatchingLocalAssociation => State == AccountState.Verified && _association.Matches(_identity);

        /// <summary>Call only from explicit guest-link confirmation. An existing link cannot be reassigned.</summary>
        public AssociationResult ConfirmLocalAssociation()
        {
            return State == AccountState.Verified
                ? _association.Confirm(_identity)
                : AssociationResult.VerificationRequired;
        }

        private async Task<AccountResult> ExecuteAsync(AccountOperation operation, CancellationToken cancellation)
        {
            if (_busy)
            {
                return AccountResult.Busy;
            }

            if (operation == AccountOperation.SignOut)
            {
                _identity = null;
                _state = AccountState.Guest;
            }

            if (cancellation.IsCancellationRequested)
            {
                return AccountResult.Cancelled;
            }

            if (operation == AccountOperation.SignIn && State == AccountState.Verified)
            {
                return AccountResult.Verified;
            }

            _busy = true;
            _identity = null;
            _state = operation == AccountOperation.Restore ? AccountState.Initializing : AccountState.Working;
            try
            {
                AccountReply reply = await WaitForProviderAsync(operation, cancellation);
                return ApplyReply(operation, reply);
            }
            finally
            {
                _busy = false;
            }
        }

        private async Task<AccountReply> WaitForProviderAsync(AccountOperation operation, CancellationToken cancellation)
        {
            using (CancellationTokenSource request = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
            {
                // The deadline also releases the caller if an adapter ignores cancellation.
                using (CancellationTokenSource deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellation))
                {
                    Task delay = Task.Delay(_timeout, deadline.Token);
                    try
                    {
                        Task<AccountReply> pending = _provider.ExecuteAsync(operation, request.Token);
                        if (await Task.WhenAny(delay, pending) == delay || cancellation.IsCancellationRequested)
                        {
                            _ = pending.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
                                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                                TaskScheduler.Default);
                            request.Cancel();
                            return new AccountReply(cancellation.IsCancellationRequested
                                ? AccountResult.Cancelled : AccountResult.TimedOut);
                        }

                        return await pending;
                    }
                    catch (OperationCanceledException)
                    {
                        return new AccountReply(AccountResult.Cancelled);
                    }
                    catch (Exception)
                    {
                        // SDK exceptions may carry personal information or credentials.
                        return new AccountReply(AccountResult.Failed);
                    }
                    finally
                    {
                        deadline.Cancel();
                    }
                }
            }
        }

        private AccountResult ApplyReply(AccountOperation operation, AccountReply reply)
        {
            AccountResult result = reply?.Result ?? AccountResult.Failed;
            switch (result)
            {
                case AccountResult.Verified when operation != AccountOperation.SignOut:
                    if (!IsValidIdentityPart(reply.Issuer) || !IsValidIdentityPart(reply.UserId))
                    {
                        break;
                    }

                    if (reply.VerifiedUntil > _utcNow())
                    {
                        _identity = reply;
                        _state = AccountState.Verified;
                        return result;
                    }

                    _state = AccountState.Unverified;
                    return AccountResult.Unverified;

                case AccountResult.Unverified when operation != AccountOperation.SignOut:
                    _state = AccountState.Unverified;
                    return result;

                case AccountResult.Guest:
                case AccountResult.Cancelled when operation != AccountOperation.SignOut:
                    _state = AccountState.Guest;
                    return result;

                case AccountResult.Unavailable:
                    _state = AccountState.Unavailable;
                    return result;

                case AccountResult.TimedOut:
                case AccountResult.Cancelled:
                    _state = AccountState.Error;
                    return result;
            }

            _state = AccountState.Error;
            return AccountResult.Failed;
        }

        private static bool IsValidIdentityPart(string value)
        {
            if (string.IsNullOrWhiteSpace(value) || value.Length > 1024)
            {
                return false;
            }

            try
            {
                IdentityEncoding.GetByteCount(value);
                return true;
            }
            catch (EncoderFallbackException)
            {
                return false;
            }
        }
    }
}
