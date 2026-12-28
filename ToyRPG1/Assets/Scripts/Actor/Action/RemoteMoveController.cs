public class RemoteMoveController : MoveController
{
    public override void Process()
    {
        if (!CanProcess() || !Snapshot.IsServerSnapshot)
            return;

        var snapshot = Snapshot;
        if (transform.position != snapshot.Position || transform.rotation != snapshot.Rotation)
            transform.SetPositionAndRotation(snapshot.Position, snapshot.Rotation);
    }
}
