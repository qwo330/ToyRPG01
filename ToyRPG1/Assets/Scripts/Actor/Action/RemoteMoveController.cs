using UnityEngine;

public class RemoteMoveController : MoveController
{
    Pose? _lastAppliedStationaryPose;

    void OnDisable()
    {
        _lastAppliedStationaryPose = null;
    }

    public override void Apply(ActorSnapshot snapshot)
    {
        base.Apply(snapshot);

        if (snapshot.State.IsStationary())
            return;

        _lastAppliedStationaryPose = null;
        if (snapshot.State != ActorState.Move)
            SetTransformPose(snapshot.Position, snapshot.Rotation);
    }

    public override void Process()
    {
        if (!CanProcess())
        {
            ResetMotion();
            return;
        }

        var snapshot = Snapshot;
        if (snapshot.State.IsStationary())
        {
            ApplyStationaryPose(snapshot);
            MoveWithVelocity(Vector3.zero);
            return;
        }

        var targetPosition = snapshot.State == ActorState.Move ? snapshot.Position : transform.position;
        var offset = targetPosition - transform.position;
        var verticalDistance = Mathf.Abs(offset.y);
        offset.y = 0f;
        var horizontalDistanceSqr = offset.sqrMagnitude;

        if (snapshot.IsServerSnapshot && LFNeedsRelocation())
        {
            SyncTransform(targetPosition, transform.rotation);
        }
        else
        {
            var targetVelocity = horizontalDistanceSqr > GlobalValues.HorizontalMoveToleranceSqr
                ? offset.normalized * WalkSpeed
                : Vector3.zero;
            MoveWithVelocity(targetVelocity);
        }

        Rotate(snapshot.Rotation);

        bool LFNeedsRelocation()
        {
            return horizontalDistanceSqr > GlobalValues.HorizontalRelocationThresholdSqr
                || verticalDistance > GlobalValues.VerticalRelocationThreshold;
        }
    }

    void ApplyStationaryPose(ActorSnapshot snapshot)
    {
        if (!_lastAppliedStationaryPose.HasValue)
        {
            SetTransformPose(snapshot.Position, snapshot.Rotation);
            _lastAppliedStationaryPose = new Pose(snapshot.Position, snapshot.Rotation);
            return;
        }

        var lastPose = _lastAppliedStationaryPose.Value;
        var positionChanged = lastPose.position.ExceedsTolerance(snapshot.Position, GlobalValues.ServerPositionToleranceSqr);
        var rotationChanged = lastPose.rotation.ExceedsTolerance(snapshot.Rotation, GlobalValues.ServerRotationToleranceDegrees);
        if (!positionChanged && !rotationChanged)
            return;

        var rotation = rotationChanged ? snapshot.Rotation : transform.rotation;
        if (positionChanged)
            SetTransformPose(snapshot.Position, rotation);
        else
            transform.rotation = rotation;

        _lastAppliedStationaryPose = new Pose(
            positionChanged ? snapshot.Position : lastPose.position,
            rotationChanged ? snapshot.Rotation : lastPose.rotation);
    }
}
