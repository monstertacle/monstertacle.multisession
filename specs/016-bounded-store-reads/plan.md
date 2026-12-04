# Implementation plan

## Summary

Bound the input materialized by two recurring reads. The durable reservation and cancellation transactions remain authoritative. Evidence, baseline and alternatives are in [research](research.md).

## Technical context and constitution check

C# with the existing .NET 10 and 11 targets, Microsoft.Data.Sqlite, xUnit and the existing store fixtures. Preserve transaction boundaries, fail-closed recovery, provider neutrality and the pre-send gate. Use real SQLite and test doubles for distinct contracts. Own the comparison in this feature branch. Retain the checked-in tool versions and baseline rules.

## Project structure and decisions

1. In Common/Scheduling expose the existing positive-limit capacity predicate to the storage adapter. Use it before queue projection in Storage.Sqlite, within the same transaction. Keep invalid-limit handling.
2. Add an additive default query-store operation with a typed state/intent result and the existing snapshot read as fallback. SQLite implements it using existing scalar columns. Use it in the recurring watch loop only. Preserve the full snapshot for the public query and the final pre-send check.
3. Verify using [quickstart](quickstart.md). New acceptance tests must first fail for an observed behavioral reason. Inspect all Codemetr review signals in context; numbers alone do not mandate an API split.

No new store format, schema migration, retry policy, provider operation or deployment is needed.
