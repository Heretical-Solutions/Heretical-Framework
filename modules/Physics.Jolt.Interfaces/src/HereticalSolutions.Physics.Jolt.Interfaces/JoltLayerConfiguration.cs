using System;
using System.Collections.Generic;

namespace HereticalSolutions.Physics.Jolt
{
    [Serializable]
    public struct JoltLayerEntry
    {
        public string Name;
        public uint ObjectLayerIndex;
        public byte BroadPhaseLayerIndex;
    }

    [Serializable]
    public class JoltLayerConfiguration
    {
        public List<JoltLayerEntry> Layers = new List<JoltLayerEntry>();

        public Dictionary<uint, uint> CollisionMatrix = new Dictionary<uint, uint>();

        public int LayerCount => Layers.Count;

        public bool CanLayersCollide(uint layerA, uint layerB)
        {
            if (layerA >= LayerCount || layerB >= LayerCount)
                return false;

            if (CollisionMatrix.TryGetValue(layerA, out var mask))
                return (mask & (1u << (int)layerB)) != 0;

            return false;
        }

        public uint? GetObjectLayerByName(string name)
        {
            foreach (var layer in Layers)
            {
                if (layer.Name == name)
                    return layer.ObjectLayerIndex;
            }
            return null;
        }

        public byte? GetBroadPhaseLayerByObjectLayer(uint objectLayer)
        {
            foreach (var layer in Layers)
            {
                if (layer.ObjectLayerIndex == objectLayer)
                    return layer.BroadPhaseLayerIndex;
            }
            return null;
        }
    }
}
