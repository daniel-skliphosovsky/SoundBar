namespace SoundBar.Presentation.Shared;

internal enum HotkeyAction
{
    InsertIntoQueue,
    RemoveFromQueue
}

internal readonly record struct HotkeyGesture(
    ushort KeyCode,
    NSEventModifierMask Modifiers,
    string KeyEquivalent)
{
    private const ushort SpaceKeyCode = 49;

    private const NSEventModifierMask RelevantModifiers =
        NSEventModifierMask.ShiftKeyMask
        | NSEventModifierMask.ControlKeyMask
        | NSEventModifierMask.AlternateKeyMask
        | NSEventModifierMask.CommandKeyMask;

    private static readonly ushort[] LetterKeyCodes =
    {
        0, 11, 8, 2, 14, 3, 5, 4, 34, 38, 40, 37, 46,
        45, 31, 35, 12, 15, 1, 17, 32, 9, 13, 7, 16, 6
    };

    private static readonly ushort[] DigitKeyCodes =
    {
        29, 18, 19, 20, 21, 23, 22, 26, 28, 25
    };

    public string Text
    {
        get
        {
            List<string> parts = new();
            if ((Modifiers & NSEventModifierMask.CommandKeyMask) != 0)
                parts.Add("Cmd");
            if ((Modifiers & NSEventModifierMask.ControlKeyMask) != 0)
                parts.Add("Ctrl");
            if ((Modifiers & NSEventModifierMask.AlternateKeyMask) != 0)
                parts.Add("Alt");
            if ((Modifiers & NSEventModifierMask.ShiftKeyMask) != 0)
                parts.Add("Shift");
            parts.Add(KeyEquivalent == " " ? "Space" : KeyEquivalent.ToUpperInvariant());
            return string.Join("+", parts);
        }
    }

    public bool Matches(ushort keyCode, NSEventModifierMask modifierFlags) =>
        KeyCode == keyCode
        && (modifierFlags & RelevantModifiers) == Modifiers;

    public static bool TryFromEvent(NSEvent theEvent, out HotkeyGesture gesture)
    {
        gesture = default;
        if (!TryGetKeyEquivalent(theEvent.KeyCode, out string keyEquivalent))
            return false;

        gesture = new HotkeyGesture(
            theEvent.KeyCode,
            theEvent.ModifierFlags & RelevantModifiers,
            keyEquivalent);
        return true;
    }

    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string[] parts = text.Split('+', StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || parts[^1].Length == 0)
            return false;

        NSEventModifierMask modifiers = 0;
        for (int index = 0; index < parts.Length - 1; index++)
        {
            if (!TryParseModifier(parts[index], out NSEventModifierMask modifier))
                return false;

            modifiers |= modifier;
        }

        if (!TryParseKey(parts[^1], out ushort keyCode, out string keyEquivalent))
            return false;

        gesture = new HotkeyGesture(keyCode, modifiers, keyEquivalent);
        return true;
    }

    private static bool TryParseModifier(string text, out NSEventModifierMask modifier)
    {
        modifier = text.ToLowerInvariant() switch
        {
            "cmd" or "command" or "⌘" => NSEventModifierMask.CommandKeyMask,
            "ctrl" or "control" or "⌃" => NSEventModifierMask.ControlKeyMask,
            "alt" or "option" or "opt" or "⌥" => NSEventModifierMask.AlternateKeyMask,
            "shift" or "⇧" => NSEventModifierMask.ShiftKeyMask,
            _ => 0
        };
        return modifier != 0;
    }

    private static bool TryParseKey(
        string text,
        out ushort keyCode,
        out string keyEquivalent)
    {
        keyCode = 0;
        keyEquivalent = string.Empty;

        if (string.Equals(text, "Space", StringComparison.OrdinalIgnoreCase))
        {
            keyCode = SpaceKeyCode;
            keyEquivalent = " ";
            return true;
        }

        if (text.Length != 1)
            return false;

        char key = char.ToUpperInvariant(text[0]);
        if (key is >= 'A' and <= 'Z')
        {
            keyCode = LetterKeyCodes[key - 'A'];
            keyEquivalent = char.ToLowerInvariant(key).ToString();
            return true;
        }

        if (key is >= '0' and <= '9')
        {
            keyCode = DigitKeyCodes[key - '0'];
            keyEquivalent = key.ToString();
            return true;
        }

        return false;
    }

    private static bool TryGetKeyEquivalent(ushort keyCode, out string keyEquivalent)
    {
        if (keyCode == SpaceKeyCode)
        {
            keyEquivalent = " ";
            return true;
        }

        for (int index = 0; index < LetterKeyCodes.Length; index++)
        {
            if (LetterKeyCodes[index] == keyCode)
            {
                keyEquivalent = ((char)('a' + index)).ToString();
                return true;
            }
        }

        for (int index = 0; index < DigitKeyCodes.Length; index++)
        {
            if (DigitKeyCodes[index] == keyCode)
            {
                keyEquivalent = ((char)('0' + index)).ToString();
                return true;
            }
        }

        keyEquivalent = string.Empty;
        return false;
    }
}

internal sealed class HotkeySettings
{
    public const string DefaultInsertIntoQueue = "Q";
    public const string DefaultRemoveFromQueue = "W";

    private readonly Action<string, string>? _persist;

    public HotkeySettings(
        string? insertIntoQueue,
        string? removeFromQueue,
        Action<string, string>? persist = null)
    {
        _persist = persist;
        InsertIntoQueue = ParseOrDefault(insertIntoQueue, DefaultInsertIntoQueue);
        RemoveFromQueue = ParseOrDefault(removeFromQueue, DefaultRemoveFromQueue);
    }

    public static HotkeySettings Default { get; } = new(
        DefaultInsertIntoQueue,
        DefaultRemoveFromQueue);

    public event EventHandler? Changed;

    public HotkeyGesture InsertIntoQueue { get; private set; }

    public HotkeyGesture RemoveFromQueue { get; private set; }

    public HotkeyAction? Resolve(ushort keyCode, NSEventModifierMask modifierFlags)
    {
        if (InsertIntoQueue.Matches(keyCode, modifierFlags))
            return HotkeyAction.InsertIntoQueue;
        if (RemoveFromQueue.Matches(keyCode, modifierFlags))
            return HotkeyAction.RemoveFromQueue;
        return null;
    }

    public void Rebind(HotkeyAction action, HotkeyGesture gesture)
    {
        switch (action)
        {
            case HotkeyAction.InsertIntoQueue:
                if (InsertIntoQueue == gesture)
                    return;

                if (RemoveFromQueue == gesture)
                    RemoveFromQueue = InsertIntoQueue;
                InsertIntoQueue = gesture;
                break;

            case HotkeyAction.RemoveFromQueue:
                if (RemoveFromQueue == gesture)
                    return;

                if (InsertIntoQueue == gesture)
                    InsertIntoQueue = RemoveFromQueue;
                RemoveFromQueue = gesture;
                break;

            default:
                return;
        }

        _persist?.Invoke(InsertIntoQueue.Text, RemoveFromQueue.Text);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static HotkeyGesture ParseOrDefault(string? text, string defaultText)
    {
        if (HotkeyGesture.TryParse(text, out HotkeyGesture gesture))
            return gesture;

        HotkeyGesture.TryParse(defaultText, out gesture);
        return gesture;
    }
}
