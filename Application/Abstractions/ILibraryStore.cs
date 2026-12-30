using SoundBar.Domain.Library;

namespace SoundBar.Application.Abstractions;

public interface ILibraryStore
{
    LibraryDocument Load();

    void Save(LibraryDocument document);
}
