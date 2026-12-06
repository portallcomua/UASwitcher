namespace UASwitcher.Core;
public sealed record KeyStroke(uint VirtualKey,uint ScanCode,uint Flags,int LayoutId,char? Character,bool IsInjected);
