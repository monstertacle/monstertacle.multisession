using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.UnitTests.Fixtures;
using Xunit;

namespace Monstertacle.Multisession.UnitTests;

/// <summary>Cancellation after reservation remains a known local non-start, without a false storage fault.</summary>
public sealed class BeforeSendCancellationTests
{
    /// <summary>A store failing after send leaves the reservation uncertain, even through the default status reader.</summary>
    [Fact]
    public async Task ObservationFailureAfterSendRetainsUncertainExecution()
    {
        ControlledProvider provider = new();
        InMemorySessionStore store = new()
        {
            ReadingRequest = (_, _) => provider.Started.Task.IsCompleted ? throw new IOException("fixture read failure") : ValueTask.CompletedTask,
        };
        DispatchScenario scenario = await DispatchScenario.CreateAsync(provider, store);
        RequestReceipt receipt = await scenario.SubmitAsync();
        SessionOperationException failure = await Assert.ThrowsAsync<SessionOperationException>(() =>
            scenario.Dispatcher.TryDispatchAsync(CancellationToken.None).AsTask().WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(ErrorCode.StorageUnavailable, failure.Failure.Code);
        Assert.Equal(ExecutionCertainty.Unknown, store.Data.Requests[receipt.RequestId].Certainty);
        Assert.Single(store.Reservations);
    }

    /// <summary>The pre-send cancellation read has the same cancellation contract as the frozen dispatch read.</summary>
    [Fact]
    public async Task CancellationDuringPreSendReadCommitsCancelledNotStarted()
    {
        using CancellationTokenSource stop = new();
        InMemorySessionStore store = new() { ReadingRequest = (_, _) => { stop.Cancel(); return ValueTask.CompletedTask; } };
        DispatchScenario scenario = await DispatchScenario.CreateAsync(store: store);
        RequestReceipt receipt = await scenario.SubmitAsync();
        SessionOperationException failure = await Assert.ThrowsAsync<SessionOperationException>(() => scenario.Dispatcher.TryDispatchAsync(stop.Token).AsTask());
        Assert.Equal(ErrorCode.Cancelled, failure.Failure.Code);
        Assert.Equal(ExecutionCertainty.NotStarted, failure.Failure.Certainty);
        Assert.Equal(receipt.RequestId, failure.Failure.RequestId);
        Assert.Equal(scenario.Session.SessionId, failure.Failure.SessionId);
        Assert.Equal(RequestState.Cancelled, store.Data.Requests[receipt.RequestId].State);
        Assert.Equal(ExecutionCertainty.NotStarted, store.Data.Requests[receipt.RequestId].Certainty);
        Assert.Empty(store.Reservations);
        Assert.False(scenario.Provider.Started.Task.IsCompleted);
    }
}
