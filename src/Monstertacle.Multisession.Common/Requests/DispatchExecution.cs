using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.Diagnostics;

namespace Monstertacle.Multisession.Requests;

// Owns the lifetime and end evidence of one authorized provider call. Attempt state stays local to SendAsync.
internal sealed class DispatchExecution(ISessionStore store, int maximumOutputBytes, TimeProvider clock)
{
    internal async ValueTask<ProviderReply> SendAsync(ReservedDispatch dispatch, ProviderRegistration registration, DispatchDiagnostics trace, CancellationToken cancellationToken)
    {
        using CancellationTokenSource deadline = new(dispatch.Submission.Timeout, clock);
        using CancellationTokenSource execution = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, deadline.Token);
        ExecutionReservation reservation = dispatch.Reservation;
        DispatchObservationSink observations = new(store, reservation.DispatchId, dispatch.Session.Binding!, execution.Token);
        ProviderCall call = new(dispatch.Session.Context, reservation.RequestId, reservation.DispatchId,
            dispatch.Submission.Input, dispatch.Submission.Timeout, maximumOutputBytes);
        DispatchCancellationWatch cancellation = new(store, reservation.RequestId);
        using CancellationTokenSource watchStop = new();
        Task watching = cancellation.RunAsync(execution, watchStop.Token);
        Task<ProviderReply>? sending = null;
        ProviderReply reply;
        try
        {
            sending = registration.Provider.SendAsync(call, dispatch.Session.Binding!, observations.RecordAsync, execution.Token).AsTask();
            reply = await sending.WaitAsync(execution.Token);
        }
        catch (OperationCanceledException) when (execution.IsCancellationRequested)
        {
            reply = await CompleteCancellationAsync(dispatch, registration, observations, sending, trace,
                cancellation.HasFailed ? ErrorCode.StorageUnavailable : deadline.IsCancellationRequested ? ErrorCode.TimedOut : ErrorCode.Cancelled);
        }
        catch (Exception failure)
        {
            throw await PreserveAsync(reservation, observations.HasUnconfirmedObservations ? observations.FailureCode : ProviderFailurePolicy.Classify(failure), trace);
        }
        finally
        {
            observations.Close();
            watchStop.Cancel();
            await watching;
        }

        if (observations.HasUnconfirmedObservations)
        {
            throw await PreserveAsync(reservation, observations.FailureCode, trace);
        }
        reply = DispatchReplyPolicy.Normalize(reply, dispatch.Session.Binding!, observations.SessionReference, maximumOutputBytes);
        if (reply.Certainty == ExecutionCertainty.Unknown)
        {
            if (execution.IsCancellationRequested && reply.Error?.Code != ErrorCode.StorageUnavailable)
            {
                return await CompleteCancellationAsync(dispatch, registration, observations, sending, trace,
                    deadline.IsCancellationRequested ? ErrorCode.TimedOut : ErrorCode.Cancelled);
            }
            throw await PreserveAsync(reservation, reply.Error?.Code ?? ErrorCode.Interrupted, trace);
        }
        return reply;
    }

    private async ValueTask<ProviderReply> CompleteCancellationAsync(ReservedDispatch dispatch, ProviderRegistration registration,
        DispatchObservationSink observations, Task<ProviderReply>? sending, DispatchDiagnostics trace, ErrorCode cause)
    {
        if (cause != ErrorCode.StorageUnavailable && !observations.HasUnconfirmedObservations)
        {
            ProviderReply? confirmed = await new DispatchTermination(dispatch, registration, observations, maximumOutputBytes).ConfirmAsync(sending, cause);
            if (confirmed is not null) { return confirmed; }
        }
        throw await PreserveAsync(dispatch.Reservation, observations.HasUnconfirmedObservations ? observations.FailureCode : cause, trace);
    }

    private async ValueTask<SessionOperationException> PreserveAsync(ExecutionReservation reservation, ErrorCode code, DispatchDiagnostics trace)
    {
        try
        {
            await store.MarkUncertainAsync(reservation.DispatchId,
                new PublicError(code, ExecutionCertainty.Unknown, reservation.SessionId, reservation.RequestId), CancellationToken.None);
            trace.Complete(RequestFailurePolicy.Uncertain(new(code, ExecutionCertainty.Unknown)));
        }
        catch (Exception)
        {
            code = ErrorCode.StorageUnavailable;
        }
        return new SessionOperationException(new PublicError(code, ExecutionCertainty.Unknown, reservation.SessionId, reservation.RequestId));
    }
}
