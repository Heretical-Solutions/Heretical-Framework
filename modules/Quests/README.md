# HereticalSolutions.Quests

Engine-independent quest runtime for Heretical Framework: quests, stages,
objectives, progress tracking, and the quest/stage factories that build them
over the framework's repository and observable contracts.

## Package

- Package ID: `HereticalSolutions.Quests`
- Package version: `0.1.0-alpha.1` (initial pre-release; unpublished)
- Target framework: `net10.0`
- First-party dependencies (all `0.1.0-alpha.1`): `HereticalSolutions.Logging.Interfaces`,
  `HereticalSolutions.MVVM.Interfaces`, `HereticalSolutions.MVVM`,
  `HereticalSolutions.Repositories.Interfaces`, `HereticalSolutions.Repositories`
- Runtime third-party dependencies: none
- License: MIT

## Surface

| Area | Types |
|---|---|
| Quests | `Quest`, `QuestDescriptor`, `EQuestStatus` |
| Stages | `QuestStage`, `QuestStageDescriptor`, `EStageTypes`, `QuestStageDTO` |
| Objectives | `QuestObjective`, `QuestObjectiveDescriptor`, `QuestObjectiveDTO`, `QuestPropertyDTO`, `QuestDTO` |
| Active runtime | `ActiveQuest`, `ActiveQuestObjective`, `QuestProgressTracker`, `ActiveQuestObjectivesManager`, `ActiveQuestsManager`, `ETrackerOperation`, `ETrackerComparison` |
| Factories | `QuestFactory`, `QuestStageFactory` (namespace `HereticalSolutions.Quests.Factories`) |
| Extensions | `QuestsExtensions` (stage property reads: `GetInt`, `GetFloat`, `GetString`, `ByKey`) |

The prototype stage registry ships seven prototype stages: `NOP_ACTION`,
`ENABLE_OBJECTIVE`, `ENABLE_ALL_OBJECTIVES`, `DISABLE_OBJECTIVE`,
`DISABLE_ALL_OBJECTIVES`, `AWAIT_ALL_ACTIVE_OBJECTIVES_COMPLETE`, and
`DEBUG_AWAIT_NEVER`.

## Example

```csharp
using HereticalSolutions.Quests;
using HereticalSolutions.Quests.Factories;
using HereticalSolutions.Repositories.Factories;

RepositoryFactory repositoryFactory = new RepositoryFactory(null);
QuestFactory questFactory = new QuestFactory(repositoryFactory);
QuestStageFactory questStageFactory = new QuestStageFactory(repositoryFactory);

IRepository<string, Quest> quests =
    repositoryFactory.BuildDictionaryRepository<string, Quest>();
quests.Add("intro", questFactory.BuildQuest(descriptor, EQuestStatus.IDLE));

IRepository<string, ActiveQuest> activeQuests =
    repositoryFactory.BuildDictionaryRepository<string, ActiveQuest>();

ActiveQuestsManager manager = new ActiveQuestsManager(
    questFactory,
    questStageFactory,
    quests,
    questStageFactory.BuildPrototypeStages(),
    activeQuests,
    questFactory.BuildActiveQuestObjectivesManager(),
    logger);

ActiveQuest activeQuest = manager.StartQuest("intro");
```

## Notes

- The source implementation is a work-in-progress snapshot; the
  Unity-platform-gated verbose logging blocks inside `QuestStageFactory` are
  retained verbatim but are excluded from compilation on `net10.0` (no Unity
  compilation symbols are defined), so they are inert text in this package.
- Objective progress is an `ObservableProperty<int>`; setting an equal value
  does not notify, subscriptions are deduplicated, and notifications are
  re-entrancy safe (the merged MVVM observable semantics).
- `ActiveQuestObjectivesManager.GetObjectives` returns `false` with a `null`
  collection for an unknown objective ID (the source's actual behavior).
- Unity integration is delivered by the separate `com.hereticalsolutions.quests.unity.coreclr`
  UPM adapter package; this package itself is engine-independent.