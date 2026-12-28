using UnityEngine;

namespace FakeServer
{
    internal sealed class ServerMovementHandler
    {
        CharacterController _simulationBody;

        internal void SimulateAIActor(Actor actor, Command input, ref MotionState motion, out Vector3 position, out Quaternion rotation)
        {
            position = actor.transform.position;
            rotation = actor.transform.rotation;
            var offset = input.MoveDirection - position;
            offset.y = 0f;

            if (input.State != ActorState.Move)
                motion.Velocity = new Vector3(0f, motion.Velocity.y, 0f);

            var velocity = input.State == ActorState.Move && offset.sqrMagnitude > GlobalValues.HorizontalMoveToleranceSqr
                ? offset.normalized * actor.GetWalkSpeed()
                : Vector3.zero;
            motion.Velocity = MoveController.CalculateVelocity(motion.Velocity, velocity, actor.GetAcceleration(), motion.Grounded);
            position = MoveAIActorBody(ref motion, position, rotation);

            if (input.State == ActorState.Attack)
                rotation = input.LookRotation;
            else if (input.State == ActorState.Move)
                rotation = Quaternion.Slerp(rotation, input.LookRotation, actor.GetRotationSpeed() * Time.deltaTime);
        }

        // 더미 서버는 같은 물리 월드에서 별도 캡슐로 한 스텝을 계산한다.
        Vector3 MoveAIActorBody(ref MotionState motion, Vector3 position, Quaternion rotation)
        {
            var source = motion.Body;
            if (source == null || !source.enabled)
                return position;

            if (_simulationBody == null)
            {
                var body = new GameObject("FakeGameServer Movement") { hideFlags = HideFlags.HideInHierarchy };
                body.SetActive(false);
                _simulationBody = body.AddComponent<CharacterController>();
            }

            var proxy = _simulationBody;
            proxy.gameObject.layer = source.gameObject.layer;
            proxy.transform.SetPositionAndRotation(position, rotation);
            proxy.transform.localScale = source.transform.lossyScale;
            proxy.center = source.center;
            proxy.radius = source.radius;
            proxy.height = source.height;
            proxy.stepOffset = source.stepOffset;
            proxy.slopeLimit = source.slopeLimit;
            proxy.skinWidth = source.skinWidth;
            proxy.minMoveDistance = source.minMoveDistance;
            proxy.includeLayers = source.includeLayers;
            proxy.excludeLayers = source.excludeLayers;
            proxy.gameObject.SetActive(true);
            try
            {
                Physics.IgnoreCollision(proxy, source);
                var flags = proxy.Move(motion.Velocity * Time.deltaTime);
                motion.Grounded = (flags & CollisionFlags.Below) != 0;
                return proxy.transform.position;
            }
            finally
            {
                Physics.IgnoreCollision(proxy, source, false);
                proxy.gameObject.SetActive(false);
            }
        }

        internal struct MotionState
        {
            public CharacterController Body;
            public Vector3 Velocity;
            public bool Grounded;
        }
    }
}
