using UnityEngine;

namespace PixelAlchemy
{
    public class Feeder : Structure
    {
        [SerializeField]
        ElementType spawnElement;
        [SerializeField]
        int spawnArea = 0;
        [SerializeField]
        int spawnInterval;
        [SerializeField]
        bool isActive;
        [SerializeField]
        int cooldown;
        int savedCooldown;

        public override void SimulationTick()
        {
            if (!isActive) return;
            if (--cooldown > 0) return;
            cooldown = spawnInterval;
            if (spawnArea >= Size.x) spawnArea = 0;
            if (Cell.y <= 0) return;
            Grid.TrySpawn(Cell.x + spawnArea, Cell.y - 1, spawnElement);
            spawnArea++;
        }

        public override void SaveState()
        {
            throw new System.NotImplementedException();
        }
        public override void RestoreState()
        {
            throw new System.NotImplementedException();
        }
    }
}