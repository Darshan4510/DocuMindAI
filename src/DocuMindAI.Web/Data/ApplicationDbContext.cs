
using DocuMindAI.Web.Models.Entities;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DocuMindAI.Web.Data;

public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentChunk> DocumentChunks => Set<DocumentChunk>();

    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    public DbSet<ConversationDocument> ConversationDocuments
        => Set<ConversationDocument>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Document>(entity =>
        {
            entity.Property(d => d.UploadedAt).HasConversion<long>();
            entity.Property(d => d.ProcessedAt).HasConversion<long?>();

            entity.HasIndex(d => new { d.UserId, d.UploadedAt });
            entity.HasIndex(d => new { d.UserId, d.ProcessingStatus });

            entity.HasOne(d => d.User)
                .WithMany(u => u.Documents)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(d => d.Chunks)
                .WithOne(c => c.Document)
                .HasForeignKey(c => c.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentChunk>(entity =>
        {
            entity.Property(c => c.CreatedAt).HasConversion<long>();

            entity.HasIndex(c => new { c.DocumentId, c.ChunkIndex })
                .IsUnique();
        });

        builder.Entity<ChatConversation>(entity =>
        {
            entity.Property(c => c.CreatedAt).HasConversion<long>();
            entity.Property(c => c.UpdatedAt).HasConversion<long>();

            entity.HasIndex(c => new { c.UserId, c.UpdatedAt });

            entity.HasOne(c => c.User)
                .WithMany(u => u.Conversations)
                .HasForeignKey(c => c.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(c => c.Messages)
                .WithOne(m => m.Conversation)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(c => c.ConversationDocuments)
                .WithOne(cd => cd.Conversation)
                .HasForeignKey(cd => cd.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ChatMessage>(entity =>
        {
            entity.Property(m => m.CreatedAt).HasConversion<long>();

            entity.HasIndex(m => new { m.ConversationId, m.CreatedAt });
        });

        builder.Entity<ConversationDocument>(entity =>
        {
            entity.HasKey(cd => new
            {
                cd.ConversationId,
                cd.DocumentId
            });

            entity.HasOne(cd => cd.Conversation)
                .WithMany(c => c.ConversationDocuments)
                .HasForeignKey(cd => cd.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(cd => cd.Document)
                .WithMany(d => d.ConversationDocuments)
                .HasForeignKey(cd => cd.DocumentId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(cd => cd.DocumentId);
        });
    }
}
