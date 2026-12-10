using Docket.Domain.Admin;
using Docket.Domain.Notifications;
using Docket.Domain.Tasks;
using Docket.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Docket.Infrastructure.Persistence;

public sealed class DocketDbContext(DbContextOptions<DocketDbContext> options)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<TaskItem> Tasks => Set<TaskItem>();

    public DbSet<TaskCategory> Categories => Set<TaskCategory>();

    public DbSet<TaskComment> Comments => Set<TaskComment>();

    public DbSet<Notification> Notifications => Set<Notification>();

    public DbSet<AdminAuditEntry> AdminAuditEntries => Set<AdminAuditEntry>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(user => user.DisplayName)
                .HasMaxLength(100)
                .IsRequired();
            entity.Property(user => user.IsActive)
                .HasDefaultValue(true);
        });

        builder.Entity<Notification>(entity =>
        {
            entity.ToTable("Notifications");
            entity.HasKey(notification => notification.Id);
            entity.Property(notification => notification.Type)
                .HasMaxLength(50)
                .IsRequired();
            entity.Property(notification => notification.Title)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(notification => notification.Body)
                .HasMaxLength(2000);
            entity.HasIndex(notification => new { notification.UserId, notification.IsRead });
            entity.HasIndex(notification => new { notification.UserId, notification.CreatedAtUtc });
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(notification => notification.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AdminAuditEntry>(entity =>
        {
            entity.ToTable("AdminAuditEntries");
            entity.HasKey(entry => entry.Id);
            entity.Property(entry => entry.Action)
                .HasMaxLength(50)
                .IsRequired();
            entity.HasIndex(entry => entry.CreatedAtUtc);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(entry => entry.ActorId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(entry => entry.TargetUserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("RefreshTokens");
            entity.HasKey(token => token.Id);
            entity.Property(token => token.TokenHash)
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(token => token.ReplacedByTokenHash)
                .HasMaxLength(64);
            entity.Property(token => token.RowVersion).IsRowVersion();
            entity.HasIndex(token => token.TokenHash).IsUnique();
            entity.HasIndex(token => token.FamilyId);
            entity.HasIndex(token => new { token.UserId, token.ExpiresAtUtc });
            entity.HasOne(token => token.User)
                .WithMany()
                .HasForeignKey(token => token.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TaskItem>(entity =>
        {
            entity.ToTable("TaskItems");
            entity.HasKey(task => task.Id);
            entity.Property(task => task.Title)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(task => task.Description)
                .HasMaxLength(4000);
            entity.Property(task => task.RowVersion).IsRowVersion();
            entity.HasQueryFilter(task => task.DeletedAtUtc == null);
            entity.HasIndex(task => new { task.OwnerId, task.Status });
            entity.HasIndex(task => new { task.OwnerId, task.DueDateUtc });
            entity.HasIndex(task => task.CategoryId);
            entity.HasIndex(task => task.AssigneeId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(task => task.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(task => task.AssigneeId)
                .OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<TaskCategory>()
                .WithMany()
                .HasForeignKey(task => task.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TaskCategory>(entity =>
        {
            entity.ToTable("TaskCategories");
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Name)
                .HasMaxLength(60)
                .IsRequired();
            entity.HasIndex(category => new { category.OwnerId, category.Name })
                .IsUnique();
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(category => category.OwnerId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TaskComment>(entity =>
        {
            entity.ToTable("TaskComments");
            entity.HasKey(comment => comment.Id);
            entity.Property(comment => comment.Body)
                .HasMaxLength(2000)
                .IsRequired();
            entity.HasIndex(comment => new { comment.TaskId, comment.CreatedAtUtc });
            entity.HasOne(comment => comment.Task)
                .WithMany()
                .HasForeignKey(comment => comment.TaskId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(comment => comment.AuthorId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
