using System;
using System.Collections.Generic;
using R3;
using UnityEngine;
using UnityEngine.Pool;

namespace FakeServer
{
    internal sealed class ServerAIHandler
    {
        internal bool HasActors => _aiActors.Count > 0;

        readonly Dictionary<int, AIActorMotion> _aiActors = new();
        readonly ServerMovementHandler _movementHandler = new();

        internal bool TryRegisterAIActor(Actor actor)
        {
            if (actor == null || !actor.IsSpawned || actor.IsDead || !actor.isActiveAndEnabled)
                return false;

            var entityID = actor.EntityID;
            if (_aiActors.ContainsKey(entityID))
                return false;

            var brain = CreateAIActorBrain(actor);
            if (brain == null || !brain.IsReady)
                return false;

            var motion = new AIActorMotion
            {
                Actor = actor,
                Brain = brain,
                Movement = new ServerMovementHandler.MotionState
                {
                    Body = actor.GetComponent<CharacterController>()
                }
            };
            
            _aiActors.Add(entityID, motion);
            
            motion.DeathSubscription = actor.OnDead.Subscribe(_ => UnregisterAIActor(entityID));
            motion.DespawnSubscription = actor.OnDespawned.Subscribe(_ => UnregisterAIActor(entityID));
            
            return true;
        }

        internal void UnregisterAIActor(int entityID)
        {
            if (!_aiActors.Remove(entityID, out var motion))
                return;

            motion.DeathSubscription?.Dispose();
            motion.DespawnSubscription?.Dispose();
        }

        internal void CollectSnapshots(ActorManager manager, List<ActorSnapshot> snapshots)
        {
            if (!HasActors)
                return;

            Physics.SyncTransforms();
            using (ListPool<AIActorMotion>.Get(out var aiActorMotions))
            {
                aiActorMotions.AddRange(_aiActors.Values);
                
                foreach (var motion in aiActorMotions)
                {
                    if (!CanTickAIActor(motion, manager))
                        continue;

                    if (motion.Brain.TryTick(out var command, out var skillCommand))
                        snapshots.Add(SimulateAIActor(motion, command, skillCommand, manager));
                }
            }
        }

        ServerActorBrain CreateAIActorBrain(Actor actor)
        {
            return actor switch
            {
                Enemy enemy => new MonsterBrain(enemy),
                _ => null
            };
        }

        bool CanTickAIActor(AIActorMotion motion, ActorManager manager)
        {
            var actor = motion.Actor;
            if (actor == null || !actor.CanAct || manager.GetActor(actor.EntityID) != actor)
                return false;

            if (motion.Brain == null || !motion.Brain.IsReady)
                return false;

            if (!_aiActors.TryGetValue(actor.EntityID, out var current) || current != motion)
                return false;

            return actor.SkillController?.IsUsingSkill != true && !actor.Snapshot.IsUninterruptible;
        }

        ActorSnapshot SimulateAIActor(AIActorMotion motion, Command input, SkillCommand? skillCommand, ActorManager manager)
        {
            var actor = motion.Actor;
            if (skillCommand is { } command && !ServerCombatHandler.IsValidAIActorAttack(actor, input.State, command, manager))
            {
                input.State = ActorState.Idle;
                skillCommand = null;
            }

            _movementHandler.SimulateAIActor(actor, input, ref motion.Movement, out var position, out var rotation);
            return new ActorSnapshot
            {
                EntityID = actor.EntityID,
                Position = position,
                Rotation = rotation,
                State = input.State,
                SkillCommand = skillCommand,
                IsServerSnapshot = true
            };
        }

        sealed class AIActorMotion
        {
            public Actor Actor;
            public ServerActorBrain Brain;
            public ServerMovementHandler.MotionState Movement;
            public IDisposable DeathSubscription;
            public IDisposable DespawnSubscription;
        }
    }
}
