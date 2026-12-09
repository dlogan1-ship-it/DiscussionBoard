using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using DiscussionBoard.Authorization;

namespace DiscussionBoard.Pages.Discussions
{
    /// <summary>Shows a discussion with its posts, replies, and votes.</summary>
    public class DiscussionDetailsModel : PageModel
    {
        private readonly DiscussionThreadService _threads;
        private readonly PostService _posts;
        private readonly IApplicationAuthorizationService _authorization;
        private readonly VoteService _votes;

        public DiscussionThread Discussion { get; private set; } = null!;

        public List<PostTreeBuilder.Node> Posts { get; private set; } = [];

        public bool CanEditThread { get; private set; }

        /// <summary>Score and users vote for the discussion.</summary>
        public VoteSummary DiscussionVotes { get; private set; } = VoteSummary.Empty;

        /// <summary>Scores and user's votes for posts, by post ID.</summary>
        public Dictionary<int, VoteSummary> PostVotes { get; private set; } = [];

        [BindProperty]
        public ReplyInput Input { get; set; } = new();

        /// <summary>Creates the page model.</summary>
        /// <param name="threads">Discussino service.</param>
        /// <param name="posts">Post service.</param>
        /// <param name="authorization">Authorization service.</param>
        /// <param name="votes">Vote service.</param>
        public DiscussionDetailsModel(DiscussionThreadService threads, PostService posts,
            IApplicationAuthorizationService authorization, VoteService votes)
        {
            _threads = threads;
            _posts = posts;
            _authorization = authorization;
            _votes = votes;
        }

        public async Task<IActionResult> OnGetAsync(int threadId)
        {
            return await LoadAsync(threadId) ? Page() : NotFound();
        }

        public async Task<IActionResult> OnPostReplyAsync(int threadId)
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Challenge();
            }

            if (!await LoadAsync(threadId))
            {
                return NotFound();
            }

            if (Input.ParentPostId.HasValue &&
                !await _posts.ExistsInThreadAsync(Input.ParentPostId.Value, threadId))
            {
                ModelState.AddModelError(string.Empty, "The post you replied to does not belong to this discussion.");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            string title = "Re: " + Discussion.Title;

            var post = new Post
            {
                DiscussionThreadId = threadId,
                ParentPostId = Input.ParentPostId,
                Title = title.Length > 200 ? title[..200] : title,
                Content = Input.Content,
                ApplicationUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!
            };

            await _posts.AddAsync(post);

            return RedirectToPage("/Discussions/Details", new { threadId });
        }

        /// <summary>Adds, changes, or removes the user's vote on this discussion or one of its posts.</summary>
        /// <param name="threadId">Discussion on this page.</param>
        /// <param name="target">"Discussion" or "Post".</param>
        /// <param name="targetId">ID of the discussion or post.</param>
        /// <param name="value">1 or -1.</param>
        /// <returns>Redirect back to the page, or an error.</returns>
        public async Task<IActionResult> OnPostVoteAsync(int threadId, string? target, int targetId, int value)
        {
            // Must be logged in
            if (User.Identity?.IsAuthenticated != true)
            {
                return Challenge();
            }

            // User ID comes from the login
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // Target must be "Discussion" or "Post"
            if (!Enum.TryParse(target, ignoreCase: true, out VoteTarget voteTarget) || !Enum.IsDefined(voteTarget))
            {
                return BadRequest();
            }

            // Discussion vote must be for this discussion
            if (voteTarget == VoteTarget.Discussion && targetId != threadId)
            {
                return BadRequest();
            }

            // Post vote must be for a post in this discussion
            if (voteTarget == VoteTarget.Post && !await _posts.ExistsInThreadAsync(targetId, threadId))
            {
                return NotFound();
            }

            VoteResult result = await _votes.CastAsync(userId, voteTarget, targetId, value);

            // Go back to the same spot on the page
            return result switch
            {
                VoteResult.InvalidUser => Challenge(),
                VoteResult.InvalidValue => BadRequest(),
                VoteResult.TargetNotFound => NotFound(),
                _ => RedirectToPage("/Discussions/Details", null, new { threadId },
                    voteTarget == VoteTarget.Post ? $"post-{targetId}" : "discussion")
            };
        }

        private async Task<bool> LoadAsync(int threadId)
        {
            DiscussionThread? thread = await _threads.GetAsync(threadId);
            if (thread is null)
            {
                return false;
            }

            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            List<Post> posts = await _posts.GetForThreadAsync(threadId);

            Discussion = thread;
            CanEditThread = await _authorization.CanEditAsync(User, thread);
            Posts = PostTreeBuilder.Build(posts);

            // Load vote scores for the page
            DiscussionVotes = await _votes.GetSummaryAsync(VoteTarget.Discussion, threadId, userId);
            PostVotes = await _votes.GetPostSummariesAsync(posts.Select(p => p.Id).ToList(), userId);
            return true;
        }
    }

    public class ReplyInput
    {
        public int? ParentPostId { get; set; }

        [Required]
        [StringLength(10000)]
        public string Content { get; set; } = string.Empty;
    }
}
