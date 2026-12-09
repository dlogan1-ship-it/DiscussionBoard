using DiscussionBoard.Data;
using DiscussionBoard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiscussionBoard.Services
{
    /// <summary>What is being voted on.</summary>
    public enum VoteTarget
    {
        /// <summary>A discussion.</summary>
        Discussion,

        /// <summary>A post.</summary>
        Post
    }

    /// <summary>Result of a vote.</summary>
    public enum VoteResult
    {
        /// <summary>New vote saved.</summary>
        Added,

        /// <summary>Vote switched up/down.</summary>
        Changed,

        /// <summary>Same vote clicked again, so it was removed.</summary>
        Removed,

        /// <summary>Value was not 1 or -1.</summary>
        InvalidValue,

        /// <summary>Discussion or post doesn't exist or is deleted.</summary>
        TargetNotFound,

        /// <summary>No logged in user.</summary>
        InvalidUser
    }

    /// <summary>Score and the current user's vote.</summary>
    /// <param name="Score">Upvotes minus downvotes.</param>
    /// <param name="UserVote">User's vote: 1, -1, or 0 for none.</param>
    public sealed record VoteSummary(int Score, int UserVote)
    {
        /// <summary>No votes.</summary>
        public static VoteSummary Empty { get; } = new(0, 0);
    }

    /// <summary>Adds, changes, removes, and counts votes.</summary>
    public class VoteService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<VoteService> _logger;

        /// <summary>Creates the service with logging.</summary>
        /// <param name="db">Database context.</param>
        /// <param name="logger">Logger.</param>
        public VoteService(ApplicationDbContext db, ILogger<VoteService> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>Creates the service without logging (for tests).</summary>
        /// <param name="db">Database context.</param>
        public VoteService(ApplicationDbContext db)
            : this(db, NullLogger<VoteService>.Instance)
        {
        }

        /// <summary>Adds a vote, changes it, or removes it if the same vote is clicked again.</summary>
        /// <param name="userId">Logged in user's ID.</param>
        /// <param name="target">Discussion or post.</param>
        /// <param name="targetId">ID of the discussion or post.</param>
        /// <param name="value">1 or -1.</param>
        /// <returns>What happened.</returns>
        /// <exception cref="DbUpdateException">Database rejected the save.</exception>
        public async Task<VoteResult> CastAsync(string? userId, VoteTarget target, int targetId, int value)
        {
            // Must be logged in
            if (string.IsNullOrWhiteSpace(userId))
            {
                return VoteResult.InvalidUser;
            }

            // Only 1 or -1 allowed
            if (value is not (1 or -1))
            {
                _logger.LogWarning("Rejected vote with invalid value {Value} from user {UserId}", value, userId);
                return VoteResult.InvalidValue;
            }

            // Target must exist and not be deleted
            if (!await TargetExistsAsync(target, targetId))
            {
                _logger.LogWarning("Rejected vote on missing {Target} {TargetId} from user {UserId}", target, targetId, userId);
                return VoteResult.TargetNotFound;
            }

            // Find the user's existing vote, if any
            Vote? existing = target == VoteTarget.Discussion
                ? await _db.Votes.FirstOrDefaultAsync(v => v.ApplicationUserId == userId && v.DiscussionThreadId == targetId)
                : await _db.Votes.FirstOrDefaultAsync(v => v.ApplicationUserId == userId && v.PostId == targetId);

            VoteResult result;
            if (existing is null)
            {
                // No vote yet, add one
                _db.Votes.Add(new Vote
                {
                    ApplicationUserId = userId,
                    DiscussionThreadId = target == VoteTarget.Discussion ? targetId : null,
                    PostId = target == VoteTarget.Post ? targetId : null,
                    Value = value
                });
                result = VoteResult.Added;
            }
            else if (existing.Value == value)
            {
                // Same vote clicked again, remove it
                _db.Votes.Remove(existing);
                result = VoteResult.Removed;
            }
            else
            {
                // Opposite vote, switch it
                existing.Value = value;
                existing.CreatedAt = DateTimeOffset.UtcNow;
                result = VoteResult.Changed;
            }

            try
            {
                await _db.SaveChangesAsync();
                _logger.LogInformation("Vote {Result} on {Target} {TargetId} by user {UserId} with value {Value}",
                    result, target, targetId, userId, value);
                return result;
            }
            catch (DbUpdateException e)
            {
                _logger.LogError(e, "Could not save vote on {Target} {TargetId} by user {UserId}", target, targetId, userId);
                throw;
            }
        }

        /// <summary>Gets the score and user's vote for one item.</summary>
        /// <param name="target">Discussion or post.</param>
        /// <param name="targetId">ID of the discussion or post.</param>
        /// <param name="userId">Logged in user's ID, or null.</param>
        /// <returns>Score and user's vote.</returns>
        public async Task<VoteSummary> GetSummaryAsync(VoteTarget target, int targetId, string? userId)
        {
            IQueryable<Vote> votes = target == VoteTarget.Discussion
                ? _db.Votes.Where(v => v.DiscussionThreadId == targetId)
                : _db.Votes.Where(v => v.PostId == targetId);

            // Database adds up the votes
            int score = await votes.SumAsync(v => v.Value);
            int userVote = userId is null
                ? 0
                : await votes.Where(v => v.ApplicationUserId == userId).Select(v => v.Value).FirstOrDefaultAsync();

            return new VoteSummary(score, userVote);
        }

        /// <summary>Gets scores and user's votes for many posts at once.</summary>
        /// <param name="postIds">Post IDs.</param>
        /// <param name="userId">Logged in user's ID, or null.</param>
        /// <returns>Post ID to score and user's vote. Posts with no votes are left out.</returns>
        public async Task<Dictionary<int, VoteSummary>> GetPostSummariesAsync(IReadOnlyCollection<int> postIds, string? userId)
        {
            if (postIds.Count == 0)
            {
                return [];
            }

            // Score per post, added up in the database
            var scores = await _db.Votes
                .Where(v => v.PostId != null && postIds.Contains(v.PostId.Value))
                .GroupBy(v => v.PostId!.Value)
                .Select(g => new { PostId = g.Key, Score = g.Sum(v => v.Value) })
                .ToDictionaryAsync(x => x.PostId, x => x.Score);

            // Current user's votes on these posts
            var mine = userId is null
                ? new Dictionary<int, int>()
                : await _db.Votes
                    .Where(v => v.ApplicationUserId == userId && v.PostId != null && postIds.Contains(v.PostId.Value))
                    .ToDictionaryAsync(v => v.PostId!.Value, v => v.Value);

            return scores.Keys.Union(mine.Keys).ToDictionary(
                id => id,
                id => new VoteSummary(scores.GetValueOrDefault(id), mine.GetValueOrDefault(id)));
        }

        // Checks the discussion or post exists and isn't deleted
        private async Task<bool> TargetExistsAsync(VoteTarget target, int targetId)
        {
            return target switch
            {
                VoteTarget.Discussion => await _db.DiscussionThreads.AnyAsync(t =>
                    t.Id == targetId && !t.IsDeleted && !t.Forum!.IsDeleted),
                VoteTarget.Post => await _db.Posts.AnyAsync(p =>
                    p.Id == targetId && !p.IsDeleted && !p.DiscussionThread!.IsDeleted),
                _ => false
            };
        }
    }
}
