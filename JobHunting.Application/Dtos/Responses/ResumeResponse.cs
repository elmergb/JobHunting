namespace JobHunting.Application.Dtos.Responses;

public record ResumeResponse(
    Guid Id,
    string FileName,
    string ContentType,
    long FileSizeBytes,
    DateTime UploadedAt,
    string? Label,
    bool IsDefault);
