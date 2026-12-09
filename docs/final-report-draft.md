# SITE 07 final project report draft

FiveStack: Roy Anadebe, Navkirat Kaur, Ivan Immanuel Shaji, Leslie Dountio Lontsi and Mauricio Ardon Hernandez.

Prepared December 9, 2026 for T74. This draft records the merged baseline `e60100ab134dcec7cd873ad103ea3d85edb6bd79`. Final submission must use the build confirmed after T73 and the correction/retest work in T76–T78. Visiting-tester outcomes and team explanations remain blank for actual evidence.

## Project and delivered behavior

SITE-07 is a simulated research-facility monitoring and control application. Nine devices read repeatable CSV inputs. The WPF dashboard presents readings, availability, operating settings and alarms. The shared MessageBus distributes telemetry, commands, results and alarm events. DataLogger queues snapshots and saves metadata and full JSON to SQLite, with duplicate-ID protection and explicit recovery after storage failure.

## Part 1 User story completion

The following delivery classification follows the team's Sprint 2 demonstration deck. Implementation and automated checks support the listed behavior; final story acceptance must be confirmed by the team against its SRS and board. No new delivery sprint is inferred from the date of later documentation commits.

| Story | Delivered behavior | Reported delivery sprint | Evidence |
|---|---|---|---|
| US-01 | Nine devices displayed together | 2 | MainDashboard and tools/WpfChecks |
| US-02 | Repeatable simulated conditions | 1 | SimulationDataReaderTests |
| US-03 | Lock/unlock the lab door | 2 | LabDoorTests and WpfChecks |
| US-04 | Manual/automatic ventilation | 1 | VentilationUnitTests, AirQualityVentilationTests |
| US-05 | Start/stop backup generator | 1 | BackupGeneratorTests |
| US-06 | Emergency lighting controls | 1 | EmergencyLightingTests |
| US-07 | Arm and confirm suppression activation | 2 | FireSuppressionTests and WpfChecks confirmation callback |
| US-08 | Environmental alarms | 2 | AlarmFlowTests and sensor tests |
| US-09 | Acknowledge/reset retained alarms | 2 | AlarmFlowTests and WpfChecks |
| US-10 | SQLite activity record | 2 | DataLoggerAcceptanceTests, SqliteDataLoggerTests, LoggerIntegrationTests |
| US-11 | Commands affect the selected device | 1 | SCADAControllerTests and PrototypeIntegrationTests |
| US-12 | Clearly show unavailable devices | 2 | FailureHandlingTests and WpfChecks |
| US-13 | Predictable startup and safe close | 2 | PrototypeIntegrationTests and LoggerIntegrationTests |

The deck reports 13 stories and 66 points delivered overall, with 42 points in Sprint 2. No undelivered story is identified in that deck. This is the team's reported delivery position, not a claim that every UX acceptance criterion has passed. Confirm the final delivered/undelivered list against the approved board before submission.

### Stories not delivered

| Story ID | Description |
|---|---|
| Pending final team confirmation | The Sprint 2 deck identifies none. Confirm the position at the end of Sprint 3 before replacing this row with N/A. |

## Part 2 Testing review

| Required field | Baseline evidence |
|---|---|
| Percent code coverage | FiveStack backend: 89.69% lines, 84.90% branches. WPF excluded from that measured scope. |
| Number of unit tests | 272 unit/component test cases, using the classification below |
| Number of integration tests | 79 integration test cases, using the classification below |
| Number of systems tests | 22 automated WPF/backend functional assertions in a separate tool run; not 22 additional MSTest cases |
| Where the tests exist | [Backend tests](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/tree/e60100ab134dcec7cd873ad103ea3d85edb6bd79/FiveStack.Tests), [WPF checks](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/tree/e60100ab134dcec7cd873ad103ea3d85edb6bd79/tools/WpfChecks) |
| Did you complete UX testing Y/N | **[Team to confirm using named visiting-tester records and reciprocal participation. No answer inferred from automated tests.]** |

Counting policy: the 351 executed MSTest cases are partitioned into 272 component cases and 79 integration cases. Integration classes are AirQualityVentilationTests (1), AlarmFlowTests (38), DataLoggerAcceptanceTests (5), DeviceCsvIntegrationTests (3), FailureHandlingTests (4), LoggerIntegrationTests (2), PrototypeIntegrationTests (14), SCADAControllerTests (9) and SqliteDataLoggerTests (3). Other classes are component cases; some use a real bus or filesystem around one principal component, so this is an explicit reporting convention rather than a claim that every case is a strictly isolated unit test. Data-driven rows count as executed cases. The separate system-check tool exercises the composed WPF/backend with test callbacks; it does not automate every real modal dialog or replace human UX testing. Have the team confirm this convention before submission.

The December 9 baseline solution built in Release with zero warnings and zero errors. Detailed measured results, scope, commands and links are recorded in [T74 validation evidence](testing/t74-validation.md). Raw reports stay in ignored TestResults/t74. Coverage percentages describe executed code paths, not a percentage of requirements or proof of correctness.

Backend checks exercise devices, CSV validation, publish/subscribe delivery, command routing, alarms and SQLite recovery. WPF functional and presentation checks are separately runnable from tools/WpfChecks. They must not be added to the MSTest count as though they were the same suite.

Existing [application checks](testing/application-checks-2026-11-27.md) report earlier UI timings and first-time-operator checks. Those historical notes do not supply the named visiting testers, timestamps, observations and reciprocal participation required by the course UX assignment.

## Part 3 Team member contributions

Counts below exclude merge commits at the baseline and consolidate known aliases. They are an audit aid, not an effort score. Reviews, pairing, documentation outside Git, meetings, test participation and differences in commit size are not measured by these counts.

| Member | Non-merge commits | Examples of attributable work |
|---|---:|---|
| Ivan Immanuel Shaji | 31 | Logger app integration `0fb9ad6`; SITE-07 console `497c85f`; repeatable WPF checks `ebabb93`; application results and documentation |
| Navkirat Kaur | 20 | MessageBus `e501d83`; TemperatureSensor `120cea5`; VentilationUnit and strategies `7d50f93`; integration and test results |
| Leslie Dountio Lontsi | 20 | MSTest `b7c16f8`; build/test workflow `f93fd19`; FireSuppression/AirQualitySensor design and implementation; DataLogger reception `0016288`, persistence `2cabfba`, acceptance tests `ceeedf7` |
| Roy Anadebe | 9 | LabDoor `b783932`; pressure/door work `84317de`; initial WPF dashboard controls `0592948`; wireframe `07d6eaa` |
| Mauricio Ardon Hernandez | 5 | Generator, lighting and initial controller/tests `a205117`; component/test notes `25e9183`; interactive prototype `758898f` |

Evidence command: `git shortlog -sne --no-merges e60100a` and `git log --no-merges --format="%an %h %s" e60100a`. Ivan's two aliases contribute 22 and 9 commits respectively. The gap between 5 and 31 commits requires discussion, but does not establish a substantial effort difference by itself.

GitHub evidence: [baseline commit history](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commits/e60100ab134dcec7cd873ad103ea3d85edb6bd79/). Named example hashes in the table identify attributable code changes. These counts cover the baseline only; refresh them for the final agreed submission commit.

Team explanation of substantial contribution differences: **[Awaiting factual explanations and confirmation from all five members.]** Add review/pairing/testing evidence where relevant and describe specific work, rather than assigning unsupported percentages.

Team agreement before submission: **[Names and date of actual approval.]** The instructor's Part 4 is completed by the instructor, so it is not authored here.

## UX plan rehearsal and actual results

Use the [two-scenario rehearsal and observation forms](testing/ux-rehearsal.md). T74 depends on the agreed T67 plan, which has not been supplied here. Confirm the proposed stories/scenarios against T67 before the session. Record the tested commit, fixture choice and tester identities. Leave actual results blank until a real session occurs.

Session date/time: **[ ]**

Hosting members present: **[ ]**

Visiting testers and their teams: **[ ]**

Each member's other-team testing and start time: **[ ]**

Two most important actual observations: **[ ]**

Changes supported by those observations: **[ ]**

## Remaining release work

Confirm T67 and the T73 tested build before completing T74. T77 starts after T76's UX corrections merge: rebuild that exact commit, run automated checks and repeat the affected usability/integration cases. T79 depends on T77 and T78: assemble the tested source, required inputs, setup instructions, UX plan, UX report and final report; verify extraction/build/run using the instructions; obtain the team's actual approval. None of those future approvals or test results is claimed in this draft.
