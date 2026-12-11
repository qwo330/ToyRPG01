using UnityEngine;

public class LocalMoveController : MoveController
{
    ActorSnapshot? _serverCorrectionSnapshot;

    void OnDisable()
    {
        _serverCorrectionSnapshot = null;
    }

    public override void Apply(ActorSnapshot snapshot)
    {
        base.Apply(snapshot);

        if (!CanProcess())
        {
            _serverCorrectionSnapshot = null;
        }
        else if (snapshot.IsServerSnapshot)
        {
            var positionChanged = transform.position.ExceedsTolerance(snapshot.Position, GlobalValues.ServerPositionToleranceSqr);
            var rotationChanged = transform.rotation.ExceedsTolerance(snapshot.Rotation, GlobalValues.ServerRotationToleranceDegrees);

            _serverCorrectionSnapshot = positionChanged || rotationChanged ? snapshot : null;
        }
    }

    public override void Process()
    {
        if (!CanProcess())
        {
            _serverCorrectionSnapshot = null;
            ResetMotion();
            return;
        }

        var snapshot = Snapshot;
        if (!snapshot.IsServerSnapshot)
        {
            var targetVelocity = snapshot.State == ActorState.Move
                ? snapshot.Position - transform.position
                : Vector3.zero;
            targetVelocity.y = 0f;
            MoveWithVelocity(targetVelocity);
            Rotate(snapshot.Rotation);
        }

        if (!_serverCorrectionSnapshot.HasValue)
            return;

        var confirmed = _serverCorrectionSnapshot.Value;
        _serverCorrectionSnapshot = null;

        var positionChanged = transform.position.ExceedsTolerance(confirmed.Position, GlobalValues.ServerPositionToleranceSqr);
        var rotationChanged = transform.rotation.ExceedsTolerance(confirmed.Rotation, GlobalValues.ServerRotationToleranceDegrees);

        if (positionChanged)
        {
            SyncTransform(confirmed.Position, rotationChanged ? confirmed.Rotation : transform.rotation);
        }
        else if (rotationChanged)
        {
            transform.rotation = confirmed.Rotation;
        }
    }
    
    internal void SubmitInput(PlayerInputCommand command, int combo)
    {
        var targetPosition = transform.position;
        if (command.State == ActorState.Move)
            targetPosition += command.MoveDirection * WalkSpeed;

        ActorManager.Instance.AddSnapshot(new ActorSnapshot
        {
            EntityID = Actor.EntityID,
            Position = targetPosition,
            Rotation = command.LookRotation,
            State = command.State,
            Combo = combo,
        });
    }
}
