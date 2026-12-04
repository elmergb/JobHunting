using JobHunting.Application.Services.Interface;

namespace JobHunting.Infrastructure.Storage;

public class LocalResumeFileStore : IResumeFileStore
{
    private readonly string _root;

    public LocalResumeFileStore(string root)
    {
        _root = Path.GetFullPath(root);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(byte[] contents, CancellationToken ct = default)
    {
        var key = Guid.NewGuid().ToString("N");
        var path = Path.Combine(_root, key);
        await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        await stream.WriteAsync(contents, ct);
        return key;
    }

    public async Task<byte[]?> ReadAsync(string storagePath, CancellationToken ct = default)
    {
        var path = GetSafePath(storagePath);
        return path != null && File.Exists(path) ? await File.ReadAllBytesAsync(path, ct) : null;
    }

    public Task DeleteAsync(string storagePath, CancellationToken ct = default)
    {
        var path = GetSafePath(storagePath);
        if (path != null && File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string? GetSafePath(string key) =>
        Guid.TryParseExact(key, "N", out _) ? Path.Combine(_root, key) : null;
}
