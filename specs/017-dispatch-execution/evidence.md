# Dispatch execution verification

## Static measurements

The comparison uses the unfiltered 0.5.0 analysis on baseline `93268370dc36de446159d7008928b8b6a68303bd` and the candidate product diff with SHA-256 `3b2b37ea3cb0c7c40faca57e421a25bc6bd3d62f303f8984938aa71121508ffb`. Both versions used the repository metric configuration. To reproduce the product digest, run `git diff --binary 93268370 <candidate> -- src | sha256sum`. Including the regression test with `-- src tests` gives `ef1088b12b5b68be465526da004426fe1b0020cea226bdb04eb3b0f0f2ee8931`.

| Type | Coupled types | Logical lines | Maximum member complexity |
| --- | ---: | ---: | ---: |
| RequestDispatcher before | 40 | 117 | 15 |
| RequestDispatcher after | 30 | 62 | 14 |
| DispatchExecution after | 28 | 48 | 15 |

The union of the two dependency sets contains the original 40 dependencies plus the new internal DispatchExecution type. SendAsync still has a maximum cyclomatic complexity of 15. The refactor isolates that branching in the provider attempt. Both the pinned 0.1.0 guard and the local 0.5.0 guard checked 624 files and 665 types with zero violations, parse errors and skipped files. The analyzer uses platform references only; both revisions reported the same number of unresolved compilation diagnostics across the repository. The native builds check the full solution with its package references.

## Opposing architecture reviews

The extraction review followed the authorization boundary through the public host and worker callers. The opposing review defended keeping all persistence and cancellation branches visible in the coordinator. Both approved the same frozen product diff after independently checking the original and the candidate. Their principal concern was the division between two store writes. Known completion remains the coordinator's decision. Only the provider attempt can determine when it must preserve uncertainty before closing its observation sink. Both writes use the same dispatch diagnostics and report only after the store acknowledges the write. A separate writer would add another handoff to both paths.

The original and extracted bodies of SendAsync and CompleteCancellationAsync were compared after normalizing dependency names and the method access modifier. The comparison had no differences. Every mutable timer, callback, token source and send task belongs to the individual call. The coordinator still reads the request when the frozen snapshot is absent. Neither read error handler encloses a completion write. Candidate reviews took 16 and 20 seconds, each using three batches and twelve individual read or measurement calls.

## Behavioral checks

The same public-entry regression selections passed before and after the edit on Linux with .NET 11: 105 unit tests and 78 integration tests with zero skips each. CancellationDeadlineTests.CancelsBeforeSnapshotWithoutSending and RequestDispatcherTests.RevokedProjectionDoesNotSend cover distinct outcomes when the projection is absent. BeforeSendCancellationTests and DispatchStoreFailureTests exercise caller cancellation during either pre-send read, an ambiguous store acknowledgement and an unconfirmed external outcome. StoreAcknowledgementControlsCompletionEvent checks when diagnostics can report completion.

The first full Linux run timed out at the unit test's outer two-second wait in DoesNotMistakeCancellationAcknowledgementForEnd. The log did not identify a cause for the delay. The test now observes entry into native cancellation and asserts the exact Cancelled/Unknown error, one native call, retained reservation and stored uncertainty. Each wait has a five-second hang guard. DispatchTermination still allows one second for end confirmation. The separate SQLite test PublishesRunningCancelWithinTwoSecondsAndRetainsReservation measures the specified two-second limit from cancellation to durable visibility.

All four strengthened cases passed against the original dispatcher. In a separate negative control, treating a native NotStarted acknowledgement as ConfirmedEnded caused exactly the NotStarted case to fail because dispatch returned successfully. The other three passed. The extraction advocate reviewed this test delta in 7 seconds with eight read or measurement calls. The opposing architect used 16 seconds and nine calls.

In the full Linux .NET 11 run, the coordinator reached 100% measured line and branch coverage. DispatchExecution reached 95.7% line and 71.4% branch coverage. The most complex member, SendAsync, measured 93.7% line and 65% branch coverage on both sides of the move.

The pull request's required quality and package-consumer checks bind the native Windows and Linux verdicts for .NET 10 and 11 to the reviewed revision.
