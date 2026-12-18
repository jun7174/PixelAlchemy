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
        int savedCooldown;   // 스냅샷에 저장한 쿨타임
        int savedSpawnArea;  // 스냅샷에 저장한 방출 위치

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

        /// <summary>
        /// 실행 직전의 상태를 저장한다.
        /// 쿨타임(다음 방출 시점)과 방출 위치(spawnArea)는 실행 중에 바뀌는 값이라,
        /// 하나라도 빠지면 리셋 후 다시 실행했을 때 방출 시점이나 위치가 달라져 결과 전체가 달라진다.
        /// </summary>
        public override void SaveState()
        {
            savedCooldown = cooldown;
            savedSpawnArea = spawnArea;
        }

        /// <summary>
        /// 저장해 둔 실행 직전 상태로 되돌린다.
        /// </summary>
        public override void RestoreState()
        {
            cooldown = savedCooldown;
            spawnArea = savedSpawnArea;
        }
    }
}