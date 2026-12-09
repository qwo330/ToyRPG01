using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public abstract class UICanvas : MonoBehaviour
{
    protected virtual void OnEnable()
    {
        UIManager.Instance.RegisterCanvas(this);
    }

    protected virtual void OnDisable()
    {
        if (UIManager.HasInstance)
            UIManager.Instance.UnregisterCanvas(this);
    }
}
