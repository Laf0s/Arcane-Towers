using System.Collections.Generic;
using UnityEngine;

namespace ArcaneTowers
{
    [RequireComponent(typeof(Rigidbody))]
    public class UnitMovement : MonoBehaviour
    {
        [Header("Параметри руху")]
        public float moveSpeed = 3.0f;
        public float stoppingDistance = 0.5f;
        public float rotationSpeed = 10.0f;
        public bool isFlying = false;
        public float hoverHeight = 0f;

        [Header("Команда та лінія")]
        public bool isPlayer = true;
        public LaneType lane = LaneType.Left;

        [Header("Маршрут")]
        public List<Transform> waypoints = new List<Transform>();

        private const float RiverHalfWidth = ArenaLayout.RiverHalfWidth;
        private const float BridgeEntryZ = ArenaLayout.BridgeEntryZ;
        private const float LeftBridgeX = ArenaLayout.LeftLaneX;
        private const float RightBridgeX = ArenaLayout.RightLaneX;
        private const float BridgeHalfWalkway = ArenaLayout.BridgeWalkHalfWidth;

        private static readonly List<UnitMovement> ActiveMovers = new List<UnitMovement>();

        private bool isMoving = true;
        public bool IsMoving => isMoving;

        private bool isChasing = false;
        private Vector3 chaseTargetPosition;
        private Rigidbody rb;
        private Health myHealth;
        private Transform targetTower;

        public float CollisionRadius { get; private set; } = 0.32f;
        public float BodyMass { get; private set; } = 1.0f;

        private Tower orbitTower;
        private int orbitDir;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            myHealth = GetComponent<Health>();
            if (rb != null)
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
        }

        private void OnEnable()
        {
            if (!ActiveMovers.Contains(this)) ActiveMovers.Add(this);
        }

        private void OnDisable()
        {
            ActiveMovers.Remove(this);
        }

        public void Setup(List<Transform> pathWaypoints, bool isPlayerTeam, float speed, bool flying, LaneType unitLane = LaneType.Left)
        {
            waypoints = pathWaypoints ?? new List<Transform>();
            isPlayer = isPlayerTeam;
            moveSpeed = speed;
            isFlying = flying;
            hoverHeight = isFlying ? 2.1f : 0f;
            lane = unitLane;
            orbitTower = null;
            orbitDir = 0;

            if (myHealth == null) myHealth = GetComponent<Health>();
            if (myHealth != null && myHealth.isBuilding)
            {
                CollisionRadius = 0.78f;
                BodyMass = 1000f;
            }
            else if (myHealth != null && myHealth.MaxHealth >= 1000f)
            {
                CollisionRadius = 0.52f;
                BodyMass = 3.8f;
            }
            else
            {
                CollisionRadius = 0.32f;
                BodyMass = 1.0f;
            }

            Vector3 pos = transform.position;
            pos.y = GetSurfaceHeightAt(pos);
            transform.position = pos;

            isMoving = true;
            isChasing = false;
            ResolveTargetTower();
        }

        private void Update()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;
            if (!isMoving || moveSpeed <= 0.01f) return;

            Vector3 rawGoal = isChasing ? chaseTargetPosition : GetTargetTowerPosition((lane == LaneType.Left) ? LeftBridgeX : RightBridgeX);
            Vector3 nextSteerPoint = isFlying ? rawGoal : RouteGroundUnitAroundRiver(transform.position, rawGoal);
            nextSteerPoint = SteerAroundTowersAndAllies(transform.position, nextSteerPoint);
            MoveTo(nextSteerPoint);
        }

        private void LateUpdate()
        {
            if (GameManager.Instance != null && !GameManager.Instance.IsBattleActive) return;
            if (moveSpeed <= 0.01f) return;
            if (myHealth != null && myHealth.IsDead) return;

            ApplyPhysicalSeparationAndObstacles();
        }

        // Обхід веж та повільніших союзників по дотичній
        private Vector3 SteerAroundTowersAndAllies(Vector3 currentPos, Vector3 goalPos)
        {
            Vector2 my2D = new Vector2(currentPos.x, currentPos.z);
            Vector2 goal2D = new Vector2(goalPos.x, goalPos.z);
            Vector2 toGoal = goal2D - my2D;
            float goalDist = toGoal.magnitude;
            if (goalDist < 0.08f) return goalPos;

            Vector2 forward = toGoal / goalDist;
            Vector2 right = new Vector2(forward.y, -forward.x);

            IReadOnlyList<Tower> towers = BattleRegistry.Towers;
            Tower blockingTower = null;
            float closestProj = float.MaxValue;

            for (int i = 0; i < towers.Count; i++)
            {
                Tower t = towers[i];
                if (t == null || !t.gameObject.activeInHierarchy || t.IsDestroyed) continue;

                Vector2 tPos = new Vector2(t.transform.position.x, t.transform.position.z);
                if (Vector2.Distance(tPos, goal2D) < 0.65f) continue;

                Vector2 toTower = tPos - my2D;
                float aheadProj = Vector2.Dot(toTower, forward);
                float lateralOffset = Vector2.Dot(toTower, right);

                float towerRadius = t.isKingTower ? ArenaLayout.KingTowerSolidRadius : ArenaLayout.PrincessTowerSolidRadius;
                float avoidRadius = towerRadius + CollisionRadius + 0.24f;

                if (aheadProj > -0.15f && aheadProj < Mathf.Min(goalDist, 3.8f) && Mathf.Abs(lateralOffset) < avoidRadius)
                {
                    if (aheadProj < closestProj)
                    {
                        closestProj = aheadProj;
                        blockingTower = t;
                    }
                }
            }

            if (blockingTower != null)
            {
                Vector2 tPos = new Vector2(blockingTower.transform.position.x, blockingTower.transform.position.z);
                float towerRadius = blockingTower.isKingTower ? ArenaLayout.KingTowerSolidRadius : ArenaLayout.PrincessTowerSolidRadius;
                float avoidRadius = towerRadius + CollisionRadius + 0.24f;

                Vector2 radial = my2D - tPos;
                float rDist = radial.magnitude;
                Vector2 normal = (rDist > 0.01f) ? (radial / rDist) : -forward;

                Vector2 tanCCW = new Vector2(-normal.y, normal.x);
                Vector2 tanCW = new Vector2(normal.y, -normal.x);

                if (orbitTower != blockingTower || orbitDir == 0)
                {
                    orbitTower = blockingTower;
                    float dotCCW = Vector2.Dot(tanCCW, forward);
                    float dotCW = Vector2.Dot(tanCW, forward);

                    if (Mathf.Abs(dotCCW - dotCW) > 0.15f)
                    {
                        orbitDir = (dotCCW >= dotCW) ? 1 : -1;
                    }
                    else
                    {
                        Vector2 towardCenter = new Vector2(-Mathf.Sign(tPos.x), 0f);
                        orbitDir = (Vector2.Dot(tanCCW, towardCenter) >= 0f) ? 1 : -1;
                    }
                }

                Vector2 chosenTan = (orbitDir > 0) ? tanCCW : tanCW;
                float pushOutFactor = (rDist < avoidRadius) ? Mathf.Clamp01((avoidRadius - rDist) * 2.5f) : 0.12f;
                Vector2 tangentDir = (chosenTan + normal * pushOutFactor).normalized;
                Vector2 step2D = my2D + tangentDir * 2.0f;
                step2D.x = Mathf.Clamp(step2D.x, -7.4f, 7.4f);
                return new Vector3(step2D.x, goalPos.y, step2D.y);
            }

            orbitTower = null;
            orbitDir = 0;

            for (int i = 0; i < ActiveMovers.Count; i++)
            {
                UnitMovement other = ActiveMovers[i];
                if (other == null || other == this || !other.gameObject.activeInHierarchy) continue;
                if (other.isFlying != this.isFlying) continue;
                if (other.myHealth != null && other.myHealth.IsDead) continue;
                if (other.isPlayer != this.isPlayer) continue;

                bool shouldOvertake = !other.isMoving || other.moveSpeed < (this.moveSpeed - 0.15f);
                if (!shouldOvertake) continue;

                Vector2 otherPos = new Vector2(other.transform.position.x, other.transform.position.z);
                Vector2 toOther = otherPos - my2D;
                float aheadProj = Vector2.Dot(toOther, forward);
                float lateralOffset = Vector2.Dot(toOther, right);
                float minSep = this.CollisionRadius + other.CollisionRadius + 0.20f;

                if (aheadProj > -0.05f && aheadProj < minSep + 0.85f && Mathf.Abs(lateralOffset) < minSep)
                {
                    Vector2 radial = my2D - otherPos;
                    Vector2 normal = (radial.magnitude > 0.01f) ? radial.normalized : -forward;
                    Vector2 tanCCW = new Vector2(-normal.y, normal.x);
                    Vector2 tanCW = new Vector2(normal.y, -normal.x);
                    Vector2 chosenTan = (Vector2.Dot(tanCCW, forward) >= Vector2.Dot(tanCW, forward)) ? tanCCW : tanCW;

                    Vector2 step2D = my2D + (chosenTan + normal * 0.25f).normalized * 1.5f;
                    step2D.x = Mathf.Clamp(step2D.x, -7.4f, 7.4f);
                    return new Vector3(step2D.x, goalPos.y, step2D.y);
                }
            }

            return goalPos;
        }

        // Маршрутизація наземного юніта через найближчий міст
        private Vector3 RouteGroundUnitAroundRiver(Vector3 currentPos, Vector3 targetPos)
        {
            float preferredBridgeX = (lane == LaneType.Left) ? LeftBridgeX : RightBridgeX;
            if (isChasing)
            {
                preferredBridgeX = (currentPos.x < 0f) ? LeftBridgeX : RightBridgeX;
            }

            bool onSouthBank = currentPos.z < -RiverHalfWidth;
            bool onNorthBank = currentPos.z > RiverHalfWidth;
            bool currentlyOnBridge = !onSouthBank && !onNorthBank;

            if (Mathf.Abs(targetPos.z) <= RiverHalfWidth)
            {
                targetPos.x = (targetPos.x < 0f) ? LeftBridgeX : RightBridgeX;
            }

            if (currentlyOnBridge)
            {
                float activeBridgeX = (currentPos.x < 0f) ? LeftBridgeX : RightBridgeX;
                float exitZ = (targetPos.z >= currentPos.z) ? BridgeEntryZ : -BridgeEntryZ;
                return new Vector3(activeBridgeX, 0f, exitZ);
            }

            if (onSouthBank && targetPos.z > -RiverHalfWidth)
            {
                if (Mathf.Abs(currentPos.x - preferredBridgeX) > BridgeHalfWalkway * 0.85f || currentPos.z < -BridgeEntryZ - 0.25f)
                {
                    return new Vector3(preferredBridgeX, 0f, -BridgeEntryZ);
                }
                return new Vector3(preferredBridgeX, 0f, BridgeEntryZ);
            }

            if (onNorthBank && targetPos.z < RiverHalfWidth)
            {
                if (Mathf.Abs(currentPos.x - preferredBridgeX) > BridgeHalfWalkway * 0.85f || currentPos.z > BridgeEntryZ + 0.25f)
                {
                    return new Vector3(preferredBridgeX, 0f, BridgeEntryZ);
                }
                return new Vector3(preferredBridgeX, 0f, -BridgeEntryZ);
            }

            return targetPos;
        }

        private Vector3 GetTargetTowerPosition(float defaultLaneX)
        {
            if (targetTower == null || !targetTower.gameObject.activeInHierarchy)
            {
                ResolveTargetTower();
            }

            if (targetTower != null)
            {
                Vector3 tPos = targetTower.position;
                tPos.y = hoverHeight;
                return tPos;
            }

            float targetZ = isPlayer ? 8.5f : -8.5f;
            return new Vector3(defaultLaneX, hoverHeight, targetZ);
        }

        public void ResolveTargetTower()
        {
            string princessName = isPlayer
                ? ((lane == LaneType.Left) ? "Tower_Princess_Left_Enemy" : "Tower_Princess_Right_Enemy")
                : ((lane == LaneType.Left) ? "Tower_Princess_Left_Player" : "Tower_Princess_Right_Player");
            string kingName = isPlayer ? "Tower_King_Enemy" : "Tower_King_Player";

            GameObject pObj = GameObject.Find(princessName);
            if (pObj != null && pObj.activeInHierarchy)
            {
                var h = pObj.GetComponent<Health>();
                if (h != null && !h.IsDead)
                {
                    targetTower = pObj.transform;
                    return;
                }
            }

            GameObject kObj = GameObject.Find(kingName);
            if (kObj != null && kObj.activeInHierarchy)
            {
                targetTower = kObj.transform;
                return;
            }

            targetTower = null;
        }

        private float GetSurfaceHeightAt(Vector3 pos)
        {
            if (isFlying) return hoverHeight;

            bool nearLeftBridge = Mathf.Abs(pos.x - LeftBridgeX) <= 1.25f;
            bool nearRightBridge = Mathf.Abs(pos.x - RightBridgeX) <= 1.25f;
            if ((nearLeftBridge || nearRightBridge) && Mathf.Abs(pos.z) <= 2.05f)
            {
                float normZ = Mathf.Clamp(pos.z / 2.05f, -1f, 1f);
                return 0.24f * Mathf.Cos(normZ * Mathf.PI * 0.5f);
            }

            return 0f;
        }

        private void MoveTo(Vector3 destination)
        {
            Vector3 currentPos = transform.position;
            Vector3 flatCurrent = new Vector3(currentPos.x, 0f, currentPos.z);
            Vector3 flatDest = new Vector3(destination.x, 0f, destination.z);

            Vector3 dir = (flatDest - flatCurrent).normalized;
            if (dir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(dir);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Time.deltaTime * rotationSpeed);
            }

            Vector3 nextPos = Vector3.MoveTowards(flatCurrent, flatDest, moveSpeed * Time.deltaTime);

            // Обмеження входу у воду поза мостами
            if (!isFlying && Mathf.Abs(nextPos.z) < 1.82f)
            {
                if (Mathf.Abs(nextPos.x - LeftBridgeX) <= 1.15f)
                {
                    nextPos.x = Mathf.Clamp(nextPos.x, LeftBridgeX - BridgeHalfWalkway, LeftBridgeX + BridgeHalfWalkway);
                }
                else if (Mathf.Abs(nextPos.x - RightBridgeX) <= 1.15f)
                {
                    nextPos.x = Mathf.Clamp(nextPos.x, RightBridgeX - BridgeHalfWalkway, RightBridgeX + BridgeHalfWalkway);
                }
                else
                {
                    nextPos.z = (currentPos.z >= 0f) ? 1.83f : -1.83f;
                }
            }

            nextPos.y = GetSurfaceHeightAt(nextPos);
            transform.position = nextPos;
        }

        // Розштовхування юнітів між собою та оминання башт
        private void ApplyPhysicalSeparationAndObstacles()
        {
            Vector3 currentPos = transform.position;
            Vector2 myPos = new Vector2(currentPos.x, currentPos.z);
            Vector2 totalPush = Vector2.zero;

            for (int i = 0; i < ActiveMovers.Count; i++)
            {
                UnitMovement other = ActiveMovers[i];
                if (other == null || other == this || !other.gameObject.activeInHierarchy) continue;
                if (other.myHealth != null && other.myHealth.IsDead) continue;
                if (this.isFlying != other.isFlying) continue;

                Vector2 otherPos = new Vector2(other.transform.position.x, other.transform.position.z);
                Vector2 diff = myPos - otherPos;
                float dist = diff.magnitude;
                float minDist = this.CollisionRadius + other.CollisionRadius;

                if (dist < minDist)
                {
                    Vector2 pushDir;
                    if (dist > 0.005f)
                    {
                        pushDir = diff / dist;
                        if (Mathf.Abs(pushDir.y) > Mathf.Abs(pushDir.x) * 1.35f)
                        {
                            float side = (Mathf.Abs(diff.x) > 0.02f) ? Mathf.Sign(diff.x) : ((Mathf.Abs(GetHashCode()) % 2 == 0) ? 1f : -1f);
                            pushDir = new Vector2(side * 0.82f, pushDir.y * 0.45f).normalized;
                        }
                    }
                    else
                    {
                        float sign = (GetHashCode() > other.GetHashCode()) ? 1f : -1f;
                        pushDir = new Vector2(sign, 0.15f).normalized;
                    }

                    float overlap = minDist - dist;
                    float otherEffectiveMass = other.isMoving ? other.BodyMass : (other.BodyMass * 4.5f);
                    float weightShare = otherEffectiveMass / (this.BodyMass + otherEffectiveMass);
                    totalPush += pushDir * (overlap * weightShare * 9.5f * Time.deltaTime);
                }
            }

            myPos += Vector2.ClampMagnitude(totalPush, moveSpeed * 0.85f * Time.deltaTime + 0.08f);

            IReadOnlyList<Tower> towers = BattleRegistry.Towers;
            for (int i = 0; i < towers.Count; i++)
            {
                Tower t = towers[i];
                if (t == null || !t.gameObject.activeInHierarchy || t.IsDestroyed) continue;

                float towerSolidRadius = t.isKingTower ? ArenaLayout.KingTowerSolidRadius : ArenaLayout.PrincessTowerSolidRadius;
                float minClearance = towerSolidRadius + this.CollisionRadius;

                Vector2 tPos = new Vector2(t.transform.position.x, t.transform.position.z);
                Vector2 diff = myPos - tPos;
                float dist = diff.magnitude;

                if (dist < minClearance)
                {
                    Vector2 pushOut = (dist > 0.01f) ? (diff / dist) : Vector2.up;
                    myPos = tPos + pushOut * minClearance;

                    if (isMoving && orbitTower == t && orbitDir != 0)
                    {
                        Vector2 trueTan = (orbitDir > 0)
                            ? new Vector2(-pushOut.y, pushOut.x)
                            : new Vector2(pushOut.y, -pushOut.x);
                        myPos += trueTan * (moveSpeed * 0.55f * Time.deltaTime);
                        Vector2 reDiff = myPos - tPos;
                        if (reDiff.magnitude < minClearance)
                        {
                            myPos = tPos + reDiff.normalized * minClearance;
                        }
                    }
                }
            }

            myPos.x = Mathf.Clamp(myPos.x, -7.65f, 7.65f);
            myPos.y = Mathf.Clamp(myPos.y, -13.85f, 13.85f);

            if (!isFlying && Mathf.Abs(myPos.y) < 1.82f)
            {
                if (Mathf.Abs(myPos.x - LeftBridgeX) <= 1.15f)
                {
                    myPos.x = Mathf.Clamp(myPos.x, LeftBridgeX - BridgeHalfWalkway, LeftBridgeX + BridgeHalfWalkway);
                }
                else if (Mathf.Abs(myPos.x - RightBridgeX) <= 1.15f)
                {
                    myPos.x = Mathf.Clamp(myPos.x, RightBridgeX - BridgeHalfWalkway, RightBridgeX + BridgeHalfWalkway);
                }
                else
                {
                    myPos.y = (currentPos.z >= 0f) ? 1.83f : -1.83f;
                }
            }

            Vector3 finalPos = new Vector3(myPos.x, 0f, myPos.y);
            finalPos.y = GetSurfaceHeightAt(finalPos);
            transform.position = finalPos;
        }

        public void Chase(Vector3 targetPos)
        {
            isChasing = true;
            isMoving = true;
            chaseTargetPosition = targetPos;
        }

        public void Stop()
        {
            isMoving = false;
        }

        public void Resume()
        {
            isChasing = false;
            isMoving = true;
        }
    }
}
