using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Responses;

namespace JobHunting.Application.Services.Interface;

public record ResumeFileResponse(byte[] Contents, string ContentType, string FileName);

public interface IResumeService
{
    Task<Result<IReadOnlyList<ResumeResponse>>> GetAllAsync(CancellationToken ct = default);
    Task<Result<ResumeResponse>> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task<Result<ResumeResponse>> UploadAsync(string fileName, string contentType, byte[] contents, string? label, CancellationToken ct = default);
    Task<Result<ResumeResponse>> ReplaceAsync(Guid id, string fileName, string contentType, byte[] contents, CancellationToken ct = default);
    Task<Result> DeleteAsync(Guid id, CancellationToken ct = default);
    Task<Result> SetDefaultAsync(Guid id, CancellationToken ct = default);
    Task<Result<ResumeFileResponse>> DownloadAsync(Guid id, CancellationToken ct = default);
}
