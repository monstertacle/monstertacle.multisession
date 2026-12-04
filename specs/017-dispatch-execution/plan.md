# Implementation plan

## Source and contracts

Baseline commit `93268370dc36de446159d7008928b8b6a68303bd`; RequestDispatcher.cs SHA-256 `ecfcb2df0e3b7f79454db09c86b2e291154b0b13f72977ab32282d7ae487c1e2`. The unfiltered 0.5.0 analysis measured 40 coupled types, 117 logical lines and a maximum cyclomatic complexity of 15 in SendAsync. The coupling threshold is 40. The baseline passes.

RuntimeWorker.RunAsync uses the public result to decide whether to wait and distinguishes request failures from store faults. SessionRuntime.DispatchAsync provides an expected request identity. RequestScheduler reserves atomically. The dispatcher reads the frozen dispatch and checks the public request even when the dispatch projection is absent. A durable pre-send cancellation returns a handled result. Caller cancellation during either post-reservation read commits Cancelled/NotStarted and throws. The existing query, cancel and commit contracts are described in [the orchestration contract](../001-agent-multisession/contracts/orchestration-details.md) and [the SQLite read specification](../016-bounded-store-reads/spec.md).

## Decision

The extraction advocate identified one boundary after binding validation. Timers, callback acknowledgement, monitoring, reply normalization and end confirmation form one external provider attempt. The opposing architect defended a single visible transition from reservation to durable completion, including the order of failure writes and callback shutdown. A shared persistence writer would introduce another component and obscure which phase can decide that execution is uncertain. Keep the known completion on the coordinator and the unconfirmed external outcome on the attempt. Both use the same reservation-scoped diagnostics and report only after the store acknowledges the write.

Use one internal DispatchExecution per dispatcher with immutable store, clock and output limit. Keep all mutable attempt state local to SendAsync. Preserve the existing observation sink, cancellation watch, termination and reply policies. Keep the attempt's exception handling and finally order, including preservation before closing the sink on a provider failure. Preserve the use of the frozen reservation in the uncertainty write. Consolidate only the identical pre-send read failure handling. Keep writes outside the read try block.

## Verification

The public-entry regression cases cover no eligible reservation, exact-host dispatch, cancellation on either side of send, confirmed termination, uncertain results, revision conflicts, lost acknowledgements and diagnostic ordering. The baseline focused Linux/.NET 11 runs passed 105 unit and 78 integration cases. Repeat the same filters, compare both types in the full static analysis, check the frozen candidate with both architects and run native quality gates. The change is behavior-preserving.
