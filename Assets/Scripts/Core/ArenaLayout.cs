using UnityEngine;

namespace ArcaneTowers
{
    // Єдине джерело координат та геометричних параметрів арени (усуває дублювання числових літералів)
    public static class ArenaLayout
    {
        public const float ArenaHalfWidth = 7.9f;
        public const float ArenaHalfLength = 14.0f;
        public const float SpawnClampX = 7.5f;
        public const float SpawnClampZ = 13.8f;
        public const float MovementClampX = 7.65f;
        public const float MovementClampZ = 13.85f;

        public const float RiverHalfWidth = 1.85f;
        public const float BridgeEntryZ = 2.10f;
        public const float LeftLaneX = -4.8f;
        public const float RightLaneX = 4.8f;
        public const float BridgeDeployHalfWidth = 0.88f;
        public const float BridgeWalkHalfWidth = 0.82f;

        public const float PrincessTowerZ = 8.6f;
        public const float KingTowerZ = 12.2f;

        public const float PlayerBuildingMinZ = -11.5f;
        public const float PlayerBuildingMaxZ = -2.1f;
        public const float EnemyUnlockedPocketMaxZ = 5.5f;

        public const float KingTowerSolidRadius = 1.38f;
        public const float PrincessTowerSolidRadius = 1.02f;

        public static readonly Vector3 PlayerKingPos = new Vector3(0f, 0f, -KingTowerZ);
        public static readonly Vector3 PlayerLeftPrincessPos = new Vector3(LeftLaneX, 0f, -PrincessTowerZ);
        public static readonly Vector3 PlayerRightPrincessPos = new Vector3(RightLaneX, 0f, -PrincessTowerZ);

        public static readonly Vector3 EnemyKingPos = new Vector3(0f, 0f, KingTowerZ);
        public static readonly Vector3 EnemyLeftPrincessPos = new Vector3(LeftLaneX, 0f, PrincessTowerZ);
        public static readonly Vector3 EnemyRightPrincessPos = new Vector3(RightLaneX, 0f, PrincessTowerZ);

        public static float GetLaneX(LaneType lane)
        {
            return (lane == LaneType.Left) ? LeftLaneX : RightLaneX;
        }
    }
}
