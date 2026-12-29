using SoundBar.Presentation.Shared;
using UniformTypeIdentifiers;

namespace SoundBar.Presentation.Services;

internal sealed class AudioFilePicker
{
    private static readonly string[] SupportedExtensions =
    {
        "mp3", "wav", "m4a", "aac", "flac", "aiff", "aif", "ogg", "oga", "opus"
    };

    public string? PickFile()
    {
        NSOpenPanel panel = NSOpenPanel.OpenPanel;
        panel.Title = UiText.OpenPanelTitle;
        panel.Message = UiText.OpenPanelMessage;
        panel.Prompt = UiText.OpenPanelPrompt;
        panel.CanChooseFiles = true;
        panel.CanChooseDirectories = false;
        panel.AllowsMultipleSelection = false;
        panel.AllowsOtherFileTypes = true;
        panel.AllowedContentTypes = BuildContentTypes();

        return panel.RunModal() == (nint)NSModalResponse.OK
            ? panel.Url?.Path
            : null;
    }

    private static UTType[] BuildContentTypes()
    {
        List<UTType> contentTypes = new() { UTTypes.Audio };

        foreach (string extension in SupportedExtensions)
        {
            UTType? type = UTType.CreateFromExtension(extension);
            if (type is null || contentTypes.Any(existing => existing.Identifier == type.Identifier))
                continue;

            contentTypes.Add(type);
        }

        return contentTypes.ToArray();
    }
}
