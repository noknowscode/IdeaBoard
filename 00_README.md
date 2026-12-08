# Idea Board for Uno Platform

Implementation package for rebuilding the Idea Board prototype as a production-minded Uno Platform desktop application.

The app is a calm visual workspace for capturing unfinished ideas, preserving their context, branching them into alternate directions, and resuming work without reconstructing prior decisions. It deliberately occupies the space between a notes app and formal project management.

## Package contents

| File | Purpose |
|---|---|
| `01_IMPLEMENTATION_PLAN.md` | Recommended build sequence, milestones, scope boundaries, risks, and definition of done. |
| `02_ARCHITECTURE_BRIEF.md` | Uno Platform solution structure, domain model, persistence, state management, services, performance, accessibility, and deployment. |
| `03_DESIGN_BRIEF.md` | Visual direction, design tokens, layouts, components, responsive behavior, themes, and motion language. |
| `04_INTERACTION_BRIEF.md` | Detailed pointer, keyboard, focus, drag-and-drop, map, timeline, capture, branching, editing, and recovery behavior. |
| `05_STATE_AND_TRANSITION_MATRIX.md` | Canonical lifecycle states, derived states, permitted transitions, UI state machines, validation rules, and event-generation rules. |
| `06_ACCEPTANCE_AND_TEST_PLAN.md` | Feature acceptance criteria, automated test strategy, accessibility checks, performance datasets, and release blockers. |
| `07_COMPONENT_INVENTORY.md` | XAML component responsibilities, public properties, commands, visual states, template parts, and ownership boundaries. |
| `reference-prototype/` | The current HTML prototype used as an interaction and visual reference. It is not the implementation specification when the prototype conflicts with these briefs. |
| `reference-images/` | Static Stage Board, single-project Map, and single-project Timeline screenshots for implementation comparison. |

## Visual references

- [Stage Board](reference-images/stage-board.png)
- [Project-filtered Idea Map](reference-images/project-map.png)
- [Project-filtered Timeline](reference-images/project-timeline.png)
- [Interactive HTML prototype](reference-prototype/index.html)

Use the images to compare composition and visual tone. Use the briefs as the source of truth for full states, keyboard behavior, errors, recovery, accessibility, and architecture.

## Recommended reading order

1. Read this file and `01_IMPLEMENTATION_PLAN.md` to understand the product boundary.
2. Lock the decisions in `02_ARCHITECTURE_BRIEF.md` before building feature UI.
3. Implement shared resources and primitives from `03_DESIGN_BRIEF.md` and `07_COMPONENT_INVENTORY.md`.
4. Build behavior against `04_INTERACTION_BRIEF.md` and `05_STATE_AND_TRANSITION_MATRIX.md`.
5. Validate each milestone against `06_ACCEPTANCE_AND_TEST_PLAN.md`.

## Locked product decisions

These decisions should remain stable through the first production release unless usability testing demonstrates a clear problem.

- **The Stage Board is the primary collective view.** It shows every idea according to its current lifecycle stage.
- **Idea Map and Timeline are collective views with a project selector.** They can show all projects or isolate one root project and its complete branch family.
- **A project is a lineage, not a manually maintained container.** The root idea and every descendant branch form one project family.
- **The focused workspace is the continuity surface.** It must answer what the idea is, what happened, why the last decision was made, where work stopped, and what should happen next.
- **History records meaningful changes, not every field mutation.** Autosave and keystrokes never create history noise.
- **Branching is non-destructive.** The source remains intact and the new direction gets its own identity, state, notes, references, and history.
- **Combining branches preserves both lineages.** A combine relationship does not silently delete or rewrite either source.
- **Dormancy is primarily derived from inactivity.** It is not a competing lifecycle stage.
- **Local-first is the default.** The first release must be fully useful without an account or network connection.
- **The desktop app should feel like a thinking environment.** Avoid corporate dashboard patterns, gamification, productivity scoring, and dense status chrome.

## Technology baseline

The recommended baseline is:

- Uno Platform 6.6 or later
- .NET 10
- Skia Desktop using the unified `net10.0-desktop` target
- XAML UI
- MVUX for feature state and immutable data flow
- Uno.Extensions hosting, dependency injection, navigation, storage, and serialization
- SQLite for authoritative local persistence
- Material and Uno Toolkit as behavior/accessibility foundations, with a custom Idea Board visual system layered through resources and templates

Pin exact SDK and package versions centrally and upgrade intentionally. Do not use floating versions in production.

## Domain vocabulary

| Term | Meaning |
|---|---|
| **Idea** | A single independently editable concept or direction. |
| **Root idea** | An idea with no branch parent. It establishes a project family. |
| **Project** | A root idea plus every descendant branch. It is derived from lineage. |
| **Branch** | A new idea created from another idea to explore a distinct direction. |
| **Combine** | A relationship indicating that insight or work from one branch was brought into another. |
| **Lifecycle stage** | Captured, Exploring, Shaping, Prototyping, Building, Paused, or Completed. |
| **Direction state** | Candidate, Active, or Rejected. It describes a branch's standing within its project. |
| **Attention state** | Active, Paused, Dormant, or Completed. It is mostly derived for filtering and visual treatment. |
| **Meaningful event** | A persisted event that helps reconstruct the idea's evolution. |
| **Resume context** | The latest work summary, rationale, and explicit next step needed to continue. |
| **Reference** | A link, file, image, note, prototype, or external resource attached to an idea. |

## Source references

Current technical assumptions should be checked against the official Uno Platform documentation before implementation:

- Uno Platform 6.6 migration: <https://platform.uno/docs/articles/migrating-to-uno-6-6.html>
- Supported .NET versions: <https://platform.uno/docs/articles/get-started-dotnet-new.html>
- Skia Desktop: <https://platform.uno/docs/articles/features/using-skia-desktop.html>
- Uno.Sdk features: <https://platform.uno/docs/articles/features/uno-sdk.html>
- MVUX: <https://platform.uno/docs/articles/external/uno.extensions/doc/Learn/Mvux/Overview.html>
- Dependency injection: <https://platform.uno/docs/articles/external/uno.extensions/doc/Learn/DependencyInjection/Overview.html>
- Pointer, keyboard, and drag-and-drop input: <https://platform.uno/docs/articles/features/user-inputs.html>
- Animation: <https://platform.uno/docs/articles/features/animations.html>
- Application data: <https://platform.uno/docs/articles/features/application-data.html>
- File management: <https://platform.uno/docs/articles/features/file-management.html>
- File and folder pickers: <https://platform.uno/docs/articles/features/file-and-folder-pickers.html>
- SQLite sample: <https://platform.uno/docs/articles/external/uno.extensions/doc/Learn/Tutorials/SQLite/Overview.html>
- `SKCanvasElement`: <https://platform.uno/docs/articles/features/using-SKCanvasElement.html>
- Accessibility: <https://platform.uno/docs/articles/features/accessibility.html>
- Themes and high contrast: <https://platform.uno/docs/articles/features/themes.html>
- Performance guidance: <https://platform.uno/docs/articles/features/performance.html>
- Desktop publishing: <https://platform.uno/docs/articles/features/using-skia-desktop-publishing.html>

## Decision log convention

When the team changes an architectural or product decision, record it in an Architecture Decision Record under `docs/adr/` with:

- Context
- Decision
- Alternatives considered
- Consequences
- Migration impact
- Date and owner

Do not allow important behavior to live only in pull-request discussion or implementation comments.
