using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using DiscussionBoard.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Tests.Features
{
    public sealed class VoteServiceTests
    {
        // Makes 3 users, a forum, a discussion, and a post
        private static async Task<(ApplicationUser alice, ApplicationUser bob, ApplicationUser carol, DiscussionThread thread, Post post)>
            SeedAsync(ApplicationDbContext db, bool threadDeleted = false)
        {
            var alice = new ApplicationUser { Id = "alice", UserName = "alice", NormalizedUserName = "ALICE" };
            var bob = new ApplicationUser { Id = "bob", UserName = "bob", NormalizedUserName = "BOB" };
            var carol = new ApplicationUser { Id = "carol", UserName = "carol", NormalizedUserName = "CAROL" };
            db.Users.AddRange(alice, bob, carol);
            var forum = new Forum { Name = "Votes" };
            var thread = new DiscussionThread
            {
                Forum = forum, ApplicationUserId = "alice", Title = "T", Content = "C", IsDeleted = threadDeleted
            };
            var post = new Post { DiscussionThread = thread, ApplicationUserId = "alice", Title = "P", Content = "C" };
            db.Posts.Add(post);
            await db.SaveChangesAsync();
            return (alice, bob, carol, thread, post);
        }

        [Fact(DisplayName = "Voting - upvote adds a vote")]
        public async Task UpvoteAdds()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db);
            var service = new VoteService(db);

            var result = await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1);
            var summary = await service.GetSummaryAsync(VoteTarget.Discussion, thread.Id, alice.Id);

            Assert.Equal(VoteResult.Added, result);
            Assert.Equal(new VoteSummary(1, 1), summary);
        }

        [Fact(DisplayName = "Voting - opposite vote changes the existing vote")]
        public async Task OppositeVoteChanges()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db);
            var service = new VoteService(db);

            await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1);
            var result = await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, -1);

            Assert.Equal(VoteResult.Changed, result);
            Assert.Equal(new VoteSummary(-1, -1), await service.GetSummaryAsync(VoteTarget.Discussion, thread.Id, alice.Id));
            Assert.Equal(1, await db.Votes.CountAsync());
        }

        [Fact(DisplayName = "Voting - same vote again removes it")]
        public async Task SameVoteRemoves()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db);
            var service = new VoteService(db);

            await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1);
            var result = await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1);

            Assert.Equal(VoteResult.Removed, result);
            Assert.Equal(VoteSummary.Empty, await service.GetSummaryAsync(VoteTarget.Discussion, thread.Id, alice.Id));
            Assert.Equal(0, await db.Votes.CountAsync());
        }

        [Fact(DisplayName = "Voting - score totals votes from multiple users")]
        public async Task ScoreTotalsUsers()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, bob, carol, thread, _) = await SeedAsync(db);
            var service = new VoteService(db);

            await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1);
            await service.CastAsync(bob.Id, VoteTarget.Discussion, thread.Id, 1);
            await service.CastAsync(carol.Id, VoteTarget.Discussion, thread.Id, -1);

            Assert.Equal(new VoteSummary(1, -1), await service.GetSummaryAsync(VoteTarget.Discussion, thread.Id, carol.Id));
        }

        [Fact(DisplayName = "Voting - post votes are tallied per post")]
        public async Task PostVotesTallied()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, bob, _, thread, post) = await SeedAsync(db);
            var service = new VoteService(db);

            await service.CastAsync(alice.Id, VoteTarget.Post, post.Id, -1);
            await service.CastAsync(bob.Id, VoteTarget.Post, post.Id, -1);
            await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1);

            var summaries = await service.GetPostSummariesAsync([post.Id], alice.Id);

            Assert.Equal(new VoteSummary(-2, -1), summaries[post.Id]);
            Assert.Equal(new VoteSummary(1, 1), await service.GetSummaryAsync(VoteTarget.Discussion, thread.Id, alice.Id));
        }

        [Theory(DisplayName = "Voting - invalid values are rejected")]
        [InlineData(0)]
        [InlineData(2)]
        [InlineData(-5)]
        public async Task InvalidValuesRejected(int value)
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db);

            var result = await new VoteService(db).CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, value);

            Assert.Equal(VoteResult.InvalidValue, result);
            Assert.Equal(0, await db.Votes.CountAsync());
        }

        [Fact(DisplayName = "Voting - missing and deleted targets are rejected")]
        public async Task MissingOrDeletedTargetRejected()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db, threadDeleted: true);
            var service = new VoteService(db);

            Assert.Equal(VoteResult.TargetNotFound, await service.CastAsync(alice.Id, VoteTarget.Discussion, thread.Id, 1));
            Assert.Equal(VoteResult.TargetNotFound, await service.CastAsync(alice.Id, VoteTarget.Post, 99999, 1));
            Assert.Equal(0, await db.Votes.CountAsync());
        }

        [Theory(DisplayName = "Voting - anonymous (no user) is rejected")]
        [InlineData(null)]
        [InlineData("")]
        public async Task AnonymousRejected(string? userId)
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (_, _, _, thread, _) = await SeedAsync(db);

            var result = await new VoteService(db).CastAsync(userId, VoteTarget.Discussion, thread.Id, 1);

            Assert.Equal(VoteResult.InvalidUser, result);
            Assert.Equal(0, await db.Votes.CountAsync());
        }

        [Fact(DisplayName = "Voting - database blocks duplicate votes")]
        public async Task DatabaseBlocksDuplicates()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db);

            // Skip the service and insert two votes directly
            db.Votes.Add(new Vote { ApplicationUserId = alice.Id, DiscussionThreadId = thread.Id, Value = 1 });
            db.Votes.Add(new Vote { ApplicationUserId = alice.Id, DiscussionThreadId = thread.Id, Value = -1 });

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }

        [Fact(DisplayName = "Voting - database blocks invalid values")]
        public async Task DatabaseBlocksInvalidValue()
        {
            await using var fixture = await DatabaseFixture.CreateAsync();
            await using var db = fixture.CreateContext();
            var (alice, _, _, thread, _) = await SeedAsync(db);

            // Skip the service and insert a bad value directly
            db.Votes.Add(new Vote { ApplicationUserId = alice.Id, DiscussionThreadId = thread.Id, Value = 5 });

            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
    }
}
