# Tasks

- [X] T001 Record existing-code deep dive, scope, design and consistency review.
- [X] T002 Add and execute failing routing checks in tests/quality/Test-RuntimeFramework.Tests.ps1 (FR-002).
- [X] T003 Add matching TFMs and SDK; regenerate all lock files (FR-001/005).
- [X] T004 Select every test/child runtime in scripts/Invoke-Quality.ps1 and ValidationHostBuild.cs (FR-002).
- [X] T005 Update package layout and all consumers in eng/ for both runtimes (FR-003).
- [X] T006 Extend native CI, setup and consumer guidance (FR-004/005).
- [X] T007 Run Linux and Windows quality, metrics, audit, consumers and publish probes; record evidence (FR-001–005).

Sequential implementation; heavy checks run one at a time. All five requirements
have executable tasks. No ambiguities, unmapped tasks or Constitution conflicts were
found during pre-implementation consistency analysis. Native Windows evidence is a
required CI result, never inferred from cross-target compilation on Linux.

## Publication

- [X] T008 Qualify version `0.2.0-alpha.11` in the canonical Linux and Windows matrix for both runtimes.
- [X] T009 Record the verified producer files and publish the exact artefact through the existing trusted workflow.
- [X] T010 Verify both direct assembly targets in all nine served packages and update the public installation guidance.

The [canonical run](https://github.com/monstertacle/monstertacle.multisession/actions/runs/47581738038)
qualified both runtimes on Linux and Windows. The
[release record](../../eng/release-records/0.2.0-alpha.11.json) binds all nine
package hashes to the producer and its exact artifact.

The [publication run](https://github.com/monstertacle/monstertacle.multisession/actions/runs/47583545781)
verified the signed NuGet downloads against that artifact. An independent
feed check confirmed both framework assets and the repository signature in
each of the nine packages. The native Windows lease package contains
`net10.0-windows7.0` and `net11.0-windows7.0` assets.
