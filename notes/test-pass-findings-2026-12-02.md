# Test pass findings, 2026-12-02

Raw findings from a manual pass over production, grouped by likely root cause rather than
by the order they were reported. Severity is about blast radius, not effort.

---

## P0 Execution safety

One player's submission can degrade the app for everyone, so this outranks the rest.

1. An infinite `while` loop of `console.log` can break the app.
2. An infinite loop can break a game and leave the submission unfindable.
3. Enforce a ceiling on how much a submission is allowed to run.

### What the code actually does today

- `cpu_time_limit` and `memory_limit` **are** sent (`Judge0ExecutionEngineStrategy.cs:54-55`,
  from `TimeLimitMs` and `MemoryLimitKb`), and Judge0 status `5` maps to
  `ExecutionEngineResultStatus.TimeLimitExceeded` (`:220`).
- `wall_time_limit` and `max_file_size` are **not** sent.
- There is no stdout truncation anywhere in `StackDuel.Infrastructure/ExecutionEngine` or
  `StackDuel.Application/ExecutionEngine`.

### Leading hypothesis

A tight logging loop should trip `cpu_time_limit`, so the absence of a limit is probably not
the fault. The more likely mechanism is unbounded stdout: the batch harness separates real
output from the test framework's JSON report by marker splitting
(`VitestJavaScriptBatchTemplateStrategy.SplitStdout`). Megabytes of user logging either
pushes the report past Judge0's output cap or makes the markers unparseable, so
`ParseBatchOutput` cannot produce per-case verdicts and the submission never reaches a
terminal state. That would present exactly as "the game breaks and the submission is not
found."

### Verify before fixing

- Submit `while (true) console.log("x")` against a batched-mode problem in scrum and capture
  the raw Judge0 response: status, `time`, and whether `stdout` is truncated.
- Confirm whether `ParseBatchOutput` throws, returns empty, or silently drops cases.
- Check what the submission pipeline does with that failure: is the row left non-terminal?

### Candidate fixes

- Send `wall_time_limit` and `max_file_size` alongside the existing limits.
- Cap stdout on the way in, before parsing, and treat an over-cap submission as a definite
  verdict rather than an error.
- Make a parse failure terminal and surfaced, never a stuck submission.

---

## P1 Real-time game and lobby state

Seven separate reports that are probably a small number of missing or unlistened events.
Worth one investigation rather than seven patches.

4. Closing a lobby does not let the other player leave.
5. A closed lobby still shows `2/10` players.
6. Forfeit does not show right away.
7. When every player forfeits, the game should say so.
8. A player skipping a problem should be visible to others.
9. Active games are not always updated.
10. FFA player count requirement does not match.

Note on 10: `StartGameHandler.cs:40` gates on `game.Participants.Count < gameMode.MinPlayers`
and `GameJoiner.cs:44` gates on `MaxPlayers`, so the mismatch is likely either the seeded
`MinPlayers`/`MaxPlayers` for the FFA mode or the copy shown in the client, not the rule
itself. Check the seeded FFA row first.

---

## P2 Problem content correctness

11. Count consonants should cover lower case, upper case, and other edge cases.
12. The digit sum constraint may be wrong.
13. Min coin challenge needs edge cases checked.
14. Audit constraints and edge cases across every problem.
15. Constraints are maintained in two places and drift. Make the displayed constraints derive
    from one source, ideally the studio generation parameters, so the question text and the
    generator cannot disagree.

Item 15 is the structural one. Fixing it makes 11 through 14 verifiable instead of a
recurring manual audit.

---

## P2 Problem selection

16. Digit sum and array sum appeared back to back.
17. Find min and find max appeared one after another.

Selection should avoid serving near-duplicate problems consecutively within a game. Needs a
notion of similarity or category on the problem, which does not exist yet.

---

## P2 Studio and test cases

18. Allow sample cases to be private, or add a way in studio to author private edge case test
    cases.

Relates to the visible/editable test file thread: the trust boundary is that whatever the
solver can see must never be the thing that decides the verdict.

---

## P3 Editor and UX

19. No cooldown display when sending messages. The limit exists but is invisible, so it reads
    as the app being broken.
20. Advanced type checking in the editor.

---

## Suggested order

1. P0, after reproducing it in scrum. It is the only item where one user harms others.
2. P1 as a single investigation into game state event coverage.
3. Item 15, since it converts an open-ended content audit into a one-time fix.
4. Everything else.
