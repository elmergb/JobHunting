using JobHunting.Application.Services.Interface;
using JobHunting.Application.Services.Service;
using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using System.Linq.Expressions;
using System.Text;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Tests;

public class ResumeServiceTests
{
    private static readonly byte[] Pdf = Encoding.ASCII.GetBytes("%PDF-1.4\nexample");

    [Fact]
    public async Task FirstUploadIsDefaultAndSecondIsNot()
    {
        var (service, _, _) = Create("user-1");
        var first = await service.UploadAsync("first.pdf", "application/pdf", Pdf, "  Main  ");
        var second = await service.UploadAsync("second.pdf", "application/pdf", Pdf, null);

        Assert.True(first.IsSuccess);
        Assert.True(first.Value!.IsDefault);
        Assert.Equal("Main", first.Value.Label);
        Assert.False(second.Value!.IsDefault);
        Assert.Equal(2, (await service.GetAllAsync()).Value!.Count);
    }

    [Fact]
    public async Task InvalidFileAndLongLabelAreRejected()
    {
        var (service, _, _) = Create("user-1");
        Assert.True((await service.UploadAsync("resume.pdf", "application/pdf", Encoding.ASCII.GetBytes("fake"), null)).IsFailure);
        Assert.True((await service.UploadAsync("resume.pdf", "application/pdf", Pdf, new string('x', 61))).IsFailure);
        Assert.True((await service.UploadAsync("resume.pdf", "application/pdf", new byte[ResumeService.MaxFileSize + 1], null)).IsFailure);
    }

    [Fact]
    public async Task AnotherUserCannotReadChangeOrDownloadResume()
    {
        var (owner, repository, files) = Create("owner");
        var id = (await owner.UploadAsync("private.pdf", "application/pdf", Pdf, null)).Value!.Id;
        var other = new ResumeService(repository, files, new CurrentUser("other"));

        Assert.True((await other.GetByIdAsync(id)).IsFailure);
        Assert.True((await other.ReplaceAsync(id, "new.pdf", "application/pdf", Pdf)).IsFailure);
        Assert.True((await other.SetDefaultAsync(id)).IsFailure);
        Assert.True((await other.DownloadAsync(id)).IsFailure);
        Assert.True((await other.DeleteAsync(id)).IsFailure);
        Assert.Empty((await other.GetAllAsync()).Value!);
        Assert.True((await owner.GetByIdAsync(id)).IsSuccess);
    }

    [Fact]
    public async Task ReplaceAndDefaultSelectionPreserveMetadataAndFile()
    {
        var (service, _, _) = Create("user-1");
        var first = (await service.UploadAsync("first.pdf", "application/pdf", Pdf, "Main")).Value!;
        var second = (await service.UploadAsync("second.pdf", "application/pdf", Pdf, null)).Value!;
        await service.SetDefaultAsync(second.Id);
        var replaced = (await service.ReplaceAsync(second.Id, "new.pdf", "application/pdf", Pdf)).Value!;

        Assert.True(replaced.IsDefault);
        Assert.Equal(second.Id, replaced.Id);
        Assert.Equal("new.pdf", (await service.DownloadAsync(second.Id)).Value!.FileName);
        Assert.False((await service.GetByIdAsync(first.Id)).Value!.IsDefault);
    }

    [Fact]
    public async Task MissingAndUnauthenticatedRequestsFail()
    {
        var (service, repository, files) = Create("user-1");
        Assert.True((await service.GetByIdAsync(Guid.NewGuid())).IsFailure);
        var anonymous = new ResumeService(repository, files, new CurrentUser(null));
        Assert.True((await anonymous.GetAllAsync()).IsFailure);
        Assert.True((await anonymous.UploadAsync("a.pdf", "application/pdf", Pdf, null)).IsFailure);
    }

    private static (ResumeService, FakeDocuments, FakeFiles) Create(string userId)
    {
        var documents = new FakeDocuments();
        var files = new FakeFiles();
        return (new ResumeService(documents, files, new CurrentUser(userId)), documents, files);
    }

    private sealed record CurrentUser(string? UserId) : ICurrentUserService
    {
        public bool IsAuthenticated => UserId != null;
    }

    private sealed class FakeFiles : IResumeFileStore
    {
        private readonly Dictionary<string, byte[]> _files = new();
        public Task<string> SaveAsync(byte[] contents, CancellationToken ct = default)
        {
            var key = Guid.NewGuid().ToString("N");
            _files[key] = contents;
            return Task.FromResult(key);
        }
        public Task<byte[]?> ReadAsync(string storagePath, CancellationToken ct = default) =>
            Task.FromResult(_files.GetValueOrDefault(storagePath));
        public Task DeleteAsync(string storagePath, CancellationToken ct = default)
        {
            _files.Remove(storagePath);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDocuments : IDocumentRepository
    {
        private readonly List<Document> _items = new();
        public Task<Document?> GetResumeAsync(string userId, DocumentId id, CancellationToken ct = default) =>
            Task.FromResult(_items.FirstOrDefault(d => d.Id == id && d.UserId == userId && d.Type == DocumentType.Resume));
        public Task<IReadOnlyList<Document>> GetByUserIdAsync(string userId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Document>>(_items.Where(d => d.UserId == userId).ToList());
        public Task<IReadOnlyList<Document>> GetByApplicationIdAsync(ApplicationId id, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Document>>([]);
        public Task<Document?> GetMasterAsync(string userId, DocumentType type, CancellationToken ct = default) =>
            Task.FromResult(_items.FirstOrDefault(d => d.UserId == userId && d.Type == type && d.IsMasterVersion));
        public Task AddResumeAsync(Document document, CancellationToken ct = default)
        {
            document.SetDefaultResume(!_items.Any(d => d.UserId == document.UserId && d.Type == DocumentType.Resume));
            _items.Add(document);
            return Task.CompletedTask;
        }
        public Task SetDefaultResumeAsync(string userId, DocumentId id, CancellationToken ct = default)
        {
            foreach (var item in _items.Where(d => d.UserId == userId && d.Type == DocumentType.Resume)) item.SetDefaultResume(item.Id == id);
            return Task.CompletedTask;
        }
        public Task DeleteResumeAsync(Document document, CancellationToken ct = default)
        {
            _items.Remove(document);
            return Task.CompletedTask;
        }
        public Task<Document?> GetByIdAsync(DocumentId id, CancellationToken ct = default) => Task.FromResult(_items.FirstOrDefault(d => d.Id == id));
        public Task<IReadOnlyList<Document>> GetAllAsync(Expression<Func<Document, bool>>? predicate = null, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<Document>>(predicate == null ? _items.ToList() : _items.AsQueryable().Where(predicate).ToList());
        public Task<bool> AnyAsync(Expression<Func<Document, bool>> predicate, CancellationToken ct = default) => Task.FromResult(_items.AsQueryable().Any(predicate));
        public Task<int> CountAsync(Expression<Func<Document, bool>>? predicate = null, CancellationToken ct = default) => Task.FromResult(predicate == null ? _items.Count : _items.AsQueryable().Count(predicate));
        public Task AddAsync(Document entity, CancellationToken ct = default) { _items.Add(entity); return Task.CompletedTask; }
        public Task AddRangeAsync(IEnumerable<Document> entities, CancellationToken ct = default) { _items.AddRange(entities); return Task.CompletedTask; }
        public Task UpdateAsync(Document entity, CancellationToken ct = default) => Task.CompletedTask;
        public Task UpdateRangeAsync(IEnumerable<Document> entities, CancellationToken ct = default) => Task.CompletedTask;
        public Task DeleteAsync(DocumentId id, CancellationToken ct = default) { _items.RemoveAll(d => d.Id == id); return Task.CompletedTask; }
        public Task DeleteAsync(Document entity, CancellationToken ct = default) { _items.Remove(entity); return Task.CompletedTask; }
        public Task DeleteRangeAsync(IEnumerable<Document> entities, CancellationToken ct = default) { foreach (var e in entities) _items.Remove(e); return Task.CompletedTask; }
        public Task<bool> ExistsAsync(DocumentId id, CancellationToken ct = default) => Task.FromResult(_items.Any(d => d.Id == id));
    }
}
