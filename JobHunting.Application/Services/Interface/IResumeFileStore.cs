namespace JobHunting.Application.Services.Interface;

public interface IResumeFileStore
{
    Task<string> SaveAsync(byte[] contents, CancellationToken ct = default);
    Task<byte[]?> ReadAsync(string storagePath, CancellationToken ct = default);
    Task DeleteAsync(string storagePath, CancellationToken ct = default);
}
