using DiscussionBoard.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiscussionBoard.Services
{
    /// <summary>
    /// Snapshot of the application's public record counts.
    /// </summary>
    /// <param name="UserCount">Number of registered user accounts.</param>
    /// <param name="ForumCount">Number of forums.</param>
    /// <param name="DiscussionCount">Number of discussions in forums.</param>
    /// <param name="PostCount">Number of posts in discussions.</param>
    public sealed record ApplicationStatistics(int UserCount, int ForumCount, int DiscussionCount, int PostCount);

    /// <summary>
    /// Calculates application statistics using database aggregation
    /// Count instead of loading collections into memory.
    /// </summary>
    public class ApplicationStatisticsService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ApplicationStatisticsService> _logger;

        /// <summary>
        /// Creates the service with logging support.
        /// </summary>
        /// <param name="db">The application database context.</param>
        /// <param name="logger">Logger used for messages.</param>
        public ApplicationStatisticsService(ApplicationDbContext db, ILogger<ApplicationStatisticsService> logger)
        {
            _db = db;
            _logger = logger;
        }

        /// <summary>
        /// Creates the service without logging, for isolated tests.
        /// </summary>
        /// <param name="db">The application database context.</param>
        public ApplicationStatisticsService(ApplicationDbContext db)
            : this(db, NullLogger<ApplicationStatisticsService>.Instance)
        {
        }

        /// <summary>
        /// Gets current counts of registered users, forums, discussions and posts.
        /// Deleted content, and content whose parent forum or discussion is deleted,
        /// is excluded from the counts.
        /// </summary>
        /// <returns>An <see cref="ApplicationStatistics"/> snapshot.</returns>
        public async Task<ApplicationStatistics> GetStatisticsAsync()
        {
            int users = await _db.Users.CountAsync();

            int forums = await _db.Forums.CountAsync(f => !f.IsDeleted);

            int discussions = await _db.DiscussionThreads.CountAsync(t =>
                !t.IsDeleted && !t.Forum!.IsDeleted);

            int posts = await _db.Posts.CountAsync(p =>
                !p.IsDeleted &&
                !p.DiscussionThread!.IsDeleted &&
                !p.DiscussionThread.Forum!.IsDeleted);

            _logger.LogDebug(
                "Statistics calculated: {UserCount} users, {ForumCount} forums, {DiscussionCount} discussions, {PostCount} posts",
                users, forums, discussions, posts);

            return new ApplicationStatistics(users, forums, discussions, posts);
        }
    }
}
