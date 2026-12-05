# Acceptance evidence

Baseline commit `ff40e0465252dd5b39f109d322986457065578d6`. See [the findings and alternatives](research.md), [acceptance criteria](spec.md) and [tracking](tasks.md). The measurements use the production SQLite implementation on Linux x64 and .NET 11.

| Median managed bytes per call | Baseline | Candidate |
| --- | ---: | ---: |
| Saturated reserve, 0 queued inputs of 8 KiB | 4,586 | 3,154 |
| Saturated reserve, 10 queued inputs of 8 KiB | 392,626 | 3,154 |
| Saturated reserve, 100 queued inputs of 8 KiB | 3,881,346 | 3,154 |
| Cancellation observation, 128-byte input | 9,554 | 1,530 |
| Cancellation observation, 8 KiB input | 41,810 | 1,530 |
| Cancellation observation, 256 KiB input | 1,059,425 | 1,530 |

After ten warmups, each isolated probe takes the median of seven batches of twenty calls. The reserve probe uses one occupied slot. The cancellation comparison uses the full public read consumed by the old observer and the status read consumed by the new observer. Both 32 KiB acceptance checks failed on the baseline and passed on the candidate. The checked-in integration test uses a looser one-payload ceiling to tolerate process-wide test-runner allocations. This experiment measures managed allocations; throughput, latency, disk reads and workloads with many active reservations were outside its design.

## Dispatch and storage

The SQLite tests exercise saturation, invalid capacity, missing rows, invalid stored states, running and terminal intent. The default query implementation was exercised through a store which fails after the provider starts. It yields an unknown outcome and retains the reservation. Existing tests cover FIFO, workspace exclusion, confirmed release, public dispatch evidence and pre-send refusal.

Two independent opposing reviews identified a missing link between the allocation probes and the actual dispatcher. A test double proposed for that path exceeded the existing inheritance-depth guard. The final regression uses the real store. In the provider callback it deliberately separates the scalar cancellation marker from the public snapshot in one isolated database. Restoring only the old watcher makes the test fail with `TimedOut`. With the candidate it returns `Cancelled`, records unknown certainty and retains the reservation. All four focused SQLite status tests passed. Normal cancellation writes both representations atomically.

Both reviewers accepted the final delta after checking the measured mutation. Initial reviews took 44 and 65 seconds (five and seven tool batches). The first follow-up took five and eleven seconds (two batches each). The final follow-up took five and ten seconds (two batches each). The dispatcher retains its full pre-send validation and conservative handling of uncertain external execution.

## Quality scope

The full static check with both the repository tool (0.1.0) and the locally updated tool (0.5.0) passed on 623 files and 664 types, with zero skipped inputs, parse errors and violations. The equivalent baseline covered 620 files and 661 types. [Verification](quickstart.md) defines the native gates. The workflow attached to a commit on this feature branch records platform-specific tests, audits, package consumption and published-host checks against its exact source.

The final local source manifest is `525dd0a95d271ae0da2cdaf12445c91de2ef304e9026fd428423c3f07ed6c99d`. Each native Linux Release gate ran 1,368 tests across six suites with zero skips. The eight product libraries covered 3,912/3,998 lines on .NET 10 and 3,913/3,998 on .NET 11. The baseline Linux .NET 11 result was 3,894/3,984.

Codemetr Cover 0.1.4 with the six TRX/Cobertura pairs also includes the validation host. Both runtimes reported a complete passing gate and 100% line / 93.7% branch coverage on the feature diff against `ff40e046`. The first run exposed the missing-request branch of the default status method. The existing ownership test now exercises an accepted ID and a missing ID through that default. The default method and the SQLite status projection each reached 100% line and branch coverage. The tool also emits a warning about one unreported file while its final unreported list is empty. The eight-library totals above come from the separate native coverage inventory.

The production tree is `a0ee69dba18af40001614854e9d54696c3a10a91`. The initial [native matrix](https://github.com/monstertacle/monstertacle.multisession/actions/runs/47424190954) and [repository guard](https://github.com/monstertacle/monstertacle.multisession/actions/runs/47424190991) ran against its implementation commit `97c9dd77`. The additional fallback assertions change only the test input to the quality gate. The [quality history for this feature](https://github.com/monstertacle/monstertacle.multisession/actions/workflows/ci.yml?query=branch%3Afeature%2F016-bounded-store-reads) records the exact commit and native evidence for each run.
