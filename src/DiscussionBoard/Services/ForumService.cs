using DiscussionBoard.Data;
using DiscussionBoard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace DiscussionBoard.Services
{
    public class ForumService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ForumService> _logger;

        public ForumService(ApplicationDbContext db, ILogger<ForumService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public ForumService(ApplicationDbContext db)
            : this(db, NullLogger<ForumService>.Instance)
        {
        }

        public async Task<List<Forum>> GetAllAsync()
        {
            return await _db.Forums
                .AsNoTracking()
                .Where(f => !f.IsDeleted)
                .OrderBy(f => f.Name)
                .ToListAsync();
        }

        public async Task<Forum?> GetAsync(int id)
        {
            return await _db.Forums
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == id && !f.IsDeleted);
        }

        public async Task AddAsync(Forum forum)
        {
            _db.Forums.Add(forum);

            try
            {
                await _db.SaveChangesAsync();
                _logger.LogInformation("Forum {ForumId} created: {ForumName}", forum.Id, forum.Name);
            }
            catch (DbUpdateException e)
            {
                _logger.LogError(e, "Could not add forum {ForumName}", forum.Name);
                throw;
            }
        }
    }
}
