using Monstertacle.Multisession.Contracts;
using Monstertacle.Multisession.IntegrationTests.Fixtures;
using Xunit;

namespace Monstertacle.Multisession.IntegrationTests;

/// <summary>Frequent control reads should allocate less than the payload of even one waiting submission.</summary>
public sealed class BoundedStoreReadTests
{
    /// <summary>A full slot and a running watch both avoid materializing a persisted submission.</summary>
    [Fact]
    public async Task SaturatedReservationAndCancellationObservationStayBelowOnePayload()
    {
        const int payloadBytes = 256 * 1024;
        await using AdmissionStoreFixture fixture = await AdmissionStoreFixture.CreateAsync();
        SessionSnapshot session = await fixture.CreateSessionAsync();
        SubmitRequest submission = new(session.SessionId, new string('x', payloadBytes), TimeSpan.FromSeconds(10), null, false);
        Guid active = Guid.NewGuid();
        await fixture.Store.CommitAcceptanceAsync(new(active, submission), 100, default);
        Assert.NotNull(await fixture.Store.TryReserveHeadAsync(1, default));
        await fixture.Store.CommitAcceptanceAsync(new(Guid.NewGuid(), submission), 100, default);

        async Task PollSlot() => Assert.Null(await fixture.Store.TryReserveHeadAsync(1, default));
        async Task PollIntent() => Assert.Equal(new RequestCancellationStatus(RequestState.Running, false),
            await fixture.Store.GetCancellationStatusAsync(active, default));
        Assert.InRange(await MedianAllocatedBytesAsync(PollSlot), 0L, payloadBytes - 1L);
        Assert.InRange(await MedianAllocatedBytesAsync(PollIntent), 0L, payloadBytes - 1L);
        SessionOperationException invalid = await Assert.ThrowsAsync<SessionOperationException>(() => fixture.Store.TryReserveHeadAsync(0, default).AsTask());
        Assert.Equal(ErrorCode.InvalidConfiguration, invalid.Failure.Code);
    }

    // The store runs on a separate thread. Use process-wide allocation deltas and a median to tolerate unrelated runner activity.
    private static async Task<long> MedianAllocatedBytesAsync(Func<Task> read)
    {
        await read();
        long[] samples = new long[7];
        for (int i = 0; i < samples.Length; i++)
        {
            long before = GC.GetTotalAllocatedBytes(true);
            await read();
            samples[i] = GC.GetTotalAllocatedBytes(true) - before;
        }
        Array.Sort(samples);
        return samples[samples.Length / 2];
    }
}
