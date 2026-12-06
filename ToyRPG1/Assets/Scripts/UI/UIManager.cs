using System;
using System.Collections.Generic;

public class UIManager : SingletonMono<UIManager>
{
    public UIGameScreenCanvas GameScreenCanvas => GetCanvas<UIGameScreenCanvas>();
    public UIWorldOverlayCanvas WorldOverlayCanvas => GetCanvas<UIWorldOverlayCanvas>();

    private readonly Dictionary<Type, UICanvas> _canvases = new();
    private readonly HashSet<UIBase> _coveredViews = new();

    public T GetCanvas<T>() where T : UICanvas => _canvases.TryGetValue(typeof(T), out var canvas) && canvas != null ? (T)canvas : null;

    internal bool IsCovered(UIBase view) => _coveredViews.Contains(view);

    internal bool SetCovered(UIBase view, bool covered)
        => covered ? _coveredViews.Add(view) : _coveredViews.Remove(view);

    internal void RegisterCanvas(UICanvas canvas)
    {
        _canvases[canvas.GetType()] = canvas;
    }

    internal void UnregisterCanvas(UICanvas canvas)
    {
        var type = canvas.GetType();
        if (_canvases.TryGetValue(type, out var c) && c == canvas)
            _canvases.Remove(type);
    }
}
