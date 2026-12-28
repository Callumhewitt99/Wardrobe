using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wardrobe.Application.Contracts;
using Wardrobe.Application.Security;
using Wardrobe.Core.Entities;

namespace Wardrobe.Infrastructure.Persistence;

public sealed class WardrobeDbContext(
    DbContextOptions<WardrobeDbContext> options,
    ICurrentOwner currentOwner,
    TimeProvider timeProvider) : DbContext(options)
{
    private int identityWriteDepth;
    private Guid? ActiveOwnerId => currentOwner.OwnerId;

    public DbSet<Owner> Owners => Set<Owner>();
    public DbSet<OwnerSession> OwnerSessions => Set<OwnerSession>();
    public DbSet<ClothingItem> ClothingItems => Set<ClothingItem>();
    public DbSet<ClothingImage> ClothingImages => Set<ClothingImage>();
    public DbSet<ProcessingJob> ProcessingJobs => Set<ProcessingJob>();
    public DbSet<ClothingSuggestion> ClothingSuggestions => Set<ClothingSuggestion>();
    public DbSet<UploadAttempt> UploadAttempts => Set<UploadAttempt>();
    public DbSet<ProviderCallRecord> ProviderCalls => Set<ProviderCallRecord>();
    public DbSet<Outfit> Outfits => Set<Outfit>();
    public DbSet<OutfitItem> OutfitItems => Set<OutfitItem>();
    public DbSet<WearEvent> WearEvents => Set<WearEvent>();
    public DbSet<WearEventItem> WearEventItems => Set<WearEventItem>();
    public DbSet<Trip> Trips => Set<Trip>();
    public DbSet<TripDay> TripDays => Set<TripDay>();
    public DbSet<TripDayOutfit> TripDayOutfits => Set<TripDayOutfit>();
    public DbSet<TripDayOutfitItem> TripDayOutfitItems => Set<TripDayOutfitItem>();
    public DbSet<PackingEntry> PackingEntries => Set<PackingEntry>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        var owner = model.Entity<Owner>();
        owner.ToTable("Owners", table => table.HasCheckConstraint("CK_Owners_Singleton", "\"SingletonKey\" = 1"));
        owner.HasKey(row => row.Id);
        owner.HasIndex(row => row.SingletonKey).IsUnique();
        owner.HasQueryFilter(row => row.Id == ActiveOwnerId);
        owner.Property(row => row.DisplayName).HasMaxLength(100);
        owner.Property(row => row.PasswordHash).HasMaxLength(512);
        owner.Property(row => row.TimeZoneId).HasMaxLength(100);
        owner.Property(row => row.CurrencyCode).HasMaxLength(3);
        owner.Property(row => row.PreferredColours).HasConversion(EnumListConversion<Colour>.Converter)
            .Metadata.SetValueComparer(EnumListConversion<Colour>.Comparer);
        owner.Property(row => row.DislikedColours).HasConversion(EnumListConversion<Colour>.Converter)
            .Metadata.SetValueComparer(EnumListConversion<Colour>.Comparer);

        var session = Owned<OwnerSession>(model, "OwnerSessions");
        session.HasIndex(row => row.ExpiresUtc);
        session.ToTable(table => table.HasCheckConstraint("CK_OwnerSessions_Expiry", "\"ExpiresUtc\" > \"CreatedUtc\""));

        var clothing = Owned<ClothingItem>(model, "ClothingItems");
        clothing.Property(row => row.Name).HasMaxLength(160);
        clothing.Property(row => row.Subcategory).HasMaxLength(100);
        clothing.Property(row => row.Brand).HasMaxLength(100);
        clothing.Property(row => row.SizeLabel).HasMaxLength(50);
        clothing.Property(row => row.Material).HasMaxLength(160);
        clothing.Property(row => row.Notes).HasMaxLength(2000);
        clothing.Property(row => row.CurrencyCode).HasMaxLength(3);
        clothing.Property(row => row.IsFavourite).HasDefaultValue(false);
        clothing.Property(row => row.Seasons).HasConversion(EnumListConversion<Season>.Converter)
            .Metadata.SetValueComparer(EnumListConversion<Season>.Comparer);
        clothing.HasIndex(row => new { row.OwnerId, row.ArchivedUtc, row.ReviewState, row.Availability, row.Category });
        clothing.ToTable(table => table.HasCheckConstraint("CK_ClothingItems_Price",
            "(\"PurchasePriceMinor\" IS NULL AND \"CurrencyCode\" IS NULL) OR (\"PurchasePriceMinor\" IS NOT NULL AND \"CurrencyCode\" IS NOT NULL AND \"PurchasePriceMinor\" >= 0 AND length(\"CurrencyCode\") = 3)"));

        var image = Owned<ClothingImage>(model, "ClothingImages");
        image.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        image.HasIndex(row => new { row.ItemId, row.Kind }).IsUnique();
        image.Property(row => row.StorageKey).HasMaxLength(100);
        image.Property(row => row.MimeType).HasMaxLength(50);
        image.Property(row => row.Sha256).HasMaxLength(64);
        image.ToTable(table => table.HasCheckConstraint("CK_ClothingImages_Dimensions",
            "\"Width\" > 0 AND \"Height\" > 0 AND \"ByteCount\" > 0 AND length(\"Sha256\") = 64"));

        var job = Owned<ProcessingJob>(model, "ProcessingJobs");
        job.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        job.HasIndex(row => new { row.Status, row.NextAttemptUtc });
        job.HasIndex(row => new { row.ItemId, row.Operation }).IsUnique();
        job.Property(row => row.ErrorCode).HasMaxLength(100);
        job.Property(row => row.SafeErrorMessage).HasMaxLength(500);
        job.Property(row => row.LeaseToken).IsConcurrencyToken();
        job.Property(row => row.Status).IsConcurrencyToken();
        job.ToTable(table => table.HasCheckConstraint("CK_ProcessingJobs_Attempts",
            "\"AttemptCount\" >= 0 AND \"MaxAttempts\" BETWEEN 1 AND 3 AND \"AttemptCount\" <= \"MaxAttempts\""));

        var upload = Owned<UploadAttempt>(model, "UploadAttempts");
        upload.HasIndex(row => new { row.OwnerId, row.IdempotencyKey }).IsUnique();
        upload.HasIndex(row => row.ExpiresUtc);
        upload.Property(row => row.RequestHash).HasMaxLength(64);
        upload.Property(row => row.LeaseToken).IsConcurrencyToken();
        upload.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        upload.ToTable(table => table.HasCheckConstraint("CK_UploadAttempts_Hash", "length(\"RequestHash\") = 64"));

        var suggestion = Owned<ClothingSuggestion>(model, "ClothingSuggestions");
        suggestion.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        suggestion.Property(row => row.Source).HasMaxLength(80);
        suggestion.Property(row => row.ProviderName).HasMaxLength(80);
        suggestion.Property(row => row.ModelId).HasMaxLength(120);
        suggestion.Property(row => row.SuggestedFieldsJson).HasMaxLength(32768);
        suggestion.Property(row => row.ReviewStatus).IsConcurrencyToken();
        suggestion.HasIndex(row => new { row.OwnerId, row.GenerationId }).IsUnique();
        suggestion.HasIndex(row => new { row.ItemId, row.CreatedUtc });
        suggestion.HasOne<ProcessingJob>().WithMany().HasForeignKey(row => new { row.JobId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        suggestion.ToTable(table => table.HasCheckConstraint("CK_ClothingSuggestions_Schema", "\"SchemaVersion\" > 0"));
        suggestion.ToTable(table => table.HasCheckConstraint("CK_ClothingSuggestions_Version", "\"BaseItemVersion\" > 0"));

        var usage = Owned<ProviderCallRecord>(model, "ProviderCalls");
        usage.Property(row => row.ProviderName).HasMaxLength(80);
        usage.Property(row => row.ModelId).HasMaxLength(120);
        usage.Property(row => row.SafeErrorCode).HasMaxLength(100);
        usage.HasIndex(row => new { row.OwnerId, row.IsExternal, row.CreatedUtc });
        usage.HasOne<ProcessingJob>().WithMany().HasForeignKey(row => new { row.JobId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        usage.ToTable(table => table.HasCheckConstraint("CK_ProviderCalls_Usage",
            "(\"DurationMilliseconds\" IS NULL OR \"DurationMilliseconds\" >= 0) AND (\"InputTokens\" IS NULL OR \"InputTokens\" >= 0) AND (\"OutputTokens\" IS NULL OR \"OutputTokens\" >= 0)"));

        var outfit = Owned<Outfit>(model, "Outfits");
        outfit.Property(row => row.Name).HasMaxLength(160);
        outfit.Property(row => row.Occasion).HasMaxLength(500);
        outfit.Property(row => row.Explanation).HasMaxLength(2000);
        outfit.Property(row => row.Notes).HasMaxLength(2000);

        var outfitItem = Owned<OutfitItem>(model, "OutfitItems", false);
        outfitItem.HasKey(row => new { row.OutfitId, row.ClothingItemId });
        outfitItem.HasOne<Outfit>().WithMany().HasForeignKey(row => new { row.OutfitId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        outfitItem.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ClothingItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        outfitItem.HasIndex(row => new { row.OutfitId, row.Slot }).IsUnique().HasFilter("\"Slot\" <> 'Accessory'");
        outfitItem.ToTable(table => table.HasCheckConstraint("CK_OutfitItems_Order", "\"SortOrder\" >= 0"));

        var wear = Owned<WearEvent>(model, "WearEvents");
        wear.Property(row => row.Notes).HasMaxLength(2000);
        wear.HasIndex(row => new { row.OwnerId, row.WornDate });
        // A later outfit deletion must explicitly clear this optional link, preserving item snapshots.
        wear.HasOne<Outfit>().WithMany().HasForeignKey(row => new { row.OutfitId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);

        var wearItem = Owned<WearEventItem>(model, "WearEventItems", false);
        wearItem.HasKey(row => new { row.WearEventId, row.ClothingItemId });
        wearItem.HasOne<WearEvent>().WithMany().HasForeignKey(row => new { row.WearEventId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        wearItem.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ClothingItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);

        var trip = Owned<Trip>(model, "Trips");
        trip.Property(row => row.Title).HasMaxLength(160);
        trip.Property(row => row.Destination).HasMaxLength(200);
        trip.Property(row => row.TimeZoneId).HasMaxLength(100);
        trip.HasIndex(row => new { row.OwnerId, row.StartDate });
        trip.ToTable(table => table.HasCheckConstraint("CK_Trips_DateRange",
            "julianday(\"EndDate\") - julianday(\"StartDate\") BETWEEN 0 AND 13"));

        var day = Owned<TripDay>(model, "TripDays");
        day.HasOne<Trip>().WithMany().HasForeignKey(row => new { row.TripId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        day.HasIndex(row => new { row.TripId, row.Date }).IsUnique();
        day.Property(row => row.ActivityNotes).HasMaxLength(2000);

        var dayOutfit = Owned<TripDayOutfit>(model, "TripDayOutfits");
        dayOutfit.HasOne<TripDay>().WithMany().HasForeignKey(row => new { row.TripDayId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        dayOutfit.Property(row => row.Label).HasMaxLength(100);
        dayOutfit.Property(row => row.Explanation).HasMaxLength(2000);
        dayOutfit.HasIndex(row => new { row.TripDayId, row.SortOrder }).IsUnique();
        dayOutfit.ToTable(table => table.HasCheckConstraint("CK_TripDayOutfits_Order", "\"SortOrder\" IN (0, 1)"));

        var dayItem = Owned<TripDayOutfitItem>(model, "TripDayOutfitItems", false);
        dayItem.HasKey(row => new { row.TripDayOutfitId, row.ClothingItemId });
        dayItem.HasOne<TripDayOutfit>().WithMany().HasForeignKey(row => new { row.TripDayOutfitId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        dayItem.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ClothingItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        dayItem.HasIndex(row => new { row.TripDayOutfitId, row.Slot }).IsUnique().HasFilter("\"Slot\" <> 'Accessory'");

        var packing = Owned<PackingEntry>(model, "PackingEntries");
        packing.HasOne<Trip>().WithMany().HasForeignKey(row => new { row.TripId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Cascade);
        packing.HasOne<ClothingItem>().WithMany().HasForeignKey(row => new { row.ClothingItemId, row.OwnerId })
            .HasPrincipalKey(row => new { row.Id, row.OwnerId }).OnDelete(DeleteBehavior.Restrict);
        packing.Property(row => row.ManualLabel).HasMaxLength(200);
        packing.HasIndex(row => new { row.TripId, row.ClothingItemId }).IsUnique()
            .HasFilter("\"Source\" = 'Generated'");
        packing.ToTable(table => table.HasCheckConstraint("CK_PackingEntries_Source",
            "(\"Source\" = 'Generated' AND \"ClothingItemId\" IS NOT NULL AND \"ManualLabel\" IS NULL AND \"Quantity\" = 1) OR " +
            "(\"Source\" = 'Manual' AND \"ClothingItemId\" IS NULL AND \"ManualLabel\" IS NOT NULL AND length(trim(\"ManualLabel\")) > 0 AND \"Quantity\" BETWEEN 1 AND 9999)"));

        foreach (var entityType in model.Model.GetEntityTypes())
        {
            var entity = model.Entity(entityType.ClrType);
            if (typeof(IVersionedEntity).IsAssignableFrom(entityType.ClrType))
            {
                entity.Property(nameof(IVersionedEntity.Version)).IsConcurrencyToken();
                entity.ToTable(table => table.HasCheckConstraint($"CK_{entityType.ClrType.Name}_Version", "\"Version\" > 0"));
            }

            foreach (var property in entityType.GetProperties().ToArray())
            {
                if (property.Name.EndsWith("Json", StringComparison.Ordinal) ||
                    property.Name is "Seasons" or "PreferredColours" or "DislikedColours")
                    entity.ToTable(table => table.HasCheckConstraint($"CK_{entityType.ClrType.Name}_{property.Name}_Json",
                        $"json_valid(\"{property.Name}\")"));
                var type = Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType;
                if (type.IsEnum)
                {
                    entity.Property(property.Name).HasConversion<string>().HasMaxLength(30);
                    var allowed = string.Join(", ", Enum.GetNames(type).Select(value => $"'{value}'"));
                    entity.ToTable(table => table.HasCheckConstraint($"CK_{entityType.ClrType.Name}_{property.Name}",
                        $"\"{property.Name}\" IN ({allowed})"));
                }
            }
        }
    }

    private EntityTypeBuilder<T> Owned<T>(ModelBuilder model, string tableName, bool hasId = true)
        where T : class, IOwnedEntity
    {
        var entity = model.Entity<T>();
        entity.ToTable(tableName);
        if (hasId)
        {
            entity.HasKey("Id");
            entity.HasAlternateKey("Id", "OwnerId");
        }
        entity.HasQueryFilter(row => row.OwnerId == ActiveOwnerId);
        entity.HasOne<Owner>().WithMany().HasForeignKey(row => row.OwnerId).OnDelete(DeleteBehavior.Restrict);
        return entity;
    }

    internal IDisposable AllowIdentityWrites()
    {
        identityWriteDepth++;
        return new IdentityWriteScope(this);
    }

    public override int SaveChanges() => throw new NotSupportedException("Use SaveChangesAsync.");
    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw new NotSupportedException("Use SaveChangesAsync.");

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        SaveChangesAsync(true, cancellationToken);

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        PrepareChanges();
        try
        {
            return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }
        catch (DbUpdateConcurrencyException exception)
        {
            long? currentVersion = null;
            var entry = exception.Entries.FirstOrDefault(row => row.Entity is IVersionedEntity);
            if (entry?.Entity is IOwnedEntity owned && owned.OwnerId == ActiveOwnerId)
            {
                var values = await entry.GetDatabaseValuesAsync(cancellationToken);
                currentVersion = values?.GetValue<long>(nameof(IVersionedEntity.Version));
            }
            throw new ConcurrencyConflictException(currentVersion);
        }
    }

    private void PrepareChanges()
    {
        ChangeTracker.DetectChanges();
        var now = timeProvider.GetUtcNow().UtcDateTime;
        foreach (var entry in ChangeTracker.Entries().Where(row =>
                     row.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var identityWrite = identityWriteDepth > 0 && (entry.Entity is Owner or OwnerSession);
            if (entry.Entity is Owner && !identityWrite)
                throw new InvalidOperationException("Owner changes require the local identity service.");
            if (entry.Entity is IOwnedEntity owned)
            {
                if (owned.OwnerId == Guid.Empty || (!identityWrite && owned.OwnerId != ActiveOwnerId))
                    throw new InvalidOperationException("Owner scope is required for writes.");
                if (entry.State != EntityState.Added && entry.Property(nameof(IOwnedEntity.OwnerId)).IsModified)
                    throw new InvalidOperationException("Ownership cannot be changed.");
            }
            if (entry.State == EntityState.Deleted)
            {
                if (entry.Entity is Owner) throw new InvalidOperationException("The owner cannot be deleted.");
                continue;
            }

            if (entry.Entity is IVersionedEntity versioned)
                versioned.Version = entry.State == EntityState.Added ? 1 :
                    checked(entry.OriginalValues.GetValue<long>(nameof(IVersionedEntity.Version)) + 1);

            foreach (var property in entry.Properties)
            {
                if (property.Metadata.Name == "CreatedUtc")
                {
                    if (entry.State == EntityState.Added) property.CurrentValue = now;
                    else if (property.IsModified) throw new InvalidOperationException("Creation time is immutable.");
                }
                if (property.Metadata.Name == "UpdatedUtc") property.CurrentValue = now;
                if (property.CurrentValue is DateTime instant && instant.Kind != DateTimeKind.Utc)
                    throw new InvalidOperationException("Instants must be UTC.");
                var enumType = Nullable.GetUnderlyingType(property.Metadata.ClrType) ?? property.Metadata.ClrType;
                if (enumType.IsEnum && property.CurrentValue is { } value && !Enum.IsDefined(enumType, value))
                    throw new InvalidOperationException("Unknown controlled value.");
                if (property.CurrentValue is string text && property.Metadata.GetMaxLength() is int max && text.Length > max)
                    throw new InvalidOperationException("A stored field exceeds its allowed length.");
            }

            if (entry.Entity is ClothingItem item &&
                (item.Seasons.Count == 0 || item.Seasons.Distinct().Count() != item.Seasons.Count ||
                 item.Seasons.Any(season => !Enum.IsDefined(season)) ||
                 (item.Seasons.Count > 1 && item.Seasons.Any(season => season is Season.AllSeason or Season.Unknown))))
                throw new InvalidOperationException("Seasons must be a validated, normalized collection.");
            if (entry.Entity is Owner owner &&
                (owner.PreferredColours.Concat(owner.DislikedColours).Any(colour => !Enum.IsDefined(colour)) ||
                 string.IsNullOrWhiteSpace(owner.DisplayName) || string.IsNullOrWhiteSpace(owner.PasswordHash)))
                throw new InvalidOperationException("Invalid owner metadata.");
            if (entry.Entity is Trip trip &&
                (trip.StartDate == default || trip.EndDate < trip.StartDate || trip.EndDate.DayNumber - trip.StartDate.DayNumber > 13))
                throw new InvalidOperationException("Trips must cover between one and fourteen calendar days.");
        }
    }

    private sealed class IdentityWriteScope(WardrobeDbContext database) : IDisposable
    {
        private bool disposed;
        public void Dispose()
        {
            if (disposed) return;
            database.identityWriteDepth--;
            disposed = true;
        }
    }
}
