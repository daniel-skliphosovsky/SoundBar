using SoundBar.Domain.Playback;
using SoundBar.Presentation.Shared;
using UniformTypeIdentifiers;

namespace SoundBar.Presentation.Services;

internal sealed class AudioFilePicker
{
    public string[] PickFiles()
    {
        NSOpenPanel panel = NSOpenPanel.OpenPanel;
        panel.Title = UiText.OpenPanelTitle;
        panel.Message = UiText.OpenPanelMessage;
        panel.Prompt = UiText.OpenPanelPrompt;
        panel.CanChooseFiles = true;
        panel.CanChooseDirectories = false;
        panel.AllowsMultipleSelection = true;
        panel.AllowsOtherFileTypes = true;
        panel.AllowedContentTypes = BuildContentTypes();

        if (panel.RunModal() != (nint)NSModalResponse.OK)
            return Array.Empty<string>();

        return panel.Urls
            ?.Select(url => url.Path)
            .OfType<string>()
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToArray()
            ?? Array.Empty<string>();
    }

    public string? PickFolder()
    {
        NSOpenPanel panel = NSOpenPanel.OpenPanel;
        panel.Title = UiText.FolderPanelTitle;
        panel.Message = UiText.FolderPanelMessage;
        panel.Prompt = UiText.FolderPanelPrompt;
        panel.CanChooseFiles = false;
        panel.CanChooseDirectories = true;
        panel.AllowsMultipleSelection = false;
        panel.CanCreateDirectories = false;

        if (panel.RunModal() != (nint)NSModalResponse.OK)
            return null;

        string? path = panel.Url?.Path;
        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    private static UTType[] BuildContentTypes()
    {
        List<UTType> contentTypes = new() { UTTypes.Audio };

        foreach (string extension in AudioFileFormats.Extensions)
        {
            UTType? type = UTType.CreateFromExtension(extension);
            if (type is null || contentTypes.Any(existing => existing.Identifier == type.Identifier))
                continue;

            contentTypes.Add(type);
        }

        return contentTypes.ToArray();
    }
}
