using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Server.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace EnglishFlash.Infrastructure.Server.Persistence;

public sealed class AppDbContext : IdentityDbContext<AppUser, IdentityRole<Guid>, Guid>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Deck> Decks => Set<Deck>();
    public DbSet<Card> Cards => Set<Card>();
    public DbSet<ReviewLog> ReviewLogs => Set<ReviewLog>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(entity =>
        {
            entity.Property(u => u.DisplayName).HasMaxLength(100).IsRequired();
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("refresh_tokens");
            entity.HasKey(rt => rt.Id);
            entity.Property(rt => rt.TokenHash).HasMaxLength(128).IsRequired();
            entity.Property(rt => rt.ReplacedByTokenHash).HasMaxLength(128);
            entity.HasIndex(rt => rt.TokenHash).IsUnique();
            entity.HasIndex(rt => rt.UserId);

            entity.HasOne(rt => rt.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Deck>(entity =>
        {
            entity.ToTable("decks");
            entity.HasKey(d => d.Id);
            entity.Property(d => d.Name).HasMaxLength(100).IsRequired();
            entity.Property(d => d.Description).HasMaxLength(500);
            entity.HasIndex(d => d.UserId);
            entity.HasIndex(d => d.UpdatedAt);

            // Global query filter: tự động ẩn bản ghi Soft Delete (sync dùng IgnoreQueryFilters)
            entity.HasQueryFilter(d => !d.IsDeleted);
        });

        builder.Entity<Card>(entity =>
        {
            entity.ToTable("cards");
            entity.HasKey(c => c.Id);
            entity.Property(c => c.FrontText).HasMaxLength(200).IsRequired();
            entity.Property(c => c.BackText).HasMaxLength(500).IsRequired();
            entity.Property(c => c.Phonetic).HasMaxLength(100);
            entity.Property(c => c.ExampleSentence).HasMaxLength(500);
            entity.Property(c => c.Notes).HasMaxLength(1000);
            entity.HasIndex(c => c.DeckId);
            entity.HasIndex(c => c.NextReviewAt);
            entity.HasIndex(c => c.UpdatedAt);

            entity.HasOne(c => c.Deck)
                .WithMany(d => d.Cards)
                .HasForeignKey(c => c.DeckId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(c => !c.IsDeleted);
        });

        builder.Entity<ReviewLog>(entity =>
        {
            entity.ToTable("review_logs");
            entity.HasKey(r => r.Id);
            entity.HasIndex(r => r.CardId);
            entity.HasIndex(r => r.UserId);
            entity.HasIndex(r => r.ReviewedAt);

            entity.HasOne(r => r.Card)
                .WithMany(c => c.ReviewLogs)
                .HasForeignKey(r => r.CardId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasQueryFilter(r => !r.IsDeleted);
        });
    }
}
