using JobHunting.Application.Services.Interface;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JobHunting.Controllers;

[ApiController]
[Authorize]
[Route("api/resume")]
[Produces("application/json")]
public class ResumeController : ControllerBase
{
    private const int MaxFileSize = 5 * 1024 * 1024;
    private readonly IResumeService _service;

    public ResumeController(IResumeService service) => _service = service;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        (await _service.GetAllAsync(ct)).ToActionResult(this);

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct) =>
        (await _service.GetByIdAsync(id, ct)).ToActionResult(this);

    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] IFormFile? file, [FromForm] string? label, CancellationToken ct)
    {
        var bytes = await ReadFileAsync(file, ct);
        if (bytes.Result != null) return bytes.Result;
        var result = await _service.UploadAsync(file!.FileName, file.ContentType, bytes.Data!, label, ct);
        return result.IsSuccess ? CreatedAtAction(nameof(GetById), new { id = result.Value!.Id }, result.Value) : result.ToActionResult(this);
    }

    [HttpPut("{id:guid}")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Replace(Guid id, [FromForm] IFormFile? file, CancellationToken ct)
    {
        var bytes = await ReadFileAsync(file, ct);
        if (bytes.Result != null) return bytes.Result;
        return (await _service.ReplaceAsync(id, file!.FileName, file.ContentType, bytes.Data!, ct)).ToActionResult(this);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        (await _service.DeleteAsync(id, ct)).ToActionResult(this);

    [HttpPatch("{id:guid}/default")]
    public async Task<IActionResult> SetDefault(Guid id, CancellationToken ct) =>
        (await _service.SetDefaultAsync(id, ct)).ToActionResult(this);

    [HttpGet("{id:guid}/download")]
    public async Task<IActionResult> Download(Guid id, CancellationToken ct)
    {
        var result = await _service.DownloadAsync(id, ct);
        if (!result.IsSuccess) return result.ToActionResult(this);
        return File(result.Value!.Contents, result.Value.ContentType, result.Value.FileName);
    }

    private async Task<(byte[]? Data, IActionResult? Result)> ReadFileAsync(IFormFile? file, CancellationToken ct)
    {
        if (file == null || file.Length == 0) return (null, BadRequest(new { type = "Invalid", message = "A non-empty file is required" }));
        if (file.Length > MaxFileSize) return (null, StatusCode(413, new { type = "Invalid", message = "File exceeds 5 MB" }));
        await using var stream = file.OpenReadStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await stream.ReadAsync(chunk, ct)) > 0)
        {
            if (buffer.Length + read > MaxFileSize) return (null, StatusCode(413, new { type = "Invalid", message = "File exceeds 5 MB" }));
            await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
        }
        return (buffer.ToArray(), null);
    }
}
