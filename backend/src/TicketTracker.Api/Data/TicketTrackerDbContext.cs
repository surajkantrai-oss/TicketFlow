using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TicketTracker.Api.Domain;

namespace TicketTracker.Api.Data;

public sealed class TicketTrackerDbContext(DbContextOptions<TicketTrackerDbContext> options)
    : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new TicketConfiguration());
        var user = modelBuilder.Entity<User>();
        user.Property(row => row.Id).ValueGeneratedNever();
        user.Property(row => row.Email).HasMaxLength(254).IsRequired();
        user.Property(row => row.NormalizedEmail).HasMaxLength(254).UseCollation("Latin1_General_100_BIN2").IsRequired();
        user.HasIndex(row => row.NormalizedEmail).IsUnique();
        user.Property(row => row.PasswordHash).HasMaxLength(512).IsUnicode(false)
            .UseCollation("Latin1_General_100_BIN2").IsRequired();
        user.Property(row => row.DisplayName).HasMaxLength(100).IsRequired();
    }
}

internal sealed class TicketConfiguration : IEntityTypeConfiguration<Ticket>
{
    public void Configure(EntityTypeBuilder<Ticket> builder)
    {
        builder.ToTable("Tickets", table =>
        {
            table.HasCheckConstraint("CK_Tickets_Title", "LEN(LTRIM(RTRIM([Title]))) > 0");
            table.HasCheckConstraint("CK_Tickets_Status", "[Status] IN ('open', 'in_progress', 'closed')");
            table.HasCheckConstraint("CK_Tickets_Priority", "[Priority] IN ('low', 'medium', 'high')");
        });

        builder.HasKey(ticket => ticket.Id);
        builder.Property(ticket => ticket.Id).ValueGeneratedNever();
        builder.Property(ticket => ticket.Title).HasMaxLength(120)
            .UseCollation("Latin1_General_100_CI_AS_SC").IsRequired();
        builder.Property(ticket => ticket.Description).HasColumnType("nvarchar(max)");
        builder.Property(ticket => ticket.Status)
            .HasConversion(
                status => status == TicketStatus.InProgress ? "in_progress" : status.ToString().ToLowerInvariant(),
                value => value == "in_progress" ? TicketStatus.InProgress : Enum.Parse<TicketStatus>(value, true))
            .HasColumnType("varchar(20)")
            .HasDefaultValue(TicketStatus.Open)
            .ValueGeneratedNever();
        builder.Property(ticket => ticket.Priority)
            .HasConversion(
                priority => priority.ToString().ToLowerInvariant(),
                value => Enum.Parse<TicketPriority>(value, true))
            .HasColumnType("varchar(10)")
            .HasDefaultValue(TicketPriority.Medium)
            .ValueGeneratedNever();
        builder.Property(ticket => ticket.CreatedAt).HasColumnType("datetimeoffset(7)");
        builder.Property(ticket => ticket.UpdatedAt).HasColumnType("datetimeoffset(7)");

        builder.HasIndex(ticket => new { ticket.Status, ticket.CreatedAt, ticket.Id })
            .IsDescending(false, true, true);
        builder.HasIndex(ticket => new { ticket.CreatedAt, ticket.Id }).IsDescending(true, true);
    }
}
