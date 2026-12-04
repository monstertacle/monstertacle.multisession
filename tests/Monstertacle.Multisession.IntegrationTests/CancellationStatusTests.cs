using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.IntegrationTests.Fixtures;
using Monstertacle.Multisession.Requests;
using Xunit;

namespace Monstertacle.Multisession.IntegrationTests;

/// <summary>Local monitoring reads preserve durable intent across request transitions.</summary>
public sealed class CancellationStatusTests
{
    /// <summary>The running dispatcher sees a scalar intent even when the public snapshot has no cancellation marker.</summary>
    [Fact]
    public async Task DispatchObservesProjectedIntentAfterProviderStart()
    {
        await using AdmissionStoreFixture fixture = await AdmissionStoreFixture.CreateAsync();
        SessionSnapshot session = await fixture.CreateSessionAsync();
        Guid id = Guid.NewGuid();
        await fixture.Store.CommitAcceptanceAsync(new(id, new(session.SessionId, "input", TimeSpan.FromSeconds(5), null, false)), 100, default);
        TaskCompletionSource<ProviderReply> pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Provider.Sending = (call, _, _, token) =>
        {
            // Separate the two reads in this isolated fixture. Normal cancellation updates both in one transaction.
            StoreProbe.Execute(fixture.Directory.DatabasePath, "UPDATE Requests SET CancellationRequestedUtc=StartedUtc WHERE RequestId=$id",
                ("$id", call.RequestId.ToString("D")));
            return new(pending.Task.WaitAsync(token));
        };
        RequestDispatcher dispatcher = new(fixture.Store, [new("connection-I", "fixture-adapter", 7, fixture.Provider)], fixture.Options);
        SessionOperationException failure = await Assert.ThrowsAsync<SessionOperationException>(() => dispatcher.TryDispatchAsync(default).AsTask());
        Assert.Equal(ErrorCode.Cancelled, failure.Failure.Code);
        Assert.Equal(id, failure.Failure.RequestId);
        Assert.Equal(ExecutionCertainty.Unknown, (await fixture.Store.GetRequestAsync(id, default))?.Certainty);
        Assert.Equal(1L, StoreProbe.Scalar(fixture.Directory.DatabasePath, "SELECT count(*) FROM Reservations WHERE ReleasedUtc IS NULL"));
    }

    /// <summary>A corrupt SQLite state must never be treated as running or terminal evidence.</summary>
    [Theory]
    [InlineData(-1L)]
    [InlineData(4294967297L)]
    public async Task RefusesInvalidState(long invalidState)
    {
        await using PersistedDispatchFixture fixture = await PersistedDispatchFixture.CreateAsync();
        StoreProbe.Execute(fixture.Host.Directory.DatabasePath, "UPDATE Requests SET State=$value", ("$value", invalidState));
        SessionOperationException failure = await Assert.ThrowsAsync<SessionOperationException>(() =>
            fixture.Host.Store.GetCancellationStatusAsync(fixture.Receipt.RequestId, default).AsTask());
        Assert.Equal(ErrorCode.StorageUnavailable, failure.Failure.Code);
    }

    /// <summary>A missing row, pending work, dispatch, cancellation intent and confirmed completion stay distinct.</summary>
    [Fact]
    public async Task ReadsStateAndIntentAcrossTransitions()
    {
        await using AdmissionStoreFixture fixture = await AdmissionStoreFixture.CreateAsync();
        Guid id = Guid.NewGuid();
        Assert.Null(await fixture.Store.GetCancellationStatusAsync(id, default));
        SessionSnapshot session = await fixture.CreateSessionAsync();
        await fixture.Store.CommitAcceptanceAsync(new(id, new(session.SessionId, "input", TimeSpan.FromSeconds(5), null, false)), 100, default);
        Assert.Equal(new RequestCancellationStatus(RequestState.Queued, false), await fixture.Store.GetCancellationStatusAsync(id, default));
        ExecutionReservation reservation = (await fixture.Store.TryReserveHeadAsync(1, default))!;
        Assert.Equal(new RequestCancellationStatus(RequestState.Running, false), await fixture.Store.GetCancellationStatusAsync(id, default));
        await fixture.Store.RequestCancellationAsync(id, default);
        Assert.Equal(new RequestCancellationStatus(RequestState.Running, true), await fixture.Store.GetCancellationStatusAsync(id, default));
        await fixture.Store.CommitCompletionAsync(reservation.DispatchId,
            new(RequestState.Succeeded, ExecutionCertainty.ConfirmedEnded, "done", true, session.Binding, null), default);
        Assert.Equal(new RequestCancellationStatus(RequestState.Succeeded, true), await fixture.Store.GetCancellationStatusAsync(id, default));
    }
}
