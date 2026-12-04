using JobHunting.Domain.Primatives;
using System;
using System.Collections.Generic;
using System.Text;
using ApplicationId = JobHunting.Domain.Primatives.ApplicationId;

namespace JobHunting.Domain.Entities
{
    public class Document : AggregateRoot<DocumentId>
    {
        public string UserId { get; private set; }
        public ApplicationId? ApplicationId { get; private set; }
        public DocumentType Type { get; private set; }
        public string FileName { get; private set; }
        public string StoragePath { get; private set; }
        public string? ParsedText { get; private set; }
        public bool IsMasterVersion { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public string? ContentType { get; private set; }
        public long? FileSizeBytes { get; private set; }
        public string? Label { get; private set; }
        public DateTime? UploadedAt { get; private set; }

        private Document() { }

        public static Document Create(string userId, string fileName, string storagePath, DocumentType type, bool isMaster = false)
        {
            return new Document
            {
                Id = DocumentId.New(),
                UserId = userId,
                FileName = fileName,
                StoragePath = storagePath,
                Type = type,
                IsMasterVersion = isMaster,
                CreatedAt = DateTime.UtcNow
            };
        }

        public static Document CreateResume(string userId, string fileName, string storagePath, string contentType, long fileSizeBytes, string? label, bool isDefault)
        {
            var document = Create(userId, fileName, storagePath, DocumentType.Resume, isDefault);
            document.ContentType = contentType;
            document.FileSizeBytes = fileSizeBytes;
            document.Label = label;
            document.UploadedAt = document.CreatedAt;
            return document;
        }

        public void ReplaceResume(string fileName, string storagePath, string contentType, long fileSizeBytes)
        {
            if (Type != DocumentType.Resume) throw new InvalidOperationException("Document is not a resume.");
            FileName = fileName;
            StoragePath = storagePath;
            ContentType = contentType;
            FileSizeBytes = fileSizeBytes;
            UploadedAt = DateTime.UtcNow;
        }

        public void SetDefaultResume(bool isDefault)
        {
            if (Type != DocumentType.Resume) throw new InvalidOperationException("Document is not a resume.");
            IsMasterVersion = isDefault;
        }
    }

    public enum DocumentType
    {
        Resume,
        CoverLetter,
        OfferLetter,
        Other
    }
}
