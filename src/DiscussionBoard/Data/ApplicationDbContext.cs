using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Data
{
    public class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : IdentityDbContext<ApplicationUser>(options)
    {
        public DbSet<Forum> Forums { get; set; } = null!;

        public DbSet<DiscussionThread> DiscussionThreads { get; set; } = null!;

        public DbSet<Post> Posts { get; set; } = null!;
        public DbSet<Vote> Votes { get; set; } = null!;

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<ApplicationUser>()
                .Property(u => u.AvatarId)
                .HasDefaultValue(AvatarCatalog.DefaultId);

            builder.Entity<ApplicationUser>()
                .Property(u => u.DisplayName)
                .HasDefaultValue(string.Empty);

            builder.Entity<DiscussionThread>()
                .HasOne(t => t.Forum)
                .WithMany(f => f.DiscussionThreads)
                .HasForeignKey(t => t.ForumId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<DiscussionThread>()
                .HasOne(t => t.ApplicationUser)
                .WithMany(u => u.DiscussionThreads)
                .HasForeignKey(t => t.ApplicationUserId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Post>()
                .HasOne(p => p.DiscussionThread)
                .WithMany(t => t.Posts)
                .HasForeignKey(p => p.DiscussionThreadId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Post>()
                .HasOne(p => p.ParentPost)
                .WithMany(p => p.Replies)
                .HasForeignKey(p => p.ParentPostId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Post>()
                .HasOne(p => p.ApplicationUser)
                .WithMany(u => u.Posts)
                .HasForeignKey(p => p.ApplicationUserId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Vote>(vote =>
            {
                // Link votes to users
                vote.HasOne(v => v.ApplicationUser)
                    .WithMany()
                    .HasForeignKey(v => v.ApplicationUserId)
                    .IsRequired()
                    .OnDelete(DeleteBehavior.Cascade);

                vote.HasOne(v => v.DiscussionThread)
                    .WithMany()
                    .HasForeignKey(v => v.DiscussionThreadId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Cascade);

                vote.HasOne(v => v.Post)
                    .WithMany()
                    .HasForeignKey(v => v.PostId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Cascade);

                // One vote per user
                vote.HasIndex(v => new { v.ApplicationUserId, v.DiscussionThreadId }).IsUnique();
                vote.HasIndex(v => new { v.ApplicationUserId, v.PostId }).IsUnique();

                vote.ToTable(t =>
                {
                    // Only allow 1 or -1
                    t.HasCheckConstraint("CK_Votes_Value", "\"Value\" IN (-1, 1)");
                    // Vote must be on a discussion or a post, not both
                    t.HasCheckConstraint("CK_Votes_SingleTarget",
                        "(\"DiscussionThreadId\" IS NULL) <> (\"PostId\" IS NULL)");
                });
            });
        }
    }
}
