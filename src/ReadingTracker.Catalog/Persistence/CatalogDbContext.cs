using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ReadingTracker.Catalog.Books;

namespace ReadingTracker.Catalog.Persistence;

/// <summary>
/// Catalog's slice of the shared Postgres instance. Per ADR-0004 every service owns its own
/// schema and never reads another service's tables.
/// </summary>
public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string Schema = "catalog";

    /// <summary>Arbitrary but fixed, like the migrations' own key (CatalogSchema), and not the same as any service's.</summary>
    private const long NewBooksLockKey = 8_233_071_101;

    public DbSet<Book> Books => Set<Book>();

    /// <summary>
    /// Waits for its turn to store new Books, which lasts until the transaction ends. What is looked
    /// up in the turn stays true while it lasts, so a Book found missing can be stored without
    /// another request storing it first. Without turns, two requests storing the same Books each
    /// waited for the other, and Postgres ended one of them as a deadlock (#325).
    /// </summary>
    public async Task<IDbContextTransaction> TakeTurnStoringBooksAsync(CancellationToken cancellationToken)
    {
        var turn = await Database.BeginTransactionAsync(cancellationToken);

        try
        {
            await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock({NewBooksLockKey})", cancellationToken);
        }
        catch
        {
            await turn.DisposeAsync();
            throw;
        }

        return turn;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Book>(book =>
        {
            book.HasKey(entity => entity.Id);

            book.Property(entity => entity.Title).IsRequired();

            // Stored by name so adding a source later needs no migration.
            book.Property(entity => entity.Source).HasConversion<string>().IsRequired();

            // One Book per ISBN: this is what makes duplicate provider matches collapse,
            // including when two requests race to cache the same title.
            book.HasIndex(entity => entity.Isbn)
                .IsUnique()
                .HasFilter(@"""Isbn"" IS NOT NULL");

            // How editions are told apart when a provider reports no ISBN.
            book.HasIndex(entity => new { entity.Source, entity.ExternalId });
        });
    }
}
