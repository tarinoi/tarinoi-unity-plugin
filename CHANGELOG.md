# Changelog

All notable changes to this package are documented here.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [0.3.0] - 2026-12-14

For Tarinoi 0.9.15. Data format stays `2.0.0`.

### Added
- **Pass/fail output selectors.** An output selector that returns `true`
  follows the pin named `pass` (or `true`), and `false` follows `fail` (or
  `false`). A selector can also be a condition, built as an input pin's is. A
  string still names its pin exactly. A result with no wired pin to follow is
  an error that ends the dialogue.
- **Values in lines.** `{{ … }}` in a line's text is filled in when the line
  is shown: variables, list options, entities and entity fields, calls to pure
  functions, operators, and `||` / `??` fallbacks. `DialogueLine.Line` and
  `DialogueChoice.Line` are the rendered text; `LineRaw` is the text as
  written. A value with a syntax error is shown as written; one that resolves
  to nothing renders empty; each problem is logged once.
- **Operators** in conditions, function arguments and line values: `+ - * / %`,
  `< <= > >=`, `== !=`, `&& || ??`, unary `!` and `-`, with Tarinoi's rules:
  numbers are floating point, nothing converts between types, division by zero
  is an error.
- **Entity fields**: `Ent.template.group.entity.payload.data.rank` and the
  like, in conditions, arguments and lines. A function receives the field's
  value. Dictionary entries are named by key; list-reference fields read as the
  option's value.
- **Nested calls** as arguments, and `Card.<document id>` for card arguments.
- **Visit counts**: `TarinoiRuntime.VisitCounts` (card id → count) counts each
  card the flow leaves; save it with the game and restore it on load.
  `GetVisitCount` and `ContextCardId` read it, through `IVisitCounts`.
- **Core functions 0.2.0**: `SetFlagTo`, `Min`, `Max`, `Clamp`, `Abs`,
  `Round`, `RoundToPlaces`, `Floor`, `Ceiling`, `Truncate`, `Random`,
  `RandomInteger`, `Chance`, `NumberToString`, `StringToNumber`, `CardVisited`
  and `CardVisitCount`. An existing `TarinoiCoreFunctions.cs` is yours and is
  not overwritten: validation reports it as out of date; delete it and
  regenerate to get the new set, or merge by hand.
- The user guide for this version ships with the package, in `Documentation~/`.
- Tested on Unity 6.7 LTS (6000.7).

### Changed
- **Conditions fail closed.** A condition that doesn't parse, fails to
  evaluate, or isn't true or false is now false (and logged once). 0.2.0
  treated a condition it couldn't parse as passing.
- `Card.CurrentContextCard` is the card whose condition, call or line is being
  evaluated. It used to be the card whose connections were being followed, so a
  candidate's input condition saw the card before it.
- Only a card data value that is, as a whole, one `Fn.*` call runs as a side
  effect. A line that merely contains `Fn.` is text.
- A reference that doesn't resolve (a missing list option, an unbound
  collection) now skips the call it is an argument of, instead of passing null,
  and is logged as an error rather than a warning.
- Number literals reach functions as `double`, never `long`.
- `Ent.*` references take Tarinoi's four segments, `Ent.template.group.entity`;
  the game's bound entity collection is looked up by the group.
- `Dispatcher.EvalCall` returns null, not `""`, when there is nothing to call.
- `CredentialWindow.Show()` is now `CredentialWindow.Open()`; the old name hid
  `EditorWindow.Show`.

### Fixed
- An output selector returning a bool matched no pin: it read as `"True"`.

## [0.2.0] - 2026-09-28

### Added
- **Core functions.** Regenerate Bindings now scaffolds `TarinoiCoreFunctions.cs` —
  the reference implementation of Tarinoi's built-in `Fn.tarinoi.*` set (flags,
  counters, text, comparisons) with the same semantics as in-app playback — into
  the implementations folder (`codegenImplPath`, default `Assets/Tarinoi`). It is
  written once and never overwritten: the file is yours to adapt to your own
  variable storage. Check Bindings reports a scaffold that is out of date or
  missing a function.
- Generated variables classes carry a `Collection` constant naming the
  collection they are bound under.
- `GeneratedBindings.BindDefaults` binds the generated variables classes and the
  scaffolded core functions for any collection left unbound; `TarinoiQuickstart`
  calls it after `SetupBindings`, so synced content that only uses core
  functions plays with no code.

### Changed
- Supported data format is now `2.0.0`. Function-declaration arguments moved from
  `sub_type`/`allow_literal` to a `value_selectors` list; the package never read
  those fields, so this only lifts the version gate that refused to sync `2.0.0`
  documents.

### Fixed
- The quickstart showed a blank screen when a dialogue started. It cleared the
  transcript on the first line's arrival, after the strip had already appended
  that line; the transcript is now cleared when returning to the entry-point
  picker instead. The view switching lives in `QuickstartViews`, which the
  play-mode tests drive.
- The entry-point list no longer offers a blank entry: the query matched the
  `start` card *template* (which carries `base_ref` too) alongside the start
  cards. Only `card` documents are listed now.
- Several non-player lines passing their gates at once were presented as a
  numbered menu. A non-player set is not a menu: the author picks the line by
  condition, so only the first passing line (by geo.y) is shown, as in-app
  playback does. A set with any player line in it is still a choice set;
  non-player lines mixed into one are dropped with a warning rather than
  offered.
- Jump cards are followed again. A jump's destination is its `data.target`
  card-link — the target card's bare document id, possibly on another board —
  not the `target_collection_id` / `target_card_id` pair the runtime expected
  (a documentation error the app corrected on 2026-08-27). Reaching a jump used
  to stop the dialogue with "does not say where to jump to".
  `IDocumentStore` gains `LocateCardAsync(cardId)`, with a default that finds
  nothing so existing custom stores still compile; implement it for jumps.
- Generated function stubs now carry their `Effect:` remark. Codegen read the
  payload's `effect` key, which does not exist; the field is `function_effect`.

## [0.1.0] - 2026-08-21

### Added
- Initial package scaffolding: UPM manifest, assembly definitions, and test harness.
- `TarinoiLog` — log-level-gated logging.
- `DataVersion` — semantic version compatibility gate for synced documents.
- `TarinoiDb` — local SQLite store: connection lifecycle, schema creation and
  versioned migration, metadata, transactions, and query helpers that log rather
  than throw.
- `LayerFilter` — the two-layer (committed/uncommitted) document merge, as both a
  SQL fragment and an in-memory merge that are held to the same semantics by test.
- `IDocumentStore` and `SqliteDocumentStore` — content reads for the runtime, with
  an overridable seam for custom or off-thread backends.
- `TarinoiSettings` — project configuration, loaded from `Resources` at runtime.
- `ApiImporter` — incremental sync from the Tarinoi documents API: NDJSON pages,
  cursor pagination that resumes after an interruption, layer-aware upserts, and
  failures reported as messages you can act on.
- `NdjsonReader` — streaming newline-delimited JSON parsing.
- `Credentials` — API token storage outside the project directory, so a token
  cannot be committed or shipped in a build.
- `SnapshotSeeder` — offline mode: copies a snapshot bundled in `StreamingAssets`
  into a writable location before opening it.

- `ExpressionParser` — parses authored conditions and function calls into a typed
  syntax tree. Malformed expressions are reported once and degrade gracefully
  rather than throwing.
- `BindingRegistry`, `ITarinoiFunctions`, `ITarinoiVariables`, `ITarinoiEntities` —
  registration of the game code behind `Fn.*`, `Var.*` and `Ent.*`. Plain classes
  can be bound directly and are adapted reflectively.
- `VarRef` — a located-but-unread variable reference, so functions can write back.
- `Dispatcher` — evaluates expressions against the bindings, with short-circuiting
  boolean logic and a parse cache.
- `TarinoiRuntime` — dialogue playback: walks the authored card graph and raises
  events for the lines and choices to show. Typed `DialogueLine`, `DialogueChoice`
  and `StartCard` results.
- `IHistoryStore` and `InMemoryHistoryStore` — optional seen-card tracking, which
  drives the `Visited` flag on choices and the `shown_once` card flag.
- `shown_once` card flag — a card an author marks show-once stops being a valid
  continuation once the player has seen it: dropped from a choice set, or, when it
  is the only way forward, ending the dialogue as an ordinary dead end.
- Running out of continuations because every remaining candidate was a spent
  `shown_once` card is reported like any other dead end: the dialogue ends and an
  error names the card and the cause.
- Optional re-syncing on a timer while playing, so authored changes appear without
  restarting play mode.
- **Project Settings → Tarinoi** for connection, codegen and behaviour settings,
  creating the settings asset on demand.
- **Tools → Tarinoi** menu: Sync, Regenerate Bindings, Check Bindings, Set API
  token…, Snapshot for Export, and Clear Local Content.
- Binding codegen — generates typed C# classes from your synced content, with
  dispatch emitted as a `switch` so it survives IL2CPP code stripping.
- `TarinoiCli` — `-executeMethod` entry points for syncing, generating and exporting
  a snapshot from a build script.
- A ready-to-play interface: an entry-point picker and a scrolling dialogue view,
  built at runtime so a scene needs no setup. **Tools → Tarinoi → Create Quickstart
  Scene** assembles one.
- `DialogueTrigger`, and collider-based `DialogueTriggerVolume` / `…Volume2D`, for
  starting dialogue from the world.
- Quickstart sample showing where a game registers its own bindings.

### Fixed
- A bare `Var.collection.flag` used as a condition now reads the variable. In the
  Godot plugin the unresolved reference is itself truthy, so such conditions are
  always true regardless of the variable's value.
- Syncing no longer deadlocks when a caller waits on it from Unity's main thread.
  Async work inside the package now uses `ConfigureAwait(false)` so continuations
  never need the main thread to resume.
