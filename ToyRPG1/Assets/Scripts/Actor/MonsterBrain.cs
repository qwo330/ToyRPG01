using UnityEngine;
using Random = UnityEngine.Random;

namespace FakeServer
{
    public enum MonsterAIState
    {
        Idle,
        Roaming,
        Chase,
        Attack,
        Returning,
    }

    public class MonsterBrain : ServerActorBrain
    {
        const float ArriveThresholdSqr = 0.04f; // 0.2f * 0.2f
        const int BasicAttackSkillID = 0;

        public float RoamRadius => Data.RoamRadius;
        public float DetectRadius => Data.DetectRadius;
        public float LeashRange => Data.LeashRange;
        public float AttackRange => Actor.GetAttackRange();
        public LayerMask TargetLayers => Data.TargetLayers;

        protected EnemyData Data { get; }

        float RoamDelay => Data.NextRoamingTime;
        float AttackCooldown => Actor.GetAttackCooldown();
        bool HasMoveTarget => hasMoveTarget;
        bool IsArrived => HasMoveTarget && GetHorizontalSqrDistance(Actor.transform.position, targetPosition) <= ArriveThresholdSqr;
        internal override bool IsReady => Data != null && scanner != null;

        readonly ActorScanner scanner;
        MonsterAIState aiState;
        Command lastCommand;
        SkillCommand? _newSkillCommand;

        Vector3 homePoint;
        Vector3 targetPosition;
        Vector3 lastChaseTargetPosition;
        bool hasMoveTarget;

        Actor target;

        float nextRoamTime;
        float nextAttackTime;

        public MonsterBrain(Enemy enemy) : base(enemy)
        {
            Data = enemy.EnemyData;
            scanner = enemy.GetComponent<ActorScanner>();
            if (Data == null)
            {
                MyDebug.LogError($"EnemyData is not set on {enemy.name}");
                return;
            }

            if (scanner == null)
            {
                MyDebug.LogError($"Cannot find ActorScanner component on {enemy.name}");
                return;
            }

            scanner.Configure(DetectRadius, TargetLayers);
            ResetBrain(enemy.transform.position);
        }

        internal override bool TryTick(out Command command, out SkillCommand? skillCommand)
        {
            command = default;
            skillCommand = null;
            if (!IsReady || !Actor.CanAct)
                return false;

            _newSkillCommand = null;
            UpdateKnownTarget();
            UpdatePerception();
            ChangeState(EvaluateTransition());
            TickState();
            command = lastCommand;
            skillCommand = _newSkillCommand;
            return true;
        }

        void ResetBrain(Vector3 pos)
        {
            homePoint = pos;
            ClearMoveTarget();
            lastChaseTargetPosition = Vector3.zero;
            target = null;
            lastCommand = Command.Idle(Actor);
            _newSkillCommand = null;

            aiState = MonsterAIState.Idle;
            nextRoamTime = Time.time + RoamDelay;
            nextAttackTime = 0f;
        }

        void UpdateKnownTarget()
        {
            if (target.IsNullOrDestroyed() || target.IsDead)
                target = null;
        }

        void UpdatePerception()
        {
            if (target != null || scanner == null || aiState == MonsterAIState.Returning)
                return;

            target = scanner.GetTarget();
        }

        MonsterAIState EvaluateTransition()
        {
            if (aiState == MonsterAIState.Returning)
                return IsArrived ? MonsterAIState.Idle : MonsterAIState.Returning;

            if (IsOutLeashRange())
            {
                target = null;
                return MonsterAIState.Returning;
            }

            if (target != null)
            {
                return IsInAttackRange() ? MonsterAIState.Attack : MonsterAIState.Chase;
            }

            if (aiState == MonsterAIState.Roaming)
                return IsArrived ? MonsterAIState.Idle : MonsterAIState.Roaming;

            if (Time.time >= nextRoamTime)
                return MonsterAIState.Roaming;

            return MonsterAIState.Idle;
        }

        void ChangeState(MonsterAIState newState)
        {
            if (aiState == newState)
                return;

            aiState = newState;
            EnterState(newState);
        }

        void EnterState(MonsterAIState state)
        {
            switch (state)
            {
                case MonsterAIState.Idle:
                    EnterIdle();
                    break;
                case MonsterAIState.Roaming:
                    EnterRoaming();
                    break;
                case MonsterAIState.Returning:
                    EnterReturning();
                    break;
                case MonsterAIState.Chase:
                    SetChaseCommand(force: true);
                    break;
                case MonsterAIState.Attack:
                    ClearMoveTarget();
                    break;
                default:
                    MyDebug.LogWarning($"Not Defined MonsterAIState: {state}");
                    EnterIdle();
                    break;
            }
        }

        void TickState()
        {
            switch (aiState)
            {
                case MonsterAIState.Roaming:
                    TickRoaming();
                    break;

                case MonsterAIState.Returning:
                    TickReturning();
                    break;

                case MonsterAIState.Chase:
                    TickChase();
                    break;

                case MonsterAIState.Attack:
                    TickAttack();
                    break;
            }
        }

        void EnterIdle()
        {
            ClearMoveTarget();
            nextRoamTime = Time.time + RoamDelay;
            SetCommandIfChanged(Command.Idle(Actor));
        }

        void EnterRoaming()
        {
            SetMoveTarget(GetNextPosition());
            SetMoveCommand(force: true);
        }

        void EnterReturning()
        {
            target = null;
            SetMoveTarget(homePoint);
            SetMoveCommand(force: true);
        }

        void TickRoaming()
        {
            if (!IsArrived)
                return;

            ChangeState(MonsterAIState.Idle);
        }

        void TickReturning()
        {
            if (!IsArrived)
                return;

            ChangeState(MonsterAIState.Idle);
        }

        void TickChase()
        {
            if (target == null)
            {
                ChangeState(IsOutLeashRange() ? MonsterAIState.Returning : MonsterAIState.Roaming);
                return;
            }

            var pos = target.transform.position;
            if (GetHorizontalSqrDistance(pos, lastChaseTargetPosition) < GlobalValues.HorizontalMoveToleranceSqr)
                return;

            SetChaseCommand();
        }

        void TickAttack()
        {
            if (target == null)
            {
                ChangeState(IsOutLeashRange() ? MonsterAIState.Returning : MonsterAIState.Roaming);
                return;
            }

            SetAttackCommand();
        }

        void SetMoveCommand(bool force = false)
        {
            var dir = targetPosition - Actor.transform.position;
            dir.SetY(0);

            var command = new Command
            {
                IsActive = true,
                State = ActorState.Move,
                MoveDirection = targetPosition,
                LookRotation = QuaternionExtensions.SafeLookRotation(dir, Actor.transform.rotation)
            };

            SetCommandIfChanged(command, force);
        }

        void SetMoveTarget(Vector3 position)
        {
            targetPosition = position;
            hasMoveTarget = true;
        }

        void ClearMoveTarget()
        {
            targetPosition = Vector3.zero;
            hasMoveTarget = false;
        }

        void SetChaseCommand(bool force = false)
        {
            if (target == null)
                return;

            var pos = target.transform.position;
            var dir = pos - Actor.transform.position;
            dir.SetY(0);

            var command = new Command
            {
                IsActive = true,
                State = ActorState.Move,
                MoveDirection = pos,
                LookRotation = QuaternionExtensions.SafeLookRotation(dir, Actor.transform.rotation)
            };

            SetCommandIfChanged(command, force);
            lastChaseTargetPosition = pos;
        }

        void SetAttackCommand()
        {
            if (target == null)
                return;

            if (Time.time < nextAttackTime)
            {
                if (lastCommand.State != ActorState.Attack)
                    SetCommandIfChanged(Command.Idle(Actor));
                return;
            }

            var dir = target.transform.position - Actor.transform.position;
            dir.SetY(0);

            var command = new Command
            {
                State = ActorState.Attack,
                MoveDirection = Actor.transform.position,
                LookRotation = QuaternionExtensions.SafeLookRotation(dir, Actor.transform.rotation)
            };

            var attackCommand = new SkillCommand
            {
                EntityID = Actor.EntityID,
                Sequence = Actor.NextCommandSequence(),
                SkillID = BasicAttackSkillID,
                Target = new SkillTarget
                {
                    Type = SkillTargetType.Actor,
                    ActorID = target.EntityID
                }
            };
            SetCommandIfChanged(command, skillCommand: attackCommand);
            nextAttackTime = Time.time + AttackCooldown;
        }

        void SetCommandIfChanged(Command command, bool force = false, SkillCommand? skillCommand = null)
        {
            if (!force && !skillCommand.HasValue && !HasCommandChanged(command))
                return;

            _newSkillCommand = skillCommand;
            lastCommand = command;
        }

        bool HasCommandChanged(Command command)
        {
            if (command.State != lastCommand.State)
                return true;

            if (GetHorizontalSqrDistance(command.MoveDirection, lastCommand.MoveDirection) > GlobalValues.HorizontalMoveToleranceSqr)
                return true;

            if (Quaternion.Angle(command.LookRotation, lastCommand.LookRotation) > GlobalValues.CommandRotationToleranceDegrees)
                return true;

            return false;
        }

        Vector3 GetNextPosition()
        {
            var random = Random.insideUnitSphere * RoamRadius;
            random.SetY(0);

            return homePoint + random;
        }

        bool IsOutLeashRange()
        {
            return GetHorizontalSqrDistance(Actor.transform.position, homePoint) > LeashRange * LeashRange;
        }

        bool IsInAttackRange()
        {
            if (target == null)
                return false;

            return GetHorizontalSqrDistance(target.transform.position, Actor.transform.position) <= AttackRange * AttackRange;
        }

        static float GetHorizontalSqrDistance(Vector3 a, Vector3 b)
        {
            var dx = a.x - b.x;
            var dz = a.z - b.z;

            return dx * dx + dz * dz;
        }
    }
}
