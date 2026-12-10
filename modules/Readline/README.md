# Heretical Solutions Readline

Engine-independent developer-console core: command registry, history, quote-aware tokenizer, autocomplete, GNU-Readline-style line editor, bounded output buffer, and the built-in help/clear/echo/history/set/get commands. The core uses only the BCL (`System`, `System.Collections.Generic`, `System.Text`); it has no Unity, DearImGui, logging, DI-container, native, or third-party runtime dependency.

## Packages

- `HereticalSolutions.Readline.Interfaces`: the ten contracts (`IDevConsole`, `IConsoleContext`, `IConsoleOutput`, `IConsoleSettings`, `IConsoleCommand`, `ICommandRegistry`, `ICommandHistory`, `ICommandTokenizer`, `IAutoCompleteEngine`, `ILineEditor`) plus every public payload type (`ConsoleMessage`, `ConsoleCommandResult`, `AutoCompleteResult`, `TokenSpan`, `LineEditState`, `ConsoleColor`, `ConsoleMessageType`). No dependencies.
- `HereticalSolutions.Readline`: `DevConsole`, `CommandRegistry`, `CommandHistory`, `CommandTokenizer`, `AutoCompleteEngine`, `LineEditor`, `ConsoleContext`, `ConsoleOutputBuffer`, `ConsoleSettings`, and the built-in commands. Depends only on the interfaces package.
- `HereticalSolutions.Readline.DI`: optional composition of `ICommandRegistry` → `CommandRegistry` through the accepted `HereticalSolutions.DI.Interfaces` abstraction. The core remains DI-free; the console itself is host-driven and is not bound here.

All three target `net10.0`. The `ReadlineV2/Unity` DearImGui/UnityEngine/Logging adapter and the parked V1 `Readline~` family are excluded from this core migration.

## Usage

```csharp
using HereticalSolutions.Readline;

var console = new DevConsole(maxMessages: 1000, maxHistorySize: 1000);

console.ExecuteCommand("echo hello world");

foreach (var message in console.Output.Snapshot())
{
    System.Console.WriteLine(message.Text);
}
```

Commands receive everything through `IConsoleContext`; there are no static singletons or reflection. Hosts translate their own input events into `ILineEditor` operations and render `IConsoleOutput` snapshots.

## Provenance

Source `ReadlineV2` at the pinned Unity revision. The contracts already use the unversioned `HereticalSolutions.Readline` namespace; only the binder's `ReadlineV2`/`V2.DI` identifiers were normalized. Exact source/target paths and hashes are in [migration.json](migration.json).
