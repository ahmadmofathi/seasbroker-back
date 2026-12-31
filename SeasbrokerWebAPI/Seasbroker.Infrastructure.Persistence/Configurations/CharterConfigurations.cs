using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seasbroker.Infrastructure.Persistence.Entities;

namespace Seasbroker.Infrastructure.Persistence.Configurations;

public class CompanyConfiguration : IEntityTypeConfiguration<Company>
{
    public void Configure(EntityTypeBuilder<Company> builder)
    {
        builder.ToTable("companies");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).ValueGeneratedNever();
        builder.Property(c => c.Name).IsRequired().HasMaxLength(200);
        builder.Property(c => c.ContactEmail).IsRequired().HasMaxLength(256);
        builder.Property(c => c.Phone).HasMaxLength(50);
        builder.Property(c => c.Country).HasMaxLength(100);
        builder.Property(c => c.Description).HasMaxLength(2000);
        builder.Property(c => c.ApprovalStatus).IsRequired().HasMaxLength(20);
        builder.Property(c => c.RejectionReason).HasMaxLength(1000);
        builder.HasIndex(c => c.OwnerUserId).IsUnique().HasDatabaseName("IX_companies_OwnerUserId");
        builder.HasIndex(c => c.ApprovalStatus).HasDatabaseName("IX_companies_ApprovalStatus");
    }
}

public class VesselImageConfiguration : IEntityTypeConfiguration<VesselImage>
{
    public void Configure(EntityTypeBuilder<VesselImage> builder)
    {
        builder.ToTable("vessel_images");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Id).ValueGeneratedNever();
        builder.Property(i => i.StorageKey).IsRequired().HasMaxLength(500);
        builder.Property(i => i.ContentType).IsRequired().HasMaxLength(100);
        builder.HasIndex(i => i.VesselId).HasDatabaseName("IX_vessel_images_VesselId");
        builder.HasOne(i => i.Vessel).WithMany(v => v.Images).HasForeignKey(i => i.VesselId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class CharterRequestConfiguration : IEntityTypeConfiguration<CharterRequest>
{
    public void Configure(EntityTypeBuilder<CharterRequest> builder)
    {
        builder.ToTable("charter_requests", t =>
        {
            t.HasCheckConstraint("CK_charter_requests_Duration", "[DurationDays] > 0");
            t.HasCheckConstraint("CK_charter_requests_Capacity", "[RequiredCapacity] >= 0");
        });
        builder.HasKey(r => r.Id);
        builder.Property(r => r.Id).ValueGeneratedNever();
        builder.Ignore(r => r.EndDate);
        builder.Property(r => r.ReferenceNumber).IsRequired().HasMaxLength(30);
        builder.Property(r => r.Area).IsRequired().HasMaxLength(200);
        builder.Property(r => r.VesselType).IsRequired().HasMaxLength(50);
        builder.Property(r => r.AdditionalRequirements).HasMaxLength(2000);
        builder.Property(r => r.Status).IsRequired().HasMaxLength(30);
        builder.HasIndex(r => r.ReferenceNumber).IsUnique().HasDatabaseName("IX_charter_requests_ReferenceNumber");
        builder.HasIndex(r => r.ClientUserId).HasDatabaseName("IX_charter_requests_ClientUserId");
        builder.HasIndex(r => r.Status).HasDatabaseName("IX_charter_requests_Status");
    }
}

public class CharterMatchResultConfiguration : IEntityTypeConfiguration<CharterMatchResult>
{
    public void Configure(EntityTypeBuilder<CharterMatchResult> builder)
    {
        builder.ToTable("charter_match_results");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Score).HasPrecision(6, 2);
        builder.Property(m => m.Explanation).IsRequired().HasMaxLength(2000);
        builder.Property(m => m.Currency).IsRequired().HasMaxLength(10);
        builder.Property(m => m.DailyRate).HasPrecision(18, 2);
        builder.Property(m => m.TotalRentalCost).HasPrecision(18, 2);
        builder.Property(m => m.MobilizationCost).HasPrecision(18, 2);
        builder.Property(m => m.DemobilizationCost).HasPrecision(18, 2);
        builder.Property(m => m.EstimatedTotalCost).HasPrecision(18, 2);
        builder.HasIndex(m => m.CharterRequestId).HasDatabaseName("IX_charter_match_results_RequestId");
        builder.HasOne(m => m.CharterRequest).WithMany(r => r.MatchResults).HasForeignKey(m => m.CharterRequestId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(m => m.Vessel).WithMany().HasForeignKey(m => m.VesselId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CharterQuotationConfiguration : IEntityTypeConfiguration<CharterQuotation>
{
    public void Configure(EntityTypeBuilder<CharterQuotation> builder)
    {
        builder.ToTable("charter_quotations");
        builder.HasKey(q => q.Id);
        builder.Property(q => q.Id).ValueGeneratedNever();
        builder.Property(q => q.Status).IsRequired().HasMaxLength(20);
        builder.Property(q => q.Currency).IsRequired().HasMaxLength(10);
        builder.Property(q => q.Notes).HasMaxLength(2000);
        builder.Property(q => q.DailyRate).HasPrecision(18, 2);
        builder.Property(q => q.TotalRentalCost).HasPrecision(18, 2);
        builder.Property(q => q.MobilizationCost).HasPrecision(18, 2);
        builder.Property(q => q.DemobilizationCost).HasPrecision(18, 2);
        builder.Property(q => q.EstimatedTotalCost).HasPrecision(18, 2);
        builder.Property(q => q.CounterDailyRate).HasPrecision(18, 2);
        builder.Property(q => q.CounterMobilizationCost).HasPrecision(18, 2);
        builder.Property(q => q.CounterDemobilizationCost).HasPrecision(18, 2);
        builder.Property(q => q.CounterTotalCost).HasPrecision(18, 2);
        builder.Property(q => q.CounterNotes).HasMaxLength(2000);
        builder.HasIndex(q => q.CharterRequestId).HasDatabaseName("IX_charter_quotations_RequestId");
        builder.HasIndex(q => q.CompanyId).HasDatabaseName("IX_charter_quotations_CompanyId");
        builder.HasIndex(q => q.Status).HasDatabaseName("IX_charter_quotations_Status");
        // One live quotation per request + vessel; history rows (Rejected/Declined/...) are excluded.
        builder.HasIndex(q => new { q.CharterRequestId, q.VesselId })
            .IsUnique()
            .HasFilter("[Status] IN ('Requested','Submitted','Accepted')")
            .HasDatabaseName("IX_charter_quotations_Request_Vessel_Live");
        builder.HasOne(q => q.CharterRequest).WithMany().HasForeignKey(q => q.CharterRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(q => q.Vessel).WithMany().HasForeignKey(q => q.VesselId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class CharterBookingConfiguration : IEntityTypeConfiguration<CharterBooking>
{
    public void Configure(EntityTypeBuilder<CharterBooking> builder)
    {
        builder.ToTable("charter_bookings", t =>
            t.HasCheckConstraint("CK_charter_bookings_Dates", "[EndDate] > [StartDate]"));
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).ValueGeneratedNever();
        builder.Property(b => b.ReferenceNumber).IsRequired().HasMaxLength(30);
        builder.Property(b => b.Status).IsRequired().HasMaxLength(30);
        builder.Property(b => b.Currency).IsRequired().HasMaxLength(10);
        builder.Property(b => b.CancellationReason).HasMaxLength(1000);
        builder.Property(b => b.EstimatedTotalCost).HasPrecision(18, 2);
        builder.Property(b => b.CancellationFee).HasPrecision(18, 2);
        builder.Property(b => b.RowVersion).IsRowVersion();
        builder.HasIndex(b => b.ReferenceNumber).IsUnique().HasDatabaseName("IX_charter_bookings_ReferenceNumber");
        builder.HasIndex(b => b.QuotationId).IsUnique().HasDatabaseName("IX_charter_bookings_QuotationId");
        builder.HasIndex(b => new { b.VesselId, b.StartDate, b.EndDate }).HasDatabaseName("IX_charter_bookings_Vessel_Dates");
        builder.HasIndex(b => b.ClientUserId).HasDatabaseName("IX_charter_bookings_ClientUserId");
        builder.HasIndex(b => b.CompanyId).HasDatabaseName("IX_charter_bookings_CompanyId");
        builder.HasOne(b => b.CharterRequest).WithMany().HasForeignKey(b => b.CharterRequestId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Quotation).WithMany().HasForeignKey(b => b.QuotationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Vessel).WithMany().HasForeignKey(b => b.VesselId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public class VesselDocumentConfiguration : IEntityTypeConfiguration<VesselDocument>
{
    public void Configure(EntityTypeBuilder<VesselDocument> builder)
    {
        builder.ToTable("vessel_documents");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).ValueGeneratedNever();
        builder.Property(d => d.DocType).IsRequired().HasMaxLength(50);
        builder.Property(d => d.FileName).IsRequired().HasMaxLength(260);
        builder.Property(d => d.StorageKey).IsRequired().HasMaxLength(500);
        builder.HasIndex(d => d.VesselId).HasDatabaseName("IX_vessel_documents_VesselId");
        builder.HasOne(d => d.Vessel).WithMany().HasForeignKey(d => d.VesselId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class CharterMessageConfiguration : IEntityTypeConfiguration<CharterMessage>
{
    public void Configure(EntityTypeBuilder<CharterMessage> builder)
    {
        builder.ToTable("charter_messages");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();
        builder.Property(m => m.Body).IsRequired().HasMaxLength(2000);
        builder.HasIndex(m => m.QuotationId).HasDatabaseName("IX_charter_messages_QuotationId");
    }
}
