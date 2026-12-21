using System.Diagnostics.CodeAnalysis;

namespace WinFM.Core.Capture;

public sealed class CaptureCache
{
    private readonly Dictionary<nint, CapturedImage> _images = new();
    private readonly object _lock = new();

    public void Store(nint handle, CapturedImage image)
    {
        lock (_lock) _images[handle] = image;
    }

    public bool TryGet(nint handle, [NotNullWhen(true)] out CapturedImage? image)
    {
        lock (_lock) return _images.TryGetValue(handle, out image);
    }

    public void RetainOnly(IEnumerable<nint> handles)
    {
        var keep = handles.ToHashSet();
        lock (_lock)
        {
            foreach (var h in _images.Keys.Where(h => !keep.Contains(h)).ToList())
                _images.Remove(h);
        }
    }
}
