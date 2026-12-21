using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.Quests.Factories;
using HereticalSolutions.Logging.Factories;
using ILogger = HereticalSolutions.Logging.ILogger;

namespace HereticalSolutions.Quests.Unity.Factories
{
    public class UnityQuestsFactory
    {
        private readonly RepositoryFactory repositoryFactory;

        private readonly QuestFactory questFactory;

        private readonly QuestStageFactory questStageFactory;

        private readonly LoggerFactory loggerFactory;

        public UnityQuestsFactory(
            RepositoryFactory repositoryFactory,
            QuestFactory questFactory,
            QuestStageFactory questStageFactory,
            LoggerFactory loggerFactory)
        {
            this.repositoryFactory = repositoryFactory;

            this.questFactory = questFactory;

            this.questStageFactory = questStageFactory;

            this.loggerFactory = loggerFactory;
        }

        public ActiveQuestsManager BuildActiveQuestManager(
            QuestsSettings questsSettings,
            ActiveQuestObjectivesManager activeQuestObjectivesManager)
        {
            return new ActiveQuestsManager(
                questFactory,
                questStageFactory,
                BuildQuestDatabase(questsSettings),
                questStageFactory.BuildPrototypeStages(),
                repositoryFactory.BuildDictionaryRepository<string, ActiveQuest>(),
                activeQuestObjectivesManager,
                LoggerFactoryUnity.BuildDefaultUnityLogger<ActiveQuestsManager>());
        }

        public IReadOnlyRepository<string, Quest> BuildQuestDatabase(QuestsSettings questsSettings)
        {
            IRepository<string, Quest> database = repositoryFactory.
                BuildDictionaryRepository<string, Quest>();

            for (int i = 0; i < questsSettings.Quests.Length; i++)
            {
                var questDescriptor = questsSettings.Quests[i];

                var quest = questFactory.BuildQuest(questDescriptor, EQuestStatus.IDLE);

                database.Add(questDescriptor.ID, quest);
            }

            return (IReadOnlyRepository<string, Quest>)database;
        }
    }
}