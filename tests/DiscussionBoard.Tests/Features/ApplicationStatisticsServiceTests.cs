using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using DiscussionBoard.Tests.Infrastructure;

namespace DiscussionBoard.Tests.Features
{
    public sealed class ApplicationStatisticsServiceTests
    {
        private static async Task<ApplicationUser> AddUserAsync(ApplicationDbContext db, string name)
        {
            var user = new ApplicationUser
            {
                UserName = name,
                NormalizedUserName = name.ToUpperInvariant(),
                Email = name,
                NormalizedEmail = name.ToUpperInvariant()
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }

        private static async Task<Forum> AddForumAsync(ApplicationDbContext db, string name, bool deleted = false)
        {
            var forum = new Forum { Name = name, Description = "Test", IsDeleted = deleted };
            db.Forums.Add(forum);
            await db.SaveChangesAsync();
            return forum;
        }

        private static async Task<DiscussionThread> AddThreadAsync(
            ApplicationDbContext db, Forum forum, ApplicationUser user, bool deleted = false)
        {
            var thread = new DiscussionThread
            {
                Title = "Thread", Content = "Content", ForumId = forum.Id,
                ApplicationUserId = user.Id, IsDeleted = deleted
            };
            db.DiscussionThreads.Add(thread);
            await db.SaveChangesAsync();
            return thread;
        }

        private static async Task AddPostAsync(
            ApplicationDbContext db, DiscussionThread thread, ApplicationUser user, bool deleted = false)
        {
            db.Posts.Add(new Post
            {
                Title = "Reply", Content = "Content", DiscussionThreadId = thread.Id,
                ApplicationUserId = user.Id, IsDeleted = deleted
            });
            await db.SaveChangesAsync();
        }

        [Fact(DisplayName = "Statistics - empty database returns zero counts")]
        public async Task EmptyDatabaseReturnsZeros()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();

            var stats = await new ApplicationStatisticsService(db).GetStatisticsAsync();

            Assert.Equal(new ApplicationStatistics(0, 0, 0, 0), stats);
        }

        [Fact(DisplayName = "Statistics - counts match persisted records")]
        public async Task CountsMatchDatabase()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var alice = await AddUserAsync(db, "Sandy@example.com");
            await AddUserAsync(db, "MrKrabs@example.com");
            var forum = await AddForumAsync(db, "General");
            await AddForumAsync(db, "Help");
            var thread = await AddThreadAsync(db, forum, alice);
            await AddPostAsync(db, thread, alice);
            await AddPostAsync(db, thread, alice);
            await AddPostAsync(db, thread, alice);

            var stats = await new ApplicationStatisticsService(db).GetStatisticsAsync();

            Assert.Equal(new ApplicationStatistics(2, 2, 1, 3), stats);
        }

        [Fact(DisplayName = "Statistics - counts update when records are added")]
        public async Task CountsUpdateAfterCreation()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var service = new ApplicationStatisticsService(db);
            var user = await AddUserAsync(db, "Squidward@example.com");
            var forum = await AddForumAsync(db, "General");

            var before = await service.GetStatisticsAsync();

            await AddUserAsync(db, "Patrick@example.com");
            await AddForumAsync(db, "News");
            var thread = await AddThreadAsync(db, forum, user);
            await AddPostAsync(db, thread, user);

            var after = await service.GetStatisticsAsync();

            Assert.Equal(before.UserCount + 1, after.UserCount);
            Assert.Equal(before.ForumCount + 1, after.ForumCount);
            Assert.Equal(before.DiscussionCount + 1, after.DiscussionCount);
            Assert.Equal(before.PostCount + 1, after.PostCount);
        }

        [Fact(DisplayName = "Statistics - deleted and hidden content is excluded")]
        public async Task DeletedContentExcluded()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var user = await AddUserAsync(db, "Spongebob@example.com");
            var forum = await AddForumAsync(db, "General");
            await AddForumAsync(db, "Old", deleted: true);

            var visibleThread = await AddThreadAsync(db, forum, user);
            await AddPostAsync(db, visibleThread, user);
            await AddPostAsync(db, visibleThread, user, deleted: true);

            var deletedThread = await AddThreadAsync(db, forum, user, deleted: true);
            await AddPostAsync(db, deletedThread, user); // hidden because its parent is deleted

            var stats = await new ApplicationStatisticsService(db).GetStatisticsAsync();

            Assert.Equal(1, stats.ForumCount);
            Assert.Equal(1, stats.DiscussionCount);
            Assert.Equal(1, stats.PostCount);
        }
    }
}
