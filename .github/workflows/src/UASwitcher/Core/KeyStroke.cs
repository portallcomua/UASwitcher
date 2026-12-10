namespace UASwitcher.Core;
public sealed class KeyStroke : EventArgs
{
    public uint VirtualKey { get; }
    public uint ScanCode { get; }
    public uint Flags { get; }
    public int LayoutId { get; }
    public char? Character { get; }
    public bool IsInjected { get; }
    public bool Handled { get; set; }
    public KeyStroke(uint virtualKey,uint scanCode,uint flags,int layoutId,char? character,bool isInjected)
    { VirtualKey=virtualKey;ScanCode=scanCode;Flags=flags;LayoutId=layoutId;Character=character;IsInjected=isInjected; }
}