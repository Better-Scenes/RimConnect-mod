---
paths:
  - "Tests/**"
---

# Working on tests

Read the "Tests" section of `CONTRIBUTING.md` before adding or changing a test, and follow it.

The two rules that matter most when a test was written or changed by an AI assistant:

-   Watch the new test fail against deliberately broken code before calling it done, and say in the report that you did.
-   Never make a failing test pass by loosening or deleting an assertion, changing the expected value to match the output, adding a sleep or retry, or skipping it. If the mod is wrong and not being fixed now, file the bug and mark the test `Skip` with the issue number.
