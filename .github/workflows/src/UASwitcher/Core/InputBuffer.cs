namespace UASwitcher.Core;

public sealed class InputBuffer
{
    private readonly System.Text.StringBuilder _text = new();

    public string Text => _text.ToString();

    public void Add(KeyStroke key)
    {
        if (key.Character is char c && !char.IsControl(c))
            _text.Append(c);
    }

    public void AddChar(char c)
    {
        if (!char.IsControl(c))
            _text.Append(c);
    }

    public void SetText(string text)
    {
        _text.Clear();
        if (!string.IsNullOrEmpty(text))
            _text.Append(text);
    }

    public void Backspace()
    {
        if (_text.Length > 0)
            _text.Length--;
    }

    public void Clear() => _text.Clear();
}
