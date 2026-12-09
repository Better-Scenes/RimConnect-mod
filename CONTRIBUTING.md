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
