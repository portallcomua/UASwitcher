using UASwitcher.Native;
namespace UASwitcher.Core;
public sealed class InputCaptureEngine : IDisposable
{
    private readonly KeyboardHook _hook=new();
    private readonly MouseHook _mouse=new();
    private readonly InputBuffer _buffer=new();
    private readonly CorrectionEngine _engine;
    private readonly BrainStore _brain;
    private UndoEntry? _undo;
    private nint _lastForeground,_lastFocus;
    private DateTime _lastInputUtc=DateTime.UtcNow;
    private bool _paused;
    public bool Paused { get=>_paused; set{_paused=value;if(value){_buffer.Clear();_undo=null;}} }
    public event Action<string>? AlertRequested;
    public InputCaptureEngine(CorrectionEngine engine,BrainStore brain)
    {
        _engine=engine;_brain=brain;_hook.KeyPressed+=OnKeyPressed;_mouse.Clicked+=OnMouseClicked;
    }
    public void Start(){_hook.Start();_mouse.Start();}
    private void OnMouseClicked(object? sender,EventArgs e){_buffer.Clear();_undo=null;}
    private void OnKeyPressed(object? sender,KeyStroke key)
    {
        if(Paused)return;
        var vk=(int)key.VirtualKey;
        if(DateTime.UtcNow-_lastInputUtc>TimeSpan.FromSeconds(30)){_buffer.Clear();_undo=null;}
        _lastInputUtc=DateTime.UtcNow;
        var ctrl=Win32Input.IsControlDown();
        if(_undo is not null)
        {
            var undoKey=vk==0x13||(ctrl&&vk==0x5A)||vk==0x08;
            if(vk is 0x10 or 0x11 or 0x12)return;
            var previous=_undo;_undo=null;
            if(undoKey&&TextReplacer.TryUndo(previous.Foreground,previous.Focus,previous.Original,previous.Corrected,previous.SuffixLength,previous.SourceLayoutId))
            {
                _brain.RegisterUndo(previous.Original,previous.SourceLayout,previous.TargetLayout);
                _buffer.Clear();key.Handled=true;return;
            }
        }
        var foreground=Win32Input.ForegroundWindow();
        var focus=Win32Input.FocusedWindow(foreground);
        if(foreground!=_lastForeground||focus!=_lastFocus){_buffer.Clear();_lastForeground=foreground;_lastFocus=focus;}
        if(PrivacyGuard.IsPrivateOrExcluded()){_buffer.Clear();return;}
        if(vk==0x08){if(ctrl)_buffer.Clear();else _buffer.Backspace();return;}
        if(vk is 0x25 or 0x26 or 0x27 or 0x28 or 0x23 or 0x24 or 0x2e or 0x09 or 0x1b){_buffer.Clear();return;}
        if(ctrl&&(vk is 0x41 or 0x43 or 0x56 or 0x58 or 0x5A)){_buffer.Clear();return;}
        if(key.Character is not char ch||char.IsControl(ch))return;
        if(char.IsWhiteSpace(ch)){ProcessBuffer(foreground,focus,key.LayoutId);_buffer.Clear();return;}
        _buffer.Add(key);
        if(_buffer.Text.Length>256)_buffer.Clear();
    }
    private void ProcessBuffer(nint foreground,nint focus,int layoutId)
    {
        var raw=_buffer.Text;
        if(string.IsNullOrWhiteSpace(raw)||TechnicalTokenFilter.ShouldBypass(raw))return;
        var end=raw.Length;while(end>0&&!IsWordChar(raw[end-1]))end--;
        var start=end;while(start>0&&IsWordChar(raw[start-1]))start--;
        if(end<=start)return;
        var word=raw.Substring(start,end-start);
        var suffixLength=raw.Length-end;
        var result=_engine.Evaluate(word,layoutId);
        if(result.Action=="REPLACE")
        {
            var target=result.TargetLayout=="UK"?0x0422:0x0409;
            if(TextReplacer.TryReplace(foreground,focus,word,result.Text,suffixLength,layoutId,target))
            {
                var source=layoutId==0x0409?"EN":"UK";
                _brain.Upsert(new BrainRule(word,source,result.TargetLayout,result.Text,"REPLACE",1,result.Source,false));
                _undo=new UndoEntry(foreground,focus,word,result.Text,suffixLength,layoutId,source,result.TargetLayout);
            }
        }
        else if(result.Action=="BLOCK_RU")
        {
            var blocked=TextReplacer.TryReplace(foreground,focus,word,"",suffixLength,layoutId,0x0422);
            if(blocked)AlertRequested?.Invoke("Увага: UASwitcher не працює з мовою агресора. Розкладку перемкнено на українську.");
        }
    }
    private static bool IsWordChar(char c)=>char.IsLetterOrDigit(c)||c=='\''||c=='’'||c=='-';
    public void Dispose(){_hook.KeyPressed-=OnKeyPressed;_mouse.Clicked-=OnMouseClicked;_mouse.Dispose();_hook.Dispose();}
    private sealed record UndoEntry(nint Foreground,nint Focus,string Original,string Corrected,int SuffixLength,int SourceLayoutId,string SourceLayout,string TargetLayout);
}
