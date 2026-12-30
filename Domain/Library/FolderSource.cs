namespace SoundBar.Domain.Library;

public sealed record FolderSource(string Id, string Path)
{
    public string DisplayName
    {
        get
        {
            string trimmed = Path.TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
            string name = System.IO.Path.GetFileName(trimmed);
            return string.IsNullOrWhiteSpace(name) ? Path : name;
        }
    }
}
