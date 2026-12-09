using System.ComponentModel.DataAnnotations;

namespace DiscussionBoard.Models
{
    /// <summary>A user's vote on a discussion or a post.</summary>
    public class Vote
    {
        /// <summary>Vote ID.</summary>
        public int Id { get; set; }

        /// <summary>ID of the user who voted.</summary>
        [Required]
        public string ApplicationUserId { get; set; } = string.Empty;

        /// <summary>User who voted.</summary>
        public ApplicationUser? ApplicationUser { get; set; }

        /// <summary>Discussion ID, or null for a post vote.</summary>
        public int? DiscussionThreadId { get; set; }

        /// <summary>Discussion voted on.</summary>
        public DiscussionThread? DiscussionThread { get; set; }

        /// <summary>Post ID, or null for a discussion vote.</summary>
        public int? PostId { get; set; }

        /// <summary>Post voted on.</summary>
        public Post? Post { get; set; }

        /// <summary>1 for upvote, -1 for downvote.</summary>
        public int Value { get; set; }

        /// <summary>When the vote was made or changed.</summary>
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
