using JobHunting.Application.Common;
using JobHunting.Application.Dtos.Responses;
using JobHunting.Application.Services.Interface;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using System.IO.Compression;

namespace JobHunting.Application.Services.Service;

public class ResumeService : IResumeService
{
    public const int MaxFileSize = 5 * 1024 * 1024;
    private const string PdfType = "application/pdf";
    private const string DocxType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    private readonly IDocumentRepository _documents;
    private readonly IResumeFileStore _files;
    private readonly ICurrentUserService _currentUser;

    public ResumeService(IDocumentRepository documents, IResumeFileStore files, ICurrentUserService currentUser)
    {
        _documents = documents;
        _files = files;
        _currentUser = currentUser;
    }

    public async Task<Result<IReadOnlyList<ResumeResponse>>> GetAllAsync(CancellationToken ct = default)
    {
        if (_currentUser.UserId is not { } userId) return Result<IReadOnlyList<ResumeResponse>>.Failure(Error.Unauthorized("Not authenticated"));
        var documents = await _documents.GetByUserIdAsync(userId, ct);
        return Result<IReadOnlyList<ResumeResponse>>.Success(documents.Where(d => d.Type == DocumentType.Resume).Select(Map).ToList());
    }

    public async Task<Result<ResumeResponse>> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var document = await OwnedResumeAsync(id, ct);
        return document == null ? Result<ResumeResponse>.Failure(Error.NotFound("Resume not found")) : Result<ResumeResponse>.Success(Map(document));
    }

    public async Task<Result<ResumeResponse>> UploadAsync(string fileName, string contentType, byte[] contents, string? label, CancellationToken ct = default)
    {
        if (_currentUser.UserId is not { } userId) return Result<ResumeResponse>.Failure(Error.Unauthorized("Not authenticated"));
        var validation = Validate(fileName, contentType, contents, label);
        if (validation != null) return Result<ResumeResponse>.Failure(validation);
        var key = await _files.SaveAsync(contents, ct);
        try
        {
            var document = Document.CreateResume(userId, Path.GetFileName(fileName), key, contentType, contents.LongLength, label?.Trim(), false);
            await _documents.AddResumeAsync(document, ct);
            return Result<ResumeResponse>.Success(Map(document));
        }
        catch
        {
            await _files.DeleteAsync(key, ct);
            throw;
        }
    }

    public async Task<Result<ResumeResponse>> ReplaceAsync(Guid id, string fileName, string contentType, byte[] contents, CancellationToken ct = default)
    {
        var document = await OwnedResumeAsync(id, ct);
        if (document == null) return Result<ResumeResponse>.Failure(Error.NotFound("Resume not found"));
        var validation = Validate(fileName, contentType, contents, null);
        if (validation != null) return Result<ResumeResponse>.Failure(validation);
        var key = await _files.SaveAsync(contents, ct);
        var oldKey = document.StoragePath;
        try
        {
            document.ReplaceResume(Path.GetFileName(fileName), key, contentType, contents.LongLength);
            await _documents.UpdateAsync(document, ct);
        }
        catch
        {
            await _files.DeleteAsync(key, ct);
            throw;
        }
        await _files.DeleteAsync(oldKey, ct);
        return Result<ResumeResponse>.Success(Map(document));
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var document = await OwnedResumeAsync(id, ct);
        if (document == null) return Result.Failure(Error.NotFound("Resume not found"));
        await _documents.DeleteResumeAsync(document, ct);
        await _files.DeleteAsync(document.StoragePath, ct);
        return Result.Success();
    }

    public async Task<Result> SetDefaultAsync(Guid id, CancellationToken ct = default)
    {
        var document = await OwnedResumeAsync(id, ct);
        if (document == null) return Result.Failure(Error.NotFound("Resume not found"));
        await _documents.SetDefaultResumeAsync(document.UserId, document.Id, ct);
        return Result.Success();
    }

    public async Task<Result<ResumeFileResponse>> DownloadAsync(Guid id, CancellationToken ct = default)
    {
        var document = await OwnedResumeAsync(id, ct);
        if (document == null) return Result<ResumeFileResponse>.Failure(Error.NotFound("Resume not found"));
        var bytes = await _files.ReadAsync(document.StoragePath, ct);
        if (bytes == null) return Result<ResumeFileResponse>.Failure(Error.NotFound("Resume file not found"));
        return Result<ResumeFileResponse>.Success(new ResumeFileResponse(bytes, ResolveContentType(document), document.FileName));
    }

    private Task<Document?> OwnedResumeAsync(Guid id, CancellationToken ct) =>
        _currentUser.UserId is { } userId ? _documents.GetResumeAsync(userId, new DocumentId(id), ct) : Task.FromResult<Document?>(null);

    private static ResumeResponse Map(Document document) => new(
        document.Id.Value, document.FileName, ResolveContentType(document), document.FileSizeBytes ?? 0,
        document.UploadedAt ?? document.CreatedAt, document.Label, document.IsMasterVersion);

    private static string ResolveContentType(Document document) => document.ContentType ??
        (document.FileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase) ? DocxType : PdfType);

    private static Error? Validate(string fileName, string contentType, byte[] contents, string? label)
    {
        if (contents.Length == 0) return Error.Invalid("A non-empty file is required");
        if (contents.Length > MaxFileSize) return Error.Invalid("File exceeds 5 MB", "file_too_large");
        if (string.IsNullOrWhiteSpace(fileName) || fileName is "." or ".." || fileName.Contains('/') || fileName.Contains('\\') || fileName.Length > 260)
            return Error.Invalid("Invalid file name");
        if (label?.Trim().Length > 60) return Error.Invalid("Label cannot exceed 60 characters");
        if (contentType == PdfType && fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) &&
            contents.AsSpan().StartsWith("%PDF-"u8)) return null;
        if (contentType == DocxType && fileName.EndsWith(".docx", StringComparison.OrdinalIgnoreCase))
        {
            try
            {
                using var stream = new MemoryStream(contents);
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
                if (archive.GetEntry("[Content_Types].xml") != null && archive.GetEntry("word/document.xml") != null) return null;
            }
            catch (InvalidDataException) { }
        }
        return Error.Invalid("Only valid PDF or DOCX files are allowed");
    }
}
