# Tarinoi for Unity

**Version 0.2.0 – 2026-12-14**

> This copy of the Tarinoi documentation ships with version 0.3.0 of the plugin. The latest is at <https://tarinoi.app/docs/plugins/unity.html>.

**Package `com.tarinoi.unity` 0.3.0 – requires Unity 6 (6000.0) or newer**

Read [Game Engine Plugins](overview.md) first if you have not – it covers what this package does and, just as importantly, what it leaves to you.

> [!WARNING]
> **Pre-1.0**
>
> Version 0.3.0. The API will change before 1.0. Unity 6 and newer only – there is no 2022 LTS backport, and there will not be one before 1.0.

**You will need:** a Tarinoi project with some dialogue in it, and permission to create an API token for it.

---

## 1. Install the package

The package installs straight from its Git repository. It has one dependency that lives on [OpenUPM](https://openupm.com), so the registry for that goes in alongside it.

Open `Packages/manifest.json` and add both:

```json
{
  "scopedRegistries": [
    {
      "name": "package.openupm.com",
      "url": "https://package.openupm.com",
      "scopes": ["com.gilzoide"]
    }
  ],
  "dependencies": {
    "com.tarinoi.unity": "https://github.com/tarinoi/tarinoi-unity-plugin.git"
  }
}
```

Unity resolves the rest on its own: `com.gilzoide.sqlite-net` from the registry above, and `com.unity.nuget.newtonsoft-json` and `com.unity.ugui` from Unity's own registry.

> [!WARNING]
> **The scoped registry is not optional**
>
> `com.gilzoide.sqlite-net` is what supplies SQLite and its native libraries for every platform. Installing from a Git URL does not change how its dependencies are resolved – without that registry entry Unity cannot find it, and the install fails.

<details><summary>Installing through the Package Manager window instead</summary>

Add the scoped registry under **Edit → Project Settings → Package Manager** first, then use **Window → Package Manager → + → Install package from git URL**:

```
https://github.com/tarinoi/tarinoi-unity-plugin.git
```

</details>

<details><summary>Pinning to a specific version</summary>

A bare Git URL tracks the repository's default branch, so a later **Update** can pull changes you have not reviewed. Append a tag (or a commit hash) to pin it:

```json
"com.tarinoi.unity": "https://github.com/tarinoi/tarinoi-unity-plugin.git#v0.3.0"
```

This is worth doing while the package is pre-1.0 and the API is still moving.

</details>

## 2. Point Unity at your Tarinoi project

Open **Project Settings → Tarinoi**. The settings asset is created on demand the first time you open the page.

1. **API path** – paste the documents endpoint from your Tarinoi project's **Integrate** wizard. It ends in `/documents`. The **Project** field underneath fills in automatically; if it stays empty, the path is wrong.
2. **API token** – click **Set…** and paste a token from the same place. A **Read** token is enough.

The token is stored outside your Unity project, so it is never committed and never ends up in a build.

## 3. Sync

**Tools → Tarinoi → Sync.**

The Console reports what arrived – for example `sync complete – 281 upserted, 737 removed, 22 collections`. Syncing again is incremental; only what changed comes down.

## 4. Generate your bindings

**Tools → Tarinoi → Regenerate Bindings.**

This writes C# into `Assets/Tarinoi/Generated` describing what your authors declared: one class per function collection, one per variable collection, and constants for list options and entities.

They are stubs. Deriving from them and overriding the methods is how your game gives those authored names meaning:

```csharp
public class MyFunctions : Tarinoi.Generated.GlobalFunctions
{
    public override bool HasKeycard(object door) =>
        Inventory.Has(ValueConvert.ToText(door));
}
```


### Core functions

The `tarinoi` collection is Tarinoi's own [core function set](https://tarinoi.app/docs/guide/core_functions.html) – flags, counters, text and comparisons – with fixed semantics that in-app playback already implements. You do not write these: when the synced project has the collection, **Regenerate Bindings** also writes a reference implementation, `TarinoiCoreFunctions.cs`, into the implementations folder (**Project Settings → Tarinoi → Implementations folder**, by default `Assets/Tarinoi`).

That file is **yours**. It is written once and never overwritten, so edit it freely – route the reads and writes through your save system, add logging, whatever the game needs, and delete it to get a fresh copy on the next regenerate. It carries a `ScaffoldVersion` constant naming the version of the set it was rendered from; **Check Bindings** warns when the package has moved on, or when a function in the synced collection is not overridden in the file.

Bind it under the collection's identifier:

```csharp
Runtime.Registry.BindFunctions("tarinoi", new TarinoiCoreFunctions());
```

`TarinoiQuickstart` does this on its own after `SetupBindings` – along with binding any generated variables class you have not bound yourself – so a project that only uses core functions plays with no bindings code at all.

Two things to keep if you rewrite it. A `Var.*` argument arrives as a `VarRef`, which is how the mutators write back; the comparators take anything (`ValueConvert.Unwrap` resolves a reference and passes a literal or a list value through). And **unset variables read as `false`, `0` and `""`**: that is what an author verified in playback, and the game must agree.

> [!TIP]
> **If your own code lives in assembly definitions**
>
> The scaffold derives from the generated `Tarinoi.Generated.TarinoiFunctions`. With **Own assembly definition** on, the generated code is in its own assembly; the folder holding the scaffold has to reference `Tarinoi.Generated` if it is covered by an asmdef of yours. Left in `Assets/Tarinoi` with no asmdef, it lands in `Assembly-CSharp`, which already sees it.

Variable classes work the same way. The generated class gives you a typed property per declared variable with the author's default; override `GetVariable` / `SetVariable` and call `base` for the rest when storage belongs to your save system:

```csharp
public class MyVariables : Tarinoi.Generated.GlobalVariables
{
    public override object GetVariable(string name) =>
        name == "pc_health" ? SaveSystem.Player.Health : base.GetVariable(name);

    public override void SetVariable(string name, object value)
    {
        if (name == "pc_health")
        {
            SaveSystem.Player.Health = (int)ValueConvert.ToDouble(value);
            return;
        }

        base.SetVariable(name, value);
    }
}
```

The name passed to the accessors is the author's declared variable name, as it appears in `Var.global.*`.

Re-run this whenever authors add or rename something. **Tools → Tarinoi → Check Bindings** reports what has drifted without writing anything.

> [!TIP]
> **Commit the generated folder, or say so in your README**
>
> Code that derives from generated bindings will not compile in a fresh clone if the generated folder is ignored. Either commit it, or document that Sync and Regenerate Bindings must be run before the first compile.

## 5. Play it

**Tools → Tarinoi → Create Quickstart Scene**, then press Play.

You get a list of every entry point in your content. Pick one and the dialogue plays – that confirms the whole chain works: sync, bindings, and playback.

To register your own bindings, import the **Quickstart** sample from the Package Manager window and use `MyQuickstart` instead; it shows where they go.

---

## Wiring it into your own game

The quickstart scene is a development tool, not a starting point for your UI. A real game does three things.

```csharp
// 1. Configure once, at startup.
await TarinoiRuntime.Instance.ConfigureAsync();

// 2. Register your bindings, before any dialogue runs.
TarinoiRuntime.Instance.Registry.BindVariables("global", myVariables);
TarinoiRuntime.Instance.Registry.BindFunctions("global", myFunctions);
TarinoiRuntime.Instance.Registry.BindFunctions("tarinoi", new TarinoiCoreFunctions());

// 3. Handle the events, and drive it from your own UI.
TarinoiRuntime.Instance.LineReady    += line => ShowLine(line.EntityLabel, line.Line);
TarinoiRuntime.Instance.ChoicesReady += ShowChoices;
TarinoiRuntime.Instance.DialogueEnded += CloseDialogueUi;

await TarinoiRuntime.Instance.StartDialogueAsync(collectionId, cardId);
```

Then `AdvanceAsync()` past a line, and `SelectChoiceAsync(index)` to take an option.

> [!WARNING]
> **Bind the machine identifier, not the label**
>
> A collection shown as *"Global State"* in Tarinoi may be `global` in expressions, and `global` is what you register. Getting this wrong fails when the dialogue runs, not when you bind.

### Event reference

`TarinoiRuntime.Instance` is a plain C# singleton, not a `MonoBehaviour`. Events are marshalled onto the main thread, so you can touch Unity objects in the handlers.

| Event | Payload | Raised when |
|---|---|---|
| `LineReady` | `DialogueLine` | A line is ready to display. Call `AdvanceAsync()` when the player moves on. |
| `ChoicesReady` | `IReadOnlyList<DialogueChoice>` | The player has options, already ordered for display. Call `SelectChoiceAsync(index)`. |
| `ChoiceMade` | `DialogueLine` | A choice was taken – useful for echoing the player's line into a log. |
| `DialogueEnded` | – | Flow reached an end. Close your UI here. |
| `DialogueError` | `string` | Traversal failed. The dialogue has ended. |
| `PinChoiceNeeded` | `IReadOnlyList<string>` | Development aid: a card needs a pin picked manually. Not a player-facing case. |
| `SyncStarted` / `SyncProgress` / `SyncCompleted` / `SyncFailed` | – / `SyncProgress` / `SyncStats` / `string` | Content sync lifecycle, for editor tooling and loading screens. |

`DialogueLine` carries `Line`, `LineRaw`, `EntityRef`, `EntityLabel`, `LineMode`, `BaseRef`, `TemplateRef`, `CardId`, `CollectionId`, and `Data`. `DialogueChoice` adds `Index` and `Visited` and drops the label fields you do not need for a button.

`Data` is a `JObject` holding the card's template-defined properties – whatever your authors declared. This is where you read a mood, a camera cue, an audio reference.

> [!WARNING]
> **Assembly definitions and `JObject`**
>
> If your asmdef has **Override References** on, add `Newtonsoft.Json.dll` to its precompiled references – authored payloads reach you as `JObject`. And if your own asmdef needs to see the generated bindings, turn on **Own assembly definition** in Project Settings → Tarinoi and regenerate: without it, generated code lands in `Assembly-CSharp`, which no asmdef can reference.

### Values in lines

Authors can put values in a line: `{{ Var.player.name }}` for a variable, `{{ Ls.global.titles.sir }}` for a list option (see [values in line text](writing_your_own.md#56-values-in-line-text)). The runtime fills them in when a line is shown, before the card's own function calls run, and when choices are offered, so a choice reads as the player saw it. `Line` is the text with its values filled in; `LineRaw` is the text as written. A value in a line never runs a function with side effects.

Mistakes in authored content never stop the dialogue. A reference that does not resolve renders as empty text, and one with a syntax error is shown as written. Each is logged once.

### Starting dialogue from the world

Three components, in `Tarinoi.Components`:

| Component | Behaviour |
|---|---|
| `DialogueTrigger` | Holds a `collectionId` and `cardId`. Fires `InteractionTriggered` when your code calls `Activate()`. |
| `DialogueTriggerVolume` | A collider-driven `DialogueTrigger`. In `OnEnter` mode it fires the moment a tagged collider enters; in `WhileInside` mode it fires nothing by itself and instead raises `OccupantEntered` / `OccupantExited` and exposes `IsOccupied`. |
| `DialogueTriggerVolume2D` | The 2D twin. |

`WhileInside` is the shape most games with world dialogue want: the player walks into range, your game shows a prompt, and *they* decide to talk.

```csharp
volume.OccupantEntered += _ => prompt.SetActive(true);
volume.OccupantExited  += _ => prompt.SetActive(false);
trigger.InteractionTriggered += (col, card) =>
    TarinoiRuntime.Instance.StartDialogueAsync(col, card);

// from your player controller, on the interact key:
if (volume.IsOccupied) volume.Activate();
```

The separation is deliberate – the trigger notices, your game decides. The prompt UI, range checks, and whether the player may talk right now are all your decisions.

### Replacing the dialogue UI

The bundled `DialogueStrip` is a scrolling debug feed built at runtime – plain, unstyled, and not intended to ship. To use your own, build your UI however you like and subscribe to the events above. `StartCardPicker` and `TarinoiQuickstart` are likewise development tools.

---

## Remembering what the player has seen

Two features need to know which cards a player has already been shown: the `Visited` flag on a choice, which lets you dim options already taken, and the **shown once** flag an author can tick on a card.

The plugin stays stateless about it. It asks for a dialogue's seen cards when the dialogue starts and hands the updated set back when it ends – persisting them is your job, keyed by the start card's ID:

```csharp
public sealed class SaveFileHistory : IHistoryStore
{
    public IEnumerable<string> GetVisited(string startCardId) =>
        MySave.LoadSeenCards(startCardId);

    public void SaveVisited(string startCardId, IEnumerable<string> visitedIds) =>
        MySave.StoreSeenCards(startCardId, visitedIds);
}

TarinoiRuntime.Instance.HistoryStore = new SaveFileHistory();
```

`InMemoryHistoryStore` is supplied for when this only needs to hold for the current play session. Leave `HistoryStore` null and nothing survives past the current dialogue.

A card joins the seen set the moment the player actually sees it: an NPC line when it is displayed, a player line when it is chosen. An option offered but not taken does not count.

### The shown once flag

When an author ticks **shown once**, a card the player has already seen stops being a valid continuation – the "ask this only once" pattern, without a flag per card in your game code.

A spent card is skipped wherever the runtime would otherwise go to it, and its functions do not run, since nobody saw it. What that means depends on what else is available:

- **Offered alongside other options** – dropped from the choice set, before its entry condition is even evaluated.
- **The last option standing** – followed directly, with no choice UI.
- **The only way forward** – the dialogue ends, as a dead end like any other.

Without an `IHistoryStore` the flag still works inside a single dialogue – a hub the player loops back to will not re-offer a spent option – but it resets when the dialogue ends.

### Dead ends

A card with nowhere valid to go ends the dialogue and logs an error, handing the player back to your game rather than leaving them stuck. Every cause is treated the same way: no connections, no connection naming a target, every entry condition false, every remaining candidate a spent shown-once card, or a spent shown-once card that was the only continuation.

The message names the card and says which case it was. Tarinoi's health check flags graphs where a dead end can arise, at authoring time. If a shown-once card must stay reachable after it is spent, give its source a fallback option without the flag.

---

## Shipping a build

**This step is required, not optional.** Your players never have the content you synced in the editor – it lives in `persistentDataPath` on your machine, not in your project. Ship without a snapshot and their game starts with no dialogue at all.

Don't let a local test fool you. Whether a player shares the editor's storage depends on the platform: on macOS it gets its own location, but on Windows the editor and a player both use `%USERPROFILE%\AppData\LocalLow\<company>\<product>`, so a build run where you develop can find your synced content even when it shipped without any. Test with offline mode on, and to see what a player sees on first run, try the build on another machine.

1. Sync everything you want to ship.
2. **Tools → Tarinoi → Snapshot for Export** – copies the content into `StreamingAssets`, stripping the API path and sync cursor.
3. Tick **Offline mode** in Project Settings → Tarinoi.

Builds then copy that snapshot into place on first run and never contact the network. Re-export whenever you want shipped content to change.

Your API token, deliberately, does not travel into a build either: it lives outside the project. Where the storage is shared, though – Windows, as above – a build run on your own machine with offline mode off can read the token and sync live content, which no player's copy can.

From a build script:

```bash
Unity -batchmode -quit -projectPath . \
  -executeMethod Tarinoi.Editor.TarinoiCli.SyncAndGenerate
Unity -batchmode -quit -projectPath . \
  -executeMethod Tarinoi.Editor.TarinoiCli.ExportSnapshot
```

> [!TIP]
> **IL2CPP**
>
> Function dispatch goes through `ITarinoiFunctions.TryInvoke`, which generated bindings implement as a switch – that is IL2CPP-safe. The `ReflectionFunctions` adapter exists for hand-written classes, but reflective call sites can be stripped in a player build, so prefer the generated path for anything you ship.

---

## Settings reference

**Project Settings → Tarinoi.**

| Setting | Default | Meaning |
|---|---|---|
| **API path** | – | The project's documents endpoint, ending in `/documents`. |
| **API token** | – | Set through the masked dialog; stored outside the project. |
| **Re-sync while playing** / **Every (seconds)** | off / 10 | Re-sync periodically in Play mode, so authored changes appear without a restart. |
| **Skip TLS verification** | off | Development escape hatch for a locally hosted Tarinoi with a locally-issued certificate. Never ship this on. On Windows you don't need it: trust the local certificate authority's root in the Windows certificate store and leave verification on. |
| **Output folder** | `Assets/Tarinoi/Generated` | Where generated bindings are written. |
| **Implementations folder** | `Assets/Tarinoi` | Where your own binding implementations live. The core functions reference implementation is scaffolded here, once, for you to edit. |
| **Regenerate after sync** | off | Regenerate bindings automatically after every successful sync. |
| **Own assembly definition** | off | Give the generated bindings their own assembly, so your own asmdefs can reference them. |
| **Committed content only** | off | Show only committed content, hiding uncommitted edits – what a player would see. |
| **Log level** | Info | How much Tarinoi writes to the Console. |
| **Offline mode** | off | Play from the bundled snapshot and never contact the API. Required for builds. |
| **Custom document store** | – | Assembly-qualified type name of a custom `IDocumentStore` implementation. |

### Tools menu

**Sync** · **Regenerate Bindings** · **Check Bindings** · **Set API token…** · **Snapshot for Export** · **Clear Local Content** · **Create Quickstart Scene**

### Command line

| Entry point | What it does |
|---|---|
| `Tarinoi.Editor.TarinoiCli.SyncAndGenerate` | Syncs and regenerates bindings from a build script. |
| `Tarinoi.Editor.TarinoiCli.ExportSnapshot` | Writes the shipping snapshot. |
| `Tarinoi.Editor.TarinoiCli.Configure -tarinoiApiPath <url>` | Points a fresh checkout at a project without opening the editor. The token is still set by hand, so it never reaches a log. |

---

## Going further

### Custom document stores

`IDocumentStore` is the seam between the runtime and storage. `SqliteDocumentStore` is the default and completes synchronously; assign your own to `TarinoiRuntime.Instance.DocumentStore` before `ConfigureAsync()` to put queries on another thread or use a different backend.

> [!CAUTION]
> **Awaiting is mandatory with a custom store**
>
> `TarinoiRuntime` deliberately does *not* use `ConfigureAwait(false)` – its events must reach your code on the main thread. With the built-in store every await completes synchronously, so blocking on a runtime call happens to be safe. With a genuinely asynchronous store it is not: block on one and you deadlock the main thread. Await runtime calls, always.

---

## Troubleshooting

| What you see | What it means |
|---|---|
| "Set your project's API path…" | Project Settings → Tarinoi, paste the documents URL. |
| "credentials rejected" | The token is wrong or expired. Set it again. |
| "project not found" | The API path points at a project that is not there. Check it. |
| The entry-point list is empty | Nothing synced yet, or your content has no start cards. Sync and re-check the Console. |
| "no bindings registered for function collection 'x'" | Register a binding under `x` – and check you used the machine identifier, not the label. |
| "'Col.Name' is not implemented" | The generated stub is still in place. Derive from the class and override it. |
| "…is not bound. Regenerate your bindings." | An author added a function since you last generated. Run Regenerate Bindings. |
| Dialogue stops: a card "has no pin for 'x'" | A card's output selector returned a pin the card does not have, or returned true or false on a card with no `pass`/`true` or `fail`/`false` pin wired. Fix the selector, or add and wire the pin. |
| Dialogue stops: an output selector "could not be evaluated" | The selector failed, or its condition did not come out true or false. Unlike a pin's condition, a selector never quietly counts as false. Check the expression and the functions it calls. |
| A build has no dialogue, though the editor does | No snapshot was exported. See **Shipping a build** – a player cannot read the editor's content. |
| A build logs "No API token saved" | It is trying to sync. Turn on Offline mode; players should play a snapshot, not call the API. |
| "The type 'JObject' is defined in an assembly that is not referenced" | Your asmdef has **Override References** on. Add `Newtonsoft.Json.dll` to its precompiled references. |
| "The type or namespace name 'Generated' does not exist" from your own asmdef | Generated code landed in `Assembly-CSharp`. Turn on **Own assembly definition** and regenerate. |
| A fresh clone of your repository does not compile | Your code derives from generated bindings and the generated folder is ignored. Commit it, or document that Sync and Regenerate Bindings come first. |
| The editor hangs on a runtime call | Something blocked on a `Task` instead of awaiting it, with a custom `IDocumentStore` in place. Await it. |

---

## Under the hood

The package source is on [GitHub](https://github.com/tarinoi/tarinoi-unity-plugin), MIT licensed. If you plan to modify it, start with [Writing your own integration](writing_your_own.md) for the data contract and [Adapting a plugin](https://tarinoi.app/docs/plugins/adapting.html) for how the implementation is laid out.
