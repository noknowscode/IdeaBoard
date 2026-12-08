# Visual Design Brief

## 1. Design intent

Idea Board should feel like a quiet worktable for unfinished thinking: warm, spacious, tactile enough to feel considered, and restrained enough to disappear while the user works.

The interface must not resemble:

- A corporate project-management dashboard
- A dense analytics product
- A generic Kanban board
- A chaotic infinite canvas
- A gamified productivity tracker
- A developer tool imitating Git

It should communicate lifecycle and lineage through position, hierarchy, line treatment, motion, and language rather than heavy chrome.

## 2. Experience qualities

### Calm

- Generous negative space
- Quiet surfaces and low-contrast dividers
- Limited simultaneous emphasis
- No decorative gradients, glows, particles, or ornamental dashboards

### Continuous

- Latest work, last decision, and next step remain visually connected.
- Transitions preserve object identity: a card moves; it does not disappear and reappear as an unrelated object.
- Branches visibly grow from a source.

### Flexible

- Empty fields feel invitational, not invalid.
- Incomplete ideas are represented confidently without fake precision.
- Stage is structure, not a checklist.

### Legible

- Every view has one dominant purpose.
- Selection, focus, hover, drag, and save state are distinct.
- Color supports meaning but never carries it alone.

## 3. Visual concept: The Working Archive

The design combines two metaphors without literally illustrating either:

- **Worktable:** cards, notes, references, and active branches are near at hand.
- **Archive:** history, lineage, and dormant directions remain recoverable.

The result should feel contemporary and production-ready, not scrapbook-like. Use precise alignment, consistent typography, and subtle material separation.

## 4. Color system

### 4.1 Light-theme foundation

| Token | Reference value | Use |
|---|---:|---|
| `Canvas` | `#F5F3EE` | Main application background |
| `CanvasRaised` | `#F8F6F1` | Top bar, quiet secondary surfaces |
| `Surface` | `#FFFDF9` | Cards, dialogs, focus sections |
| `SurfaceSubtle` | `#ECE9E1` | Lane wells, empty states, selected project context |
| `Ink` | `#171815` | Primary text and strong icons |
| `InkSecondary` | `#676961` | Supporting text |
| `InkMuted` | `#77786F` | Metadata and inactive labels |
| `Border` | `#D8D4CA` | Standard boundaries |
| `BorderStrong` | `#BEB9AE` | Focused/selected boundaries |
| `Scrim` | black at 28–36% | Modal/focus overlay |

### 4.2 Accent families

Accents should identify projects or idea families, not lifecycle success/failure.

| Family | Reference | Character |
|---|---:|---|
| Blue | `#496F86` | Clear, analytical |
| Rust | `#A75E45` | Experimental, warm |
| Sage | `#6F8068` | Calm, organic |
| Sun | `#BD9344` | Exploratory, energetic |

Generate accessible tonal variants for tinted fills, borders, hover, and dark theme. Do not use raw accent values as body-text colors without contrast validation.

### 4.3 Semantic colors

Semantic status must combine color, label, and shape/line treatment.

- **Success / Saved / Completed:** theme semantic success resource
- **Warning / Dormant / Missing reference:** theme semantic warning resource
- **Error / Save failure:** theme semantic error resource
- **Information / Active selection:** application accent or theme info resource

Avoid equating `Rejected` with destructive error. Rejected branches are historical directions, shown through muted tone and a struck/closed path marker rather than an alarming red surface.

### 4.4 Dark theme

Dark theme should preserve the warm-neutral character:

- Near-black warm canvas, not pure black
- Slightly lighter cards and focus surfaces
- Borders visible without glowing
- Accents reduced in saturation and adjusted for contrast
- Shadows replaced primarily by border and tonal separation

Do not mechanically invert the light palette. Define semantic dark-theme resources.

### 4.5 High contrast

- Use system high-contrast brushes.
- Retain borders around cards, lanes, nodes, and controls.
- Replace dashed/solid distinctions with additional labels or glyphs where necessary.
- Never suppress focus visuals.
- Test every custom template in at least one dark and one light high-contrast scheme.

## 5. Typography

Use the platform/system UI typeface by default for native rendering and accessibility. A brand typeface may be introduced only if it performs well across Windows, macOS, and Linux and does not require shipping fonts without appropriate rights.

### Type roles

| Role | Suggested size | Weight | Use |
|---|---:|---:|---|
| Display | 30–34 | Semibold | Large focus title only |
| Page title | 22–26 | Semibold | Board/Map/Timeline heading |
| Section title | 16–18 | Semibold | Focus sections and dialogs |
| Card title | 14–16 | Semibold | Idea card/node title |
| Body | 14–16 | Regular | Summaries and continuity text |
| Label | 12–13 | Medium | Field names and controls |
| Metadata | 11–12 | Regular/Medium | Dates, counts, branch path |

Guidelines:

- Use sentence case.
- Keep labels plain and concrete.
- Avoid all caps except very short eyebrow labels, and add letter spacing carefully.
- Titles may wrap to two lines on cards and more freely in Focus.
- Do not truncate critical next-step text without a way to reveal it.
- Respect OS text scaling; avoid hardcoded card heights that clip text.

## 6. Spacing, shape, and elevation

### Spacing scale

Use a 4-pixel base:

```text
4, 8, 12, 16, 20, 24, 32, 40, 48, 64
```

Common applications:

- 4: icon-to-label micro-gap
- 8: metadata gap, compact control padding
- 12: card internal gap
- 16: standard component padding
- 20–24: section padding
- 32: major section separation
- 40–64: page breathing room

### Corner radii

| Token | Value | Use |
|---|---:|---|
| `RadiusSmall` | 6 | Chips, compact controls |
| `RadiusMedium` | 10 | Inputs, buttons, small cards |
| `RadiusLarge` | 14 | Idea cards, map nodes, panels |
| `RadiusXLarge` | 20 | Dialogs and full focus surface |

Avoid pill shapes for ordinary buttons. Reserve pills for small state chips and segmented controls.

### Elevation

- Default surfaces rely on border and tonal contrast.
- Hovered card may gain a very subtle shadow.
- Dragged card gets the strongest elevation in the system.
- Focus workspace and modal dialogs use scrim plus a restrained shadow.
- Never stack multiple heavy shadows.

## 7. Application frame

### Top bar

Left to right:

1. Product mark/name
2. Board / Map / Timeline view switcher
3. Contextual project selector for Map and Timeline
4. Flexible spacer
5. Attention filters or filter button
6. Search/command button
7. New Idea primary action

Behavior:

- The bar remains visually quiet and stable between views.
- Controls that do not apply to the current view hide without shifting core navigation unexpectedly.
- The project selector shows `All projects` or a root title and branch count.
- New Idea remains the clearest action but should not dominate the whole screen.

### Content frame

- Use 24–32 px outer padding at standard sizes.
- Preserve a consistent top alignment across views.
- Avoid nesting large cards around entire views.
- View-specific help is short and sits near the relevant control.

## 8. Responsive desktop layouts

The first release is desktop-focused.

| Width | Layout |
|---|---|
| `≥ 1360` | Wide: full top bar, multiple board lanes visible, Focus as 520–620 px right overlay |
| `1080–1359` | Standard: compact top controls, Focus around 46% width |
| `960–1079` | Compact desktop: project/filter controls may collapse into flyouts; Focus may use 56–64% width |
| `< 960` | Constrained: remain functional where possible, use full-surface Focus, simplify map controls, and show a non-blocking resize recommendation |

Recommended supported minimum window is approximately `960 × 640`. The app should not crash or make data inaccessible below that, but visual fidelity is optimized above the minimum.

### Board adaptation

- Wide: horizontal lanes with 260–300 px lane width.
- Standard: 240–280 px lanes.
- Compact: horizontally scrollable stage rail with clear scroll affordance and sticky lane headings.
- Do not collapse lifecycle stages into a dropdown-only list; spatial orientation is core to the product.

### Focus adaptation

- Wide/standard: right-side overlay with underlying context still visible.
- Compact/constrained: full-surface workspace with Back action and preserved board position.

### Map adaptation

- Keep node labels readable rather than shrinking the whole graph excessively.
- Use Fit, Zoom, and focus-on-selection controls.
- In constrained mode, provide lineage list access beside the visual map.

## 9. Stage Board

### Lane anatomy

- Stage title
- Quiet count
- Optional one-line stage meaning on empty/first use
- Card stack
- Drop target feedback

Lane styling:

- Background barely separated from canvas
- Header remains visible while lane content scrolls
- No heavy colored column headers
- Stage distinction comes primarily from position and label
- Paused and Completed may use subtle texture/tone changes, not bright semantic blocks

### Card anatomy

1. Project accent marker or small family token
2. Idea title
3. Summary, maximum two or three lines
4. Continuity cue: next step or last activity
5. Stage/attention metadata as needed
6. Updated time
7. Optional branch count/lineage glyph

Default card hierarchy:

- Title is strongest.
- “Next” is more useful than a task count.
- Metadata remains quiet.
- Avoid checklists, avatars, progress bars, due dates, and badges unless future product scope explicitly requires them.

### Card visual states

| State | Treatment |
|---|---|
| Rest | Surface, quiet border |
| Hover | Border darkens slightly; subtle lift; actions fade in |
| Keyboard focus | 2 px visible focus ring outside card |
| Selected/open | Persistent accent edge or inset ring, distinct from focus |
| Pressed | Slight tonal darkening; no scale bounce |
| Dragging | Elevated preview at 96–100% opacity; source placeholder remains |
| Drop valid | Target lane gets accent outline and insertion indicator |
| Drop invalid | Cursor/indicator rejects; no alarming shake unless subtle and reduced-motion safe |
| Dormant | Muted metadata plus explicit `Dormant` label; title remains readable |
| Paused | `Paused` label and pause glyph; not disabled |
| Completed | Completion glyph and subdued card; remains fully inspectable |
| Rejected branch | Direction badge plus muted/closed lineage marker |

### Empty lane

- Keep lane width and header.
- Use one short line: “Ideas will appear here as they move into shaping.”
- During drag, empty area becomes a clear drop target.
- Do not use large illustrations.

## 10. Focus workspace

### Visual hierarchy

1. Title and lifecycle context
2. Resume panel
3. Current description/outcome
4. History, lineage, and references

### Header

- Back/close control
- Project breadcrumb: root › branch › current
- Editable title
- Stage selector
- Direction state where applicable
- Overflow menu

### Resume panel

A visually connected three-part surface:

- **Last worked on**
- **Last decision**
- **Next step**

Use alignment and subtle connective rules to imply continuity. The Next Step receives slightly stronger emphasis, but all three remain editable.

Empty copy should invite specificity:

- “What were you working through?”
- “Why did you choose this direction?”
- “What is the smallest useful next move?”

### Section navigation

Recommended sections:

- Overview
- History
- Lineage
- References

Use a quiet segmented control or horizontal tabs. Avoid nesting a full Map and Timeline as duplicate application views; instead provide project links and compact context inside Lineage/History.

### Save status

- Place near header metadata, not as a large banner.
- `Saving…` uses a subtle progress glyph.
- `Saved` appears briefly and fades to neutral timestamp.
- `Save failed` becomes persistent, accessible, and actionable with Retry and Recover Draft.

## 11. Quick Capture

### Form

- One dominant title/input field, focused immediately
- Optional note/seed context
- Optional project/branch relationship hidden under “More”
- Capture action
- Clear statement: “Starts in Captured. Shape it later.”

### Visual behavior

- Dialog is compact and centered on standard layouts.
- On constrained layouts it can become a bottom or full-surface sheet.
- No multi-step wizard.
- Pressing Enter captures from the title field; Shift+Enter can add a newline only in the note field.
- Successful capture visually originates from the dialog and resolves to the new card or Focus workspace.

## 12. Project selector and filters

### Project selector

- Label: `Project`
- First option: `All projects`
- Root ideas listed with quiet branch count
- Search inside selector when project count is high
- Current selection persists between Map and Timeline
- Selection does not affect the Board unless a separate board project filter is explicitly added later

### Attention filters

Use a compact multi-select control for:

- Active
- Paused
- Dormant
- Completed

Visual rules:

- Filters are inclusive.
- `All` is a clear reset, not a fifth persisted state.
- A filter summary is visible when controls collapse.
- Empty filtered results explain which filters are active and offer Reset.

## 13. Idea Map

### Composition

- View title and one-line explanation
- Shared Project selector
- Fit, zoom out, zoom level, zoom in
- Optional legend
- Graph surface
- Equivalent lineage list access

### Node design

- Compact idea title
- Stage label
- Direction marker when branch
- Active branch gets a clear edge/accent marker
- Selected node uses a persistent selection ring
- Keyboard focus remains distinct

Node sizes should be bounded but allow title wrapping. Avoid showing full summaries on every node.

### Edge design

| Relationship | Line treatment |
|---|---|
| Branch to Active direction | Solid, medium emphasis |
| Branch to Candidate | Solid or lightly dashed, lower emphasis with label/glyph |
| Branch to Rejected | Dashed/faded with closed marker and `Rejected` node label |
| Combined into | Curved cross-link, visually different stroke, combine glyph or label |
| Related | Dotted, lowest emphasis; omit by default if noisy |

Every relationship treatment requires a text equivalent in the lineage list and accessible description.

### All-project map

- Separate root families into calm horizontal/vertical clusters.
- Do not draw relationships between unrelated roots.
- Allow clicking a root family to isolate it.
- At high project counts, prefer a root overview over rendering every descendant simultaneously.

### Single-project map

- Root anchors the left/top.
- Full descendant family is included regardless of branch state.
- Active direction is visually easiest to follow.
- Rejected and paused directions remain visible but recede.
- Combine links may cross sibling paths.

### Empty and error states

- No projects: “Capture an idea to begin a project lineage.”
- Root with no branches: show the root centered plus a subtle Branch action.
- Layout failure: preserve a list view and show Retry; never display a blank unexplained canvas.

## 14. Timeline

### Composition

- View title and contextual description
- Shared Project selector
- Event-type filters
- Sort direction toggle if needed
- Chronological stream

### Event anatomy

- Date/time
- Relationship line and marker
- Idea title and branch path
- Event title
- Concise rationale/detail
- Stage/direction chip where useful
- Reference thumbnail/icon only when it adds meaning

### Date grouping

- Use Today/Yesterday only with absolute date available in accessible text or details.
- Show month/year separators for older history.
- Preserve exact ordering by timestamp and stable tie-breaker.

### Event treatments

- Capture: seed marker
- Stage change: directional marker and old → new labels
- Branch: fork marker with source and branch names
- Decision: diamond or decision glyph
- Progress: simple dot
- Pause/resume: pause/play glyph
- Combine: converging paths glyph
- Completed: closed/confirmed marker

Keep marker shapes simple and consistent. Do not turn the timeline into an illustrated activity feed.

## 15. Branch composer

### Content

- “Branch from [source title]”
- New direction title
- Optional hypothesis/intent
- Inheritance options:
  - Copy summary
  - Copy references
  - Copy intended outcome
  - Start with source next step
- Direction state: Candidate or Active
- Branch action

Defaults should minimize effort: title required, everything else optional. Show a small lineage preview rather than technical source/target IDs.

### Successful transition

- Source remains visible.
- A connecting line grows toward the new branch.
- The new node/card appears.
- Focus moves to the new branch title or its workspace according to invocation.
- Screen reader announcement describes the relationship.

## 16. Combine dialog

### Content

- Source branch
- Destination idea
- What is being combined: concise rationale/decision text
- Optional references to copy as links
- Confirmation explaining that both branches remain

The primary label should be `Combine into [destination]`, not Merge, to avoid implying destructive source rewriting.

### Visualization

After commit, animate a subtle cross-link toward the destination and show a brief undo toast. Do not collapse or remove the source branch.

## 17. References

Reference card anatomy:

- Type icon/thumbnail
- Display name
- URL/path host or file metadata
- Availability state
- Added date
- Open, Reveal, Relocate, Remove Link actions

States:

- Available
- Loading metadata
- Missing external file
- Unsupported preview
- Failed to open
- Managed attachment pending copy
- Managed attachment copy failed

Missing references should look recoverable, not deleted.

## 18. Search and command palette

- Centered overlay around 600–720 px wide
- Search field focused on open
- Results grouped into Ideas, Projects, and Commands
- Each idea result shows title, stage, root project, and matching excerpt
- Keyboard arrows move selection; Enter executes; Escape closes
- The result list remains sparse and scannable
- Highlight matches without harsh fluorescent color

## 19. Motion system

### Principles

- Motion explains where an object went, what was created, and what changed.
- Motion is brief and restrained.
- Spatial movement follows the user's action.
- Repeated ambient animation is avoided.
- Every animation has a reduced-motion replacement.

### Tokens

| Token | Duration | Use |
|---|---:|---|
| `MotionInstant` | 0–80 ms | Press feedback, focus-adjacent state |
| `MotionFast` | 120–160 ms | Hover, chip, small visibility changes |
| `MotionStandard` | 200–260 ms | Panel, card move, filter update |
| `MotionEmphasized` | 320–420 ms | Branch creation, view transition, map recenter |

Use eased deceleration for entering and standard acceleration for exiting. Avoid springy overshoot unless extremely subtle and proven useful.

### Required choreography

- **Board → Focus:** selected card remains the origin; Focus slides/fades from the right while card selection persists.
- **Stage move:** card follows pointer or keyboard direction, settles in target lane, and surrounding cards reflow.
- **Branch:** connection draws/grows before the new node settles.
- **Combine:** cross-link traces toward destination without removing source.
- **Project filter:** unrelated graph families fade/contract before the selected family recenters.
- **Timeline filter:** events fade/reflow without large vertical jumps when possible.
- **Undo:** operation reverses using the inverse spatial path.

### Reduced motion

- Replace movement with short crossfades or immediate state changes.
- Do not animate map pan/zoom; jump and preserve focus.
- Keep relationship line updates immediate.
- Never remove status text because motion is reduced.

## 20. Iconography

- Use a consistent outlined icon family available across targets or custom vector paths.
- Default icon size: 16–20 px; 24 px for major empty-state actions.
- Use icons with labels for unfamiliar actions.
- Use fork, combine, pause, resume, decision, link, file, history, map, and timeline glyphs consistently.
- Never use the Git branch icon alone without human language; branching should feel creative rather than technical.

## 21. XAML resource organization

```text
Styles/
  Colors.xaml
  Brushes.xaml
  Typography.xaml
  Spacing.xaml
  Motion.xaml
  Controls/
    Buttons.xaml
    Inputs.xaml
    Chips.xaml
    IdeaCard.xaml
    StageLane.xaml
    IdeaMapNode.xaml
    TimelineEvent.xaml
    FocusWorkspace.xaml
Themes/
  Light.xaml
  Dark.xaml
  HighContrast.xaml
```

Use semantic resource keys such as `IdeaBoard.Surface.Brush`, not literal color names such as `Beige100Brush` in component templates.

Prefer `ThemeResource` for brushes that vary by theme. Centralize durations and easing. Use visual states rather than event-handler styling.

## 22. Design Gallery

Create a debug-only `DesignGalleryPage` containing:

- All typography roles
- Color and semantic token swatches
- Buttons, inputs, selectors, chips
- Idea cards in every state
- Map nodes and every edge legend
- Timeline event types
- Focus resume panel states
- Quick capture and branch dialogs
- Empty, saving, failure, missing reference, and recovery states
- Light, dark, high contrast, text scaling, and reduced-motion toggles

The gallery is the fastest way to review consistency without constructing every application scenario manually.

## 23. Visual acceptance checklist

- One dominant action per surface
- No critical meaning encoded only by color
- Focus and selection are visually distinct
- Paused, Dormant, Completed, and Rejected remain readable, not disabled-looking
- Empty states preserve spatial structure
- Text does not clip at 200% scaling
- Dark theme feels designed, not inverted
- High contrast preserves boundaries and relationships
- Map remains interpretable without color
- Motion preserves object identity
- Reduced motion conveys the same result
- Card and node density remains calm at realistic data scale
- No metric or badge exists unless it supports a concrete decision
