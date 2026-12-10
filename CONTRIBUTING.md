# Contributing

## Commits

Commit messages follow [Conventional Commits](https://www.conventionalcommits.org/en/v1.0.0/):

```
type(optional scope): what the commit does, as an instruction

Why the change was needed, if the summary does not make it obvious.

Refs: #123
```

-   **Types:** `feat` (new behaviour), `fix` (bug fix), `docs`, `refactor` (no behaviour change), `test`, `build`, `ci`, `chore`.
-   **Summary:** an instruction ("add", "fix", "remove"), no full stop, about 70 characters at most.
-   **Breaking change:** put `!` after the type (`feat!:`) and explain it in a `BREAKING CHANGE:` footer. Anything that breaks existing saves, or changes what the mod sends to the RimConnect server, counts.
-   One logical change per commit.

## Pull requests

-   **One self-contained change per pull request.** A reviewer should be able to hold it in their head. Around 100 changed lines is comfortable and 1000 is too many; split a large change into a series.
-   **Title** in the same format as a commit summary.
-   **Description:** fill in the template. Say what you want from the reviewer: few pull requests do, and in a [study of 80,000 of them](https://arxiv.org/abs/2602.14611) it was the part of a description most strongly linked with being reviewed and merged.
-   Say which RimWorld version you tested on, and add a screenshot for anything a streamer would see in game.

## Bugs

Reproduce a bug before reporting it, and put the steps in the issue: what you did, what happened and what you expected. Include your RimWorld version, the other mods you had active, and the relevant part of `Player.log`. [Open an issue here](https://github.com/Better-Scenes/RimConnect-mod/issues).

## Tests

`dotnet test --project Tests/RimConnection.Tests.csproj` runs on every pull request, without the in-game tests, which need the game. Run it with RimWorld installed before asking for review of anything that changes what the mod does in game. How to run it is in the README. This section is about what makes a test worth having.

A good test fails when the behaviour breaks and at no other time. Most of the rules below come from Google's [chapter on unit testing](https://abseil.io/resources/swe-book/html/ch12.html) and from [what goes wrong in machine-written tests](https://arxiv.org/abs/2410.10628), which is mostly the same list.

**Writing one**

-   **Test what a player or the server can see.** For the in-game tests that is what the mod sends the server and what the game logs. For the unit tests it is what a public method returns. Not private state, and not which internal calls were made: those tests break on every refactor and pass on real bugs.
-   **One behaviour per test, named as a sentence** that says what should happen: `A_viewers_purchase_is_collected_on_the_next_poll_and_acknowledged`. The name alone should tell a reviewer what broke.
-   **Expected values are written out, and come from what the mod should do.** Never work them out with the code under test, and never copy them from what the code returns today. The expected action hashes were made with `sha1sum`, not by running the mod.
-   **Readable top to bottom:** set up, act, check. Repeat a few lines before hiding the values that matter in a helper.
-   **The real game.** Anything that touches RimWorld is tested in RimWorld. The only stand-in is the server, which is private.
-   **Wait for the thing, not for a time.** Use `session.WaitFor(...)`. The one fixed wait is for the game to run a command it has collected, because the mod reports nothing when it does.
-   **Do not test what cannot break:** properties, constants, RimWorld itself.

**See it fail**

A test that has never failed has not been shown to check anything. Before committing one, break the code it covers and watch it fail with a message that points at the problem, then put the code back. Writing the test before the fix does the same job.

The test that runs every command was checked this way: with one action made to throw, it failed and named the family the action is in.

**When a test fails**

Work out which is wrong, the code or the test, before touching either. To get a failing test green, never:

-   delete or loosen the assertion, or change the expected value to match the output
-   add a retry, a longer timeout or a sleep
-   skip it

**Known bugs**

A bug that is real but not fixed yet gets an issue and a test that asserts the correct behaviour, marked `[Fact(Skip = "Known bug, issue #N: ...")]`. The fix removes the `Skip`.
