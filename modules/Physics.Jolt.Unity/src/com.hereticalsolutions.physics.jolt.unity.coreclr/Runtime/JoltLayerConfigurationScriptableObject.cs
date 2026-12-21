using System.Collections.Generic;
using HereticalSolutions.Physics.Jolt;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    [CreateAssetMenu(fileName = "JoltLayerConfig", menuName = "Jolt Physics/Layer Configuration")]
    public class JoltLayerConfigurationScriptableObject : ScriptableObject
    {
        [System.Serializable]
        public struct LayerCollisionEntry
        {
            public string LayerAName;
            public string LayerBName;
            public bool CanCollide;
        }

        [System.Serializable]
        public struct LayerEntry
        {
            public string Name;
        }

        [SerializeField] private List<LayerEntry> layers = new List<LayerEntry>();
        [SerializeField] private List<LayerCollisionEntry> collisionPairs = new List<LayerCollisionEntry>();

        public JoltLayerConfiguration ToConfiguration()
        {
            var config = new JoltLayerConfiguration();

            for (int i = 0; i < layers.Count; i++)
            {
                config.Layers.Add(new JoltLayerEntry
                {
                    Name = layers[i].Name,
                    ObjectLayerIndex = (uint)i,
                    BroadPhaseLayerIndex = (byte)i
                });
            }

            var collisionMatrix = new Dictionary<uint, uint>();
            for (uint i = 0; i < layers.Count; i++)
            {
                collisionMatrix[i] = 0;
            }

            foreach (var pair in collisionPairs)
            {
                uint indexA = (uint)layers.FindIndex(l => l.Name == pair.LayerAName);
                uint indexB = (uint)layers.FindIndex(l => l.Name == pair.LayerBName);

                if (indexA >= layers.Count || indexB >= layers.Count)
                    continue;

                if (pair.CanCollide)
                {
                    collisionMatrix[indexA] |= (1u << (int)indexB);
                    collisionMatrix[indexB] |= (1u << (int)indexA);
                }
            }

            config.CollisionMatrix = collisionMatrix;
            return config;
        }
    }
}
