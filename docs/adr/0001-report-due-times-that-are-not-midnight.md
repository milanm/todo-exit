# 0001. Report due times that are not midnight in the chosen time zone

- **Date:** 2026-12-11
- **Status:** Accepted
- **Who decided:** Milan asked for the report entry. Claude chose the shape below during an unattended run; Milan confirms it when he reviews the pull request.

## Context

To Do stores a due date as midnight in the time zone the task was made in, written in UTC. A task due on 25 November 2026 that was made in Belgrade is stored as `2026-11-24T23:00:00` UTC. todo-exit reads that moment in a chosen time zone (`--timezone`, the computer's zone by default, the browser's zone in the web app) and writes its calendar date.

When the chosen zone is not the one the task was made in, the date can be the day before or after, and Todoist then shows the task a day off. Until now nothing told the user. The parser kept only the date, so the one sign of a wrong zone, a due time that is not midnight, was thrown away.

## Decision

1. The parsed task keeps the due date together with its time of day in the chosen zone (`TodoItem.DueAt`). The due date is derived from it, so there is one source and a due time without a due date cannot exist.
2. A new loss kind, `due-time-not-midnight`, is written once for every task whose due time in the chosen zone is not 00:00. The message gives the due time, for example `Due time 2026-11-24 23:00 is not midnight in the chosen time zone, so the due date can be a day off in Todoist.`
3. The entry is written by `TodoistMapping.Map`, the code shared by the Todoist CSV export and the Todoist transfer. It therefore appears in `report.md` and `report.json` under `todoist`, and in the transfer plan and `todoist-transfer-report.*` under `todoist-api`.
4. The entry is per task. It is never folded into a count per list, because the user has to find the tasks.
5. The date that is written does not change. todo-exit reports; it does not guess another zone.
6. "Not midnight" is decided to the minute, the precision the message prints.
7. In the readable reports (`report.md`, the transfer report, the web page) these entries are listed after the entries of all other kinds. In `report.md` and the transfer report they have their own limit of 200; the web page keeps its one limit of 200 and fills it with the other kinds first. With a wrong zone there is one per task, and they must not push reminders to re-add or Todoist errors out of the list. `report.json` keeps every entry in the order it was found.

## Alternatives considered

| Alternative | Why not |
|---|---|
| Keep `DueDate` and add a second field for the time, or a flag | Two fields that can disagree. Nothing outside the parser sets `DueDate`, so deriving it costs nothing. |
| Correct the date by guessing the zone the task was made in | A guess that changes the user's data without saying so. A person who travelled has tasks from several zones. |
| Report it once for the whole export, in a section above the formats | A new section and a new property in `report.json`, and the user still would not know which tasks to check. |
| Count it per list like other bulk kinds | The count does not say which tasks are affected. |
| Write the entry for the CSV only | The two Todoist paths would drift apart; the transfer shows the same date. |
| Also write it for Markdown and `tasks.csv` | The request was about Todoist, where the date is acted on. Easy to add later. |

## Consequences

- With a wrong zone, every written task that has a due date gets an entry. `report.md` lists at most 200 of them per format, after the other kinds; `report.json` has all of them. That volume is the signal to export again with the right zone.
- A task is listed whenever its due time is not midnight, also when its date happens to be right, for example read in a zone a few hours ahead. The message says "can be".
- Two zones exactly 24 hours apart, such as Apia and Pago Pago, both read midnight. A date that is a day off between them is not reported.
- The bundled sample data was written for Central European time. Opened in a browser in a zone with another offset, it shows an entry for most or all of its 12 due dates (12 in UTC and New York, 11 in Johannesburg). In Central European time it still shows one, for "Change smoke alarm batteries", stored as 01:00 on the day summer time ends. The sample was left as it is.
- In a zone where a day has no local midnight because summer time starts at 00:00 (Santiago, Cairo, Havana, Beirut), tasks due on that day are probably listed in the right zone too. What To Do stores for such a day is not verified.
- `report.json` gets no new property, only a new value of `kind`. A reader that switches on known kinds sees an unknown one.
- The command-line summary lines at the end of a run do not mention the new kind.
- Whether To Do always stores midnight of the due date's own UTC offset, across daylight saving changes, is not verified on real data. If it does not, some tasks are listed in the right zone too.

## Links

- Tests: `tests/TodoExit.Core.Tests/DueTimeNotMidnightTests.cs`
- User documentation: [formats.md](../formats.md), "Due dates that can be a day off"
