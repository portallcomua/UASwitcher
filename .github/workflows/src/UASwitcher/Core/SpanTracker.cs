namespace UASwitcher.Core;

public sealed class SpanTracker
{
    private readonly object _lock = new();
    private nint _window;
    private long _startSequence;
    private int _tailLength;
    private bool _invalid = true;

    public void Begin(nint foregroundWindow, long sequence)
    {
        lock (_lock)
        {
            _window = foregroundWindow;
            _startSequence = sequence;
            _tailLength = 0;
            _invalid = false;
        }
    }

    public void Observe(nint foregroundWindow, bool printable, bool navigationOrEdit, long sequence)
    {
        lock (_lock)
        {
            if (_invalid || _window == 0 || foregroundWindow != _window || navigationOrEdit || sequence < _startSequence)
            {
                _invalid = true;
                return;
            }
            if (printable) _tailLength++;
        }
    }

    public bool TryCommit(nint foregroundWindow, int maxTail, out int tailLength)
    {
        lock (_lock)
        {
            tailLength = _tailLength;
            return !_invalid && _window != 0 && foregroundWindow == _window && _tailLength <= maxTail;
        }
    }

    public void Cancel()
    {
        lock (_lock)
        {
            _window = 0;
            _tailLength = 0;
            _invalid = true;
        }
    }
}
