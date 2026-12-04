# Verification

Run the repo's Invoke-Quality.ps1 with the native platform and RuntimeMajor 10 and 11. Run the unfiltered codemetr-csharp check from the tool manifest and the current 0.5.0 check with the same configuration. Compare Codemetr Cover 0.1.4 against the six native TRX/Cobertura pairs and the generated native config. Use the published Windows and Linux workflow matrix for both native environments.

For the bounded-read comparison, create one real SQLite store and active reservation, warm up ten calls, then sample seven batches of twenty reads. Compare median process-wide managed bytes per call in a dedicated process. Vary only the backlog (0, 10, 100 at 8 KiB each) for the reserve probe, and only the active input (128, 8192, 262144 bytes) for cancellation reads. Check outcomes on every call.
