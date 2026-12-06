using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public abstract class UICanvas : MonoBehaviour
{
    private void OnEnable()
    {
        UIManager.Instance.RegisterCanvas(this);
    }

    private void OnDisable()
    {
        if (UIManager.HasInstance)
            UIManager.Instance.UnregisterCanvas(this);
    }
}
