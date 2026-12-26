using System.Security.Cryptography;
using System.Text.Json;

namespace Nanavar.Core;

public sealed class LibraryStore(string directory)
{
    private string StateFile => Path.Combine(directory, "library.dat");
    public string Manifest(Guid id) => Path.Combine(directory, $"{id:N}.manifest.json");
    internal string Checkpoint(Guid id) => Path.Combine(directory, $"{id:N}.resume");

    public Library Load()
    {
        Directory.CreateDirectory(directory);
        var state = File.Exists(StateFile) ? Read<Library>(StateFile) : new Library();
        state.Recover();
        return state;
    }

    public void Save(Library library) => Save(StateFile, library);

    public void Forget(Transfer job)
    {
        if (!job.Upload) File.Delete(job.PartialPath);
        File.Delete(Manifest(job.Id));
        File.Delete(Checkpoint(job.Id));
    }

    internal static void Save<T>(string path, T data)
    {
        var payload = JsonSerializer.SerializeToUtf8Bytes(data);
        File.WriteAllBytes(path + ".tmp", ProtectedData.Protect(payload, null, DataProtectionScope.CurrentUser));
        File.Move(path + ".tmp", path, overwrite: true);
    }

    internal static T Read<T>(string path) => JsonSerializer.Deserialize<T>(
        ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser)) ?? throw new InvalidDataException();
}
