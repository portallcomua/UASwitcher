namespace UASwitcher.Core;
public sealed class SpanTracker
{
    private nint _window;
    private int _startSequence;
    private int _tailLength;
    private bool _invalid;
    public void Begin(nint foregroundWindow,int sequence){_window=foregroundWindow;_startSequence=sequence;_tailLength=0;_invalid=false;}
    public void Observe(nint foregroundWindow,bool printable,bool navigationOrEdit,int sequence)
    {
        if(_window==0||foregroundWindow!=_window||navigationOrEdit||sequence<_startSequence){_invalid=true;return;}
        if(printable)_tailLength++;
    }
    public bool TryCommit(nint foregroundWindow,int maxTail,out int tailLength)
    {
        tailLength=_tailLength;
        return !_invalid&&_window!=0&&foregroundWindow==_window&&_tailLength<=maxTail;
    }
    public void Cancel(){_window=0;_tailLength=0;_invalid=true;}
}
