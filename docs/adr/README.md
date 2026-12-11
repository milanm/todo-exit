# Architecture decision records

One page per important decision, so the reason for it can be read later without the chat it was made in.

## When to write one

Write an ADR for a decision that is architectural, that chooses a technology, vendor or integration pattern, that sets a product rule which shapes the code, or that reverses an earlier decision. When unsure, write one.

- The file is `docs/adr/NNNN-short-title.md`, four digits from 0001. Numbers are never reused or changed.
- It goes into the same commit as the change it decides, or with the design spec when there is one.
- Start from [template.md](template.md).
- A reversal is a new ADR. The old one stays as it is, except for its status, which becomes `Superseded by NNNN`.

## Records, newest first

| No. | Title | Date | Status |
|---|---|---|---|
| [0001](0001-report-due-times-that-are-not-midnight.md) | Report due times that are not midnight in the chosen time zone | 2026-12-11 | Accepted |
