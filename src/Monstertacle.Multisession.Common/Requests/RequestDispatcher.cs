using System.Collections.Frozen;
using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.Diagnostics;
using Monstertacle.Multisession.Scheduling;

namespace Monstertacle.Multisession.Requests;

/// <summary>Executes only freshly reserved work using its frozen dispatch snapshot.</summary>
public sealed class RequestDispatcher
{
    private readonly ISessionStore _store;
    private readonly RequestScheduler _scheduler;
    private readonly FrozenDictionary<string, ProviderRegistration> _providers;
    private readonly DispatchExecution _execution;
    private readonly SessionDiagnostics? _diagnostics;

    /// <summary>Freezes host registrations and validates the runtime options without starting execution.</summary>
    public RequestDispatcher(ISessionStore store, IReadOnlyList<ProviderRegistration> providers, RuntimeOptions options, TimeProvider? clock = null,
        SessionDiagnostics? diagnostics = null)
    {
        ArgumentNullException.ThrowIfNull(providers);
        _scheduler = new RequestScheduler(store, options);
        _store = store;
        _providers = providers.ToFrozenDictionary(item => item.ProviderId, StringComparer.Ordinal);
        _execution = new(store, options.MaxOutputBytes, clock ?? TimeProvider.System);
        _diagnostics = diagnostics;
    }

    /// <summary>Processes one new reservation. False means no eligible dispatch; true confirms a persisted local result, including a confirmed failure.</summary>
    public async ValueTask<bool> TryDispatchAsync(CancellationToken cancellationToken, Guid expectedRequestId = default)
    {
        ExecutionReservation? reservation;
        try
        {
            reservation = await _scheduler.TryReserveAsync(cancellationToken, expectedRequestId);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception)
        {
            throw new SessionOperationException(new PublicError(ErrorCode.StorageUnavailable, ExecutionCertainty.Unknown));
        }
        if (reservation is null)
        {
            return false;
        }

        DispatchDiagnostics trace = new(_diagnostics, reservation);
        ReservedDispatch? dispatch;
        bool cancellationRequested;
        try
        {
            dispatch = await _store.GetReservedDispatchAsync(reservation.DispatchId, cancellationToken);
            cancellationRequested = await new DispatchCancellationWatch(_store, reservation.RequestId).IsRequestedBeforeSendAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw new SessionOperationException(await CommitPreSendCancellationAsync(reservation, trace));
        }
        catch (Exception)
        {
            throw UnknownFailure(reservation, ErrorCode.StorageUnavailable);
        }
        if (cancellationRequested)
        {
            await CommitPreSendCancellationAsync(reservation, trace);
            return true;
        }
        if (dispatch is null)
        {
            return false;
        }

        if (!_providers.TryGetValue(dispatch.Session.ProviderId, out ProviderRegistration? registration)
            || dispatch.Session.Binding is not { } binding
            || binding.AdapterId != registration.AdapterId || binding.FormatVersion != registration.ContractVersion)
        {
            PublicError error = new(ErrorCode.InvalidConfiguration, ExecutionCertainty.NotStarted, reservation.SessionId, reservation.RequestId);
            await CommitAsync(reservation, new(RequestState.Failed, ExecutionCertainty.NotStarted, string.Empty, false, null, error) { ContinuationAvailable = false }, trace);
            throw new SessionOperationException(error);
        }

        ProviderReply reply = await _execution.SendAsync(dispatch, registration, trace, cancellationToken);
        await CommitAsync(reservation, reply, trace);
        return true;
    }

    private async ValueTask<PublicError> CommitPreSendCancellationAsync(ExecutionReservation reservation, DispatchDiagnostics trace)
    {
        PublicError error = new(ErrorCode.Cancelled, ExecutionCertainty.NotStarted, reservation.SessionId, reservation.RequestId);
        await CommitAsync(reservation, new(RequestState.Cancelled, ExecutionCertainty.NotStarted, string.Empty, false, null, error), trace);
        return error;
    }

    private async ValueTask CommitAsync(ExecutionReservation reservation, ProviderReply reply, DispatchDiagnostics trace)
    {
        try
        {
            // A caller token cannot erase a known final result. Stores enforce their own finite write limits.
            await _store.CommitCompletionAsync(reservation.DispatchId, reply, CancellationToken.None);
            trace.Complete(reply);
        }
        catch (SessionOperationException failure) when (failure.Failure.Code == ErrorCode.RevisionConflict)
        {
            throw UnknownFailure(reservation, ErrorCode.RevisionConflict);
        }
        catch (Exception)
        {
            // No compensating overwrite: this transaction might already have committed successfully.
            throw UnknownFailure(reservation, ErrorCode.StorageUnavailable);
        }
    }

    private static SessionOperationException UnknownFailure(ExecutionReservation reservation, ErrorCode code)
        => new(new PublicError(code, ExecutionCertainty.Unknown, reservation.SessionId, reservation.RequestId));
}
