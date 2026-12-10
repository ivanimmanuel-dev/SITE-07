# Team member contributions

Contribution evidence for Part 3 of the final project report, prepared December 10, 2026. This record covers the merged codebase through [`e60100ab134dcec7cd873ad103ea3d85edb6bd79`](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/e60100ab134dcec7cd873ad103ea3d85edb6bd79). Refresh the counts if the final submission includes later commits. All five members should confirm their descriptions and add work not captured in Git before the team agrees on the final report.

## Contributions by member

| Member | Non-merge commits | Recorded contributions and examples |
|---|---:|---|
| Ivan Immanuel Shaji | 31 | Application integration, alarm behavior, the redesigned operator console, repeatable WPF checks and technical documentation. [App logging integration](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/0fb9ad6), [operator console](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/497c85f), [repeatable WPF checks](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/ebabb93). |
| Navkirat Kaur | 20 | MessageBus and message contracts, TemperatureSensor, VentilationUnit with Manual/Automatic strategies, integration and test results. [MessageBus](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/e501d83), [TemperatureSensor](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/120cea5), [VentilationUnit](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/7d50f93). |
| Leslie Dountio Lontsi | 20 | Automated build/test workflow and MSTest setup; FireSuppression and AirQualitySensor research, implementation and tests; DataLogger message reception, queued SQLite persistence, failure/retry behavior and acceptance testing. [MSTest setup](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/b7c16f8), [receiver](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/0016288), [SQLite persistence](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/2cabfba), [acceptance tests](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/ceeedf7). |
| Roy Anadebe | 9 | LabDoor and PressureSensor functionality, initial WPF dashboard controls, wireframe and corrective changes. [LabDoor](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/b783932), [door/pressure work](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/84317de), [dashboard controls](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/0592948), [wireframe](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/07d6eaa). |
| Mauricio Ardon Hernandez | 5 | BackupGenerator, EmergencyLighting and initial SCADAController with tests; component setup/test documentation and the interactive terminal prototype. [Components and tests](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/a205117), [setup/test documentation](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/25e9183), [interactive prototype](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commit/758898f). |

## Counting method

Count author-attributed, non-merge commits reachable from the recorded baseline. Ivan's aliases `ivanimmanuel-dev` (22) and `Ivan Immanuel` (9) share the same GitHub identity and are combined. Navkirat's older email alias has no additional non-merge commits at this baseline. Counts sum to 85. This table excludes later unmerged work, including this contribution document.

```text
git shortlog -sne --no-merges e60100ab134dcec7cd873ad103ea3d85edb6bd79
git log --no-merges --format="%an %h %s" e60100ab134dcec7cd873ad103ea3d85edb6bd79
```

The [baseline history](https://github.com/ivanimmanuel-dev/CSCN72030-Sec2-Group7/commits/e60100ab134dcec7cd873ad103ea3d85edb6bd79/) and individual linked commits provide traceable evidence. This is a commit-count measure, not a line-count or effort measure.

## Differences requiring team confirmation

The history shows different commit granularity: Mauricio's `a205117` combines several components and tests, while Ivan's history contains separate application integration, UI, checking and documentation changes. That explains why a single commit cannot be treated as an equal quantity of work. It does not establish the full explanation for each member's contribution level.

Before submission, collect a factual statement from each member about substantial differences, including any paired work, reviews, testing or deliverables outside Git. Do not infer equal effort, assign contribution percentages from commit counts, or invent explanations for another member.

| Member | Additional contribution evidence or explanation to confirm |
|---|---|
| Ivan Immanuel Shaji | Pending member confirmation |
| Navkirat Kaur | Pending member confirmation |
| Leslie Dountio Lontsi | Pending member confirmation |
| Roy Anadebe | Pending member confirmation |
| Mauricio Ardon Hernandez | Pending member confirmation |

Team agreement on the final contribution section: **[Record names and actual approval date.]**
