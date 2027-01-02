---
name: skills-writer
description: "Creates and updates skill files (.claude/skills/*/SKILL.md), agent files and CLAUDE.md. Triggers: creating/updating a skill, adding a rule to CLAUDE.md, documenting a subsystem for agent context."
---

# Skills Writer

In this repository this file takes priority over any other skill about writing skills: a personal or global `skills-writer`, or a plugin's skill creator. Where they disagree, follow this one.

Its rules cover every guidance file here: the skills in `.claude/skills/`, agent files and `CLAUDE.md`.

## Mental Model

A skill is **a map and a list of landmines**, not an encyclopedia. It points an agent at the right code and docs and warns about what isn't obvious from reading them. If a fact already lives in source, this project's own docs, or `CLAUDE.md`, **link, don't restate**.

A good skill answers three things and stops: **where** the relevant code/docs live, **what gotchas** aren't obvious from reading them, and **what patterns** recur. Default to pointers and tables; include code only when the snippet is a pattern that can't be conveyed by pointing at a file. Every line is re-read into context on every load, so a skill that says *less* but points *accurately* beats a thorough one.

## Where Skills Live

All skills for this project live under `.claude/skills/<skill-name>/SKILL.md` in this repository, so that everyone who clones it has them. Never write a project skill outside the repo: not into `~/.claude/skills/`, not into a sibling repo, not into a plugin. The folder name must match the `name` in frontmatter.

A skill with `disable-model-invocation: true` (`coder`, `artist`, `designer`) is a role that the user starts by name. Leave that line out for a skill that agents should load by themselves.

## Where a Rule Goes

- **Find the specific skill first.** A rule goes into the skill for the topic, or into the step of the workflow skill that was skipped. `CLAUDE.md` is the last resort, for what every agent needs in every task.
- **A rule the user gives for next time is written down in the same turn.** "I'll do X from now on" without an edit to a skill or `CLAUDE.md` is lost with the session.
- **A brief for another agent points at the skill** and doesn't repeat it. A fact that every brief on a topic has to carry belongs in that topic's skill.

## Growing a Skill: Damped Response

A skill is rarely written whole. It grows as **pulls** act on it, and a pull is *any* change: a question to answer, a request to create the skill from scratch, or an edit to extend it. **Don't satisfy a pull 100% inside the skill.** Treat demand as an elastic pull and the skill as an object resting in sand: a pull moves toward a fuller answer, the skill responds **damped** (moves part-way, not all the way), and **retains** its new position.

**Default: a 100% pull moves about 20%, including the pull that creates the skill.** When a pull *could* be answered in full inside the skill, add only its broad orienting fifth: a concrete signpost plus a one-sentence shape of the answer. The first draft of a new skill starts at the signpost too. A topic that really recurs reaches full coverage in a few pulls; a one-off never bloats the skill past its signpost.

**Cut test, run before every write.** Draft freely, then delete down to a signpost: a pointer (file/symbol) plus one sentence of shape. If the addition still runs past 2–3 sentences, or repeats anything the pointer already reveals, it has failed the 20% rule. Cut and re-check.

**Three exceptions. Place these by hand, at full strength, not through the elastic:**

1. **Landmines.** A non-obvious, expensive-to-rediscover gotcha that *isn't* evident from the source you point at is a sharp fact, not a sample to be averaged. State it unhedged and complete. "Full strength" means *firm, not long*: a landmine is still one or two sharp sentences, and "link, don't restate" still applies.
2. **Bimodal pull.** When a skill is dragged toward a low-density middle between two distinct sub-topics, don't settle in the valley. Split into two skills, each with its own focus.
3. **Converging pull.** Before drafting a new skill for a fresh gotcha, check whether it's one instance of a *general* principle another skill already documents. If so, generalize that skill's existing section and add this case as a second example.

**Pick the rule's level before writing it.** This applies to any rule in any guidance file. Name two other areas of the project where the same rule would apply. If it applies there too, write the general rule and use this case as its example, because a rule written for one area invites a copy for every other area. Keep a rule area-specific only when its reason exists only in that area.

**Signpost quality bar.** A nudge must name *where to look* (a file, class, or relationship), not merely assert that something exists. "X interacts with Y" raises a question without reducing search cost; "see `Foo.Bar` in `File.cs`, which routes through Z to avoid a deadlock" reduces it. A vague signpost is worse than none: it costs context and resolves nothing.

## Prose Style: Clarity Beats Brevity

Cut length that adds *reading*, never length that adds *understanding*. Density and clarity are separate axes: a longer sentence that lands the first time beats a compressed one the reader has to decode. The damping rules above govern which *facts* earn a line, not how tightly the sentence carrying them gets compressed.

Three habits that buy density with clarity:

- **Em-dash restatement.** `<claim> — <same claim, negated>` is one fact in two coats. Keep the positive half and delete the rest.
- **Algorithm name in place of observable effect.** Say what changes for the reader and point at an API member they can inspect, not at the technique's academic name.
- **Imperative that hides the subject.** "Set X to Y to do Z" makes the reader the subject and the API an object. Make the API the subject so the line reads as documentation, not a command.

**Read-aloud test.** If a clause after a dash repeats the clause before it, or the sentence runs out of breath, rewrite it. Do not shorten it.

❌ "Call `IWorld.From(origin)` to rebase queries and avoid float32 cancellation — never query in absolute coordinates."

✅ "`IWorld.From(origin)` gives the same world with all points counted from `origin`. Far from 0,0 the numbers stay small, so nothing is rounded."

## Plain Language

Write in plain English, as this repo's `CLAUDE.md` does. Short sentences, small words, no jargon, no invented hyphenated terms. Don't open a sentence with a heavy qualifier or dramatic emphasis. Assume the reader has no special vocabulary: use a technical term only when the topic needs it, and prefer the term this codebase already uses over a fancier synonym.

❌ "This skill delivers a robust, developer-focused deep-dive into the nuanced, multi-faceted intricacies of quest state."

✅ "This skill explains how a quest keeps its state and where that breaks."

## Authoritative Sources (do not duplicate)

Before writing anything, identify where the ground truth already lives:

- **Source code**: class outlines, property lists, method signatures, call sites.
- **This project's own docs**: `CLAUDE.md`, `UI-STYLE.md`, `MAP-LEARNINGS.md`, `PERFORMANCE-TRIED.md`, `quests/README.md`, `towns/<Town>/NOTES.md`. Link rather than restate.
- **Other skills**: cross-reference instead of copying. When two skills cover a shallow-vs-deep split of the same topic, point between them rather than duplicating the overlap.

## Process

1. Read the relevant source files.
2. Check `CLAUDE.md` and the docs above for existing coverage of the topic, including whether the finding is one instance of a general principle another skill already documents (see "Converging pull").
3. Skim a few existing skills in `.claude/skills/` (`citycli`, `make-quest`, `grow-town`) to match style and depth.
4. Draft only the non-obvious distillation.
5. **Show the draft to the user and wait for approval** before writing anything (see below).

## Approval Before Edits

**Do not create, modify, or delete skill files until the user approves the proposed change.** An agent working from a brief shows the draft to the agent that briefed it, which asks the user.

This applies to everything under `.claude/skills/`: new `SKILL.md` files, edits to existing skills, sibling files, and removals.

Before touching disk:

1. State which skill(s) would change and why.
2. Show the **full proposed text** for a new skill, or a clear **before/after** for updates, including anything you intend to delete.
3. Stop and wait for explicit approval. If the user revises the draft, show the updated proposal again before writing.

**Exception:** the user asked for a specific change in the same message. That is approved only for what they described.

**Corrections need no approval.** Fixing text that is wrong, or that a code change made untrue (a moved file, a renamed symbol, a behavior that no longer holds), is applied directly and mentioned afterwards. Only net-new additions wait for approval.

**`CLAUDE.md` wins.** Where it or a skill says to record something in the same change (a learning in `MAP-LEARNINGS.md`, a process improvement in `grow-town`), write it directly and name it in the report.

## File Structure

Minimum skill is a single `SKILL.md` with YAML frontmatter:

```markdown
---
name: my-skill
description: "<Topic and one-line hook>. Triggers: <distinctive identifiers, file paths, or scenarios>."
---

# My Skill

Body.
```

- Folder name must match `name` (kebab-case, e.g. `make-quest`, `grow-town`). No `anthropic`/`claude` in the name.
- Detail files sit next to `SKILL.md` (as `notes.md` and `scenarios.md` do in `designer/`); link one level deep from `SKILL.md`. Add one only when a second file helps navigation, not to hit or avoid a length.
- **Structure:** `##` sections. Tables for file maps. Prose for relationships and gotchas. Length is whatever the topic warrants: ten lines of accurate signposts is a complete skill.

## Writing the Description

The description is loaded into every session's skill listing, so it costs context in every session. Its **only job** is to tell a future agent *when this skill is relevant*.

- **One sentence.** Under about 250 characters when possible.
- **Drop boilerplate.** No "Reference guide for…", no "Load this when working on…".
- **Lead with the topic, then triggers.** Format: `<Topic and hook>. Triggers: <3–8 distinctive identifiers, file paths, or scenarios>.`
- **Pick distinctive triggers.** Class names, file paths, commands, not generic words ("system", "behavior").
- **One line.** No multi-line YAML (`description: >`).
- **Double-quote a description that contains `: `, and keep `SKILL.md` LF.** A CRLF file with an unquoted `: ` in the description loads with the description dropped, and the skill lists by its title only. This repo's `.gitattributes` forces LF for every text file.

❌ "Reference guide for quests. Load this when working on quest behavior, dialog, or story scenes."

✅ "Writing and checking quests and story scenes. Triggers: quests/, opening.csv, citycli talk, new quest, dialog, story scene, failure condition."

## Body Guidance

- Open with one paragraph framing the skill and where it sits in the codebase.
- Cross-link sibling skills by name in the first paragraph.
- Use real file paths and symbols from this repo. Skills age badly when they describe imaginary code.
- Include a gotchas section. The most valuable content is what you only learn by getting it wrong once.

## Include

- Architecture: how major pieces fit together and why.
- Gotchas: surprising behavior, ordering dependencies, naming mismatches, "looks like X but actually Y."
- Key file map: one-line table of file → purpose.
- Pointers: key source files and related skills.
- Specific identifiers only when the name itself is misleading or the behavior is surprising.

## Exclude / When *Not* to Write a Skill

- Already in this project's docs or `CLAUDE.md`.
- Anything already in source. Link instead of restating class outlines.
- Code examples, unless the snippet captures an irreplaceable pattern spanning 2+ classes in a non-obvious sequence.
- **In-flight migration or refactor state**: what's done now, what blocks what, what's left. It turns false the moment the work lands. Skills hold timeless structure; progress belongs in an issue.
- **War stories.** No "Issue #N: X happened" framing, no dates, no names, even for a landmine that never expires. State the rule in present tense. The test: could this sentence be true independent of which issue surfaced it? If so, cut the reference.
- Anything derivable from a quick grep or general programming knowledge.
- **One-off rules.** A rule for a situation that may never come up again (a single asset regeneration, one migration step) stays in the commit or issue. A skill holds only problems that recur.

Push back and suggest `CLAUDE.md`, an issue or a code comment if the request fails this test.
