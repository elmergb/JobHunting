using JobHunting.Domain.Entities;
using JobHunting.Domain.Primatives;
using JobHunting.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using System.Data;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Infrastructure.Persistence.Repositories;

public class DocumentRepository : BaseRepository<Document, DocumentId>, IDocumentRepository
{
    private readonly AppDbContext _db;

    public DocumentRepository(AppDbContext context) : base(context) => _db = context;

    public async Task<IReadOnlyList<Document>> GetByUserIdAsync(string userId, CancellationToken ct = default) =>
        await _db.Documents.AsNoTracking().Where(d => d.UserId == userId)
            .OrderByDescending(d => d.CreatedAt).ToListAsync(ct);

    public async Task<IReadOnlyList<Document>> GetByApplicationIdAsync(ApplicationId applicationId, CancellationToken ct = default) =>
        await _db.Documents.AsNoTracking().Where(d => d.ApplicationId == applicationId).ToListAsync(ct);

    public Task<Document?> GetMasterAsync(string userId, DocumentType type, CancellationToken ct = default) =>
        _db.Documents.AsNoTracking().FirstOrDefaultAsync(d => d.UserId == userId && d.Type == type && d.IsMasterVersion, ct);

    public Task<Document?> GetResumeAsync(string userId, DocumentId id, CancellationToken ct = default) =>
        _db.Documents.FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId && d.Type == DocumentType.Resume, ct);

    public async Task AddResumeAsync(Document document, CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var exists = await _db.Documents.AnyAsync(d => d.UserId == document.UserId && d.Type == DocumentType.Resume, ct);
        document.SetDefaultResume(!exists);
        _db.Documents.Add(document);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task SetDefaultResumeAsync(string userId, DocumentId id, CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        var resumes = await _db.Documents.Where(d => d.UserId == userId && d.Type == DocumentType.Resume).ToListAsync(ct);
        foreach (var resume in resumes) resume.SetDefaultResume(resume.Id == id);
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task DeleteResumeAsync(Document document, CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        _db.Documents.Remove(document);
        if (document.IsMasterVersion)
        {
            var next = await _db.Documents.Where(d => d.UserId == document.UserId && d.Type == DocumentType.Resume && d.Id != document.Id)
                .OrderByDescending(d => d.CreatedAt).FirstOrDefaultAsync(ct);
            next?.SetDefaultResume(true);
        }
        await _db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
