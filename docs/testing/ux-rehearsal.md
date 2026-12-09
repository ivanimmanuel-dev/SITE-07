# UX scenario rehearsal and observation forms

Proposed T74 rehearsal, pending comparison with the agreed T67 plan. Course requirements: two GUI user stories, two or three observable acceptance criteria per story, a short goal-based scenario, observations, feedback and named participation records. Testers must also participate with another group for the course participation component.

## Build and setup

Record exact commit: **[ ]**. Machine and display size: **[ ]**. Application/fixture folder: **[ ]**. Scenario reset method: **[ ]**.

Use the same CSV set for rehearsal and the actual test. The normal application reads the longer SimulationData set. Short test fixtures have different values and timing. For controlled alarm preparation, use a separate copy of the build and place its chosen fixture CSVs in that copy's SimulationData folder. Preserve the original recording copy. Check that all nine CSVs are present, logging is Ready, and healthy readings are available before commands. Restart between sessions when clean equipment state is needed; Rewind resets inputs but retains settings and alarms.

## Scenario A door access

Story US-03: operator locks and unlocks the lab door.

Read aloud: "You are monitoring the facility and a technician needs access to the lab. Check the current door setting and allow the technician to enter. Once they have entered, secure the lab again. Confirm that the system accepted both changes."

Observable criteria:

- A1: Tester correctly identifies the initial Locked setting.
- A2: Tester changes it to Unlocked and identifies accepted feedback.
- A3: Tester returns it to Locked and verifies the setting and feedback.

Host setup: fresh application, healthy first door sample. Use Hold so a later fault does not unexpectedly change availability during this access task. Do not tell the participant button names or point to locations while reading the scenario.

## Scenario B retained alarm

Story US-09: operator acknowledges and resets alarms after their causes clear.

Read aloud: "The console has recorded an environmental alarm during your shift. Identify the affected device and recognise the alarm. After the facility returns to healthy conditions, clear the retained alarm record. Explain how you can tell the console has returned to normal."

Observable criteria:

- B1: Tester identifies the affected source and its abnormal condition.
- B2: Tester acknowledges the alarm and recognises the feedback or changed state.
- B3: After every condition clears and all devices have valid Online readings, tester resets the retained alarms and verifies Normal with an empty alarm list.

Host setup: rehearse a known alarm and recovery sequence using the agreed data. With the short temperature fixture, successive samples are 24, 31 and 26 C. Other devices can introduce additional alarms in those same cycles, so verify the complete alarm list and all sources' health before asking for a successful reset. Do not promise that one temperature recovery alone permits reset. Record actual setup steps after rehearsing; do not invent timings.

## Observation sheet copy for each tester

Tester name: **[ ]**. Their project team: **[ ]**. Start time: **[ ]**. Build: **[ ]**. Observer: **[ ]**.

| Scenario | Criterion 1 achieved | Criterion 2 achieved | Criterion 3 achieved | Hesitation or struggle | Assistance given | Unexpected behavior |
|---|---|---|---|---|---|---|
| A | | | | | | |
| B | | | | | | |

Record pass, fail or not observed for each criterion, with evidence. Record any assistance instead of counting assisted completion as unaided. A rehearsal by the hosting team is not a visiting-tester result.

Feedback: what was easy **[ ]**; what was confusing **[ ]**; clarity of feedback **[ ]**; confidence using it again **[ ]**.

## Reciprocal participation record

| FiveStack member | Other project tested | Start date/time |
|---|---|---|
| Roy Anadebe | | |
| Navkirat Kaur | | |
| Ivan Immanuel Shaji | | |
| Leslie Dountio Lontsi | | |
| Mauricio Ardon Hernandez | | |

## Rehearsal signoff

Agreed T67 plan checked: **[ ]**. T73 build confirmed: **[ ]**. Both scenarios rehearsed on that build: **[ ]**. Fixture paths and setup recorded: **[ ]**. Blank observation sheets ready: **[ ]**. Actual visitor results remain blank until the session.

## UX testing summary report

Hosting team: SITE-07 FiveStack. Members: Roy Anadebe, Navkirat Kaur, Ivan Immanuel Shaji, Leslie Dountio Lontsi and Mauricio Ardon Hernandez. Record actual members present separately: **[ ]**.

Date and time the test was held: **[ ]**.

| Visiting tester name | Their project team | Time they started testing |
|---|---|---|
| | | |
| | | |

Use the reciprocal participation table above to record each FiveStack member's other-team project and actual testing start time. The course caps an individual's UX score at 50% if they do not participate as another group's tester.

Two sample instructions provided: **[Record the two scenarios actually read to visitors. The proposed Scenario A and B above can be copied here after confirming they were used.]**

Most important observation a: **[Actual observed behavior and evidence.]**

Most important observation b: **[Actual observed behavior and evidence.]**

Changes we would implement with a fourth sprint: **[Link each proposed change to an actual observation or feedback item.]**

The sample people and times in the instructor's template are examples, not evidence for this team. Do not copy them as participants or results.
