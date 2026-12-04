# Separate dispatch authorization from provider execution

An automatic worker and a host dispatching an explicitly named request must continue to use the same public RequestDispatcher operation. It reserves new work, checks the frozen snapshot and the full pre-send cancellation record, validates the provider binding and commits known outcomes. One internal component owns the lifetime of the authorized external call.

## Acceptance

- The dispatcher and the extracted execution type each have fewer than 40 coupled types in the full repository analysis under the existing rules. Report both counts, logical lines and maximum member complexity, including the cost introduced by the extraction.
- Public signatures, store format, cancellation precedence, confirmation rules, diagnostic events and acknowledgement semantics stay compatible. An uncertain native outcome retains its reservation. An ambiguous store acknowledgement never authorizes a retry.
- The same focused dispatch and SQLite tests pass before and after the edit. The repository guard, native quality matrix and package consumers exercise the delivered source.
