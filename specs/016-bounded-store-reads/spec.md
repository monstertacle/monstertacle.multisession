# Bounded store reads for occupied workers

## User scenarios and testing

### US1. A saturated host checks for eligible work (P1)

Given one occupied slot and 100 queued requests, a capacity poll returns no reservation. The quantity and size of waiting inputs must not determine allocations on this path. When capacity is available the existing selection order applies, including per-session FIFO, workspace exclusion and exact host-controlled request identity.

### US2. A running worker observes cancellation (P1)

The running cancellation observer needs the stored state and cancellation intent. Polling an active request must use memory independent of its frozen input size on SQLite. An existing custom store must retain its snapshot-based behavior. The caller reading public request evidence continues to see all acknowledged native observations.

### Edge cases

Invalid capacity, uncertain reservations, missing requests, storage faults, terminal state, cancellation before send and cancellation while the provider runs retain their current outcome or refusal. Successful observation never grants execution or recovery authority.

## Requirements

- FR-01. Use the same capacity rule for default and host-controlled dispatch and reserve atomically.
- FR-02. Read a bounded cancellation projection while monitoring running sends. Keep the pre-send check and its failure semantics.
- FR-03. Support existing query-store implementations without changing their source. Keep the on-disk schema and current-version compatibility rules.
- FR-04. Preserve caller cancellation and storage failure handling through the dispatcher. Failed observation cannot establish an external end.

## Success criteria

- SC-01. With the only slot occupied, median allocated bytes per failed reserve at 100 waiting 8 KiB inputs stay below 32 KiB.
- SC-02. With a 256 KiB active input, median allocated bytes per SQLite cancellation-status read stay below 32 KiB.
- SC-03. Real store tests verify saturated polling, invalid capacity, missing/queued/running/cancelled state and full evidence reads. Dispatch tests cover fallback and observation failure.
- SC-04. Validate both target runtimes, the native test inventory, established guards and updated local measurements. Record platform and test scope separately.
