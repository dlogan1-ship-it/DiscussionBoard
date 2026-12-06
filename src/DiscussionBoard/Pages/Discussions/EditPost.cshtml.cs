using System.Security.Claims;
using DiscussionBoard.Authorization;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages
{
    [Authorize]
    public class EditPostModel : PageModel
    {
        private readonly PostService _posts;
        private readonly IApplicationAuthorizationService _authorization;
        private readonly ILogger<EditPostModel> _logger;

        [BindProperty]
        public DiscussionEditViewModel Input { get; set; } = new();

        public int ThreadId { get; private set; }

        public EditPostModel(PostService posts, IApplicationAuthorizationService authorization,
            ILogger<EditPostModel> logger)
        {
            _posts = posts;
            _authorization = authorization;
            _logger = logger;
        }

        public async Task<IActionResult> OnGetAsync(int threadId, int postId)
        {
            Post? post = await _posts.GetAsync(postId);
            if (post is null || post.DiscussionThreadId != threadId)
            {
                return NotFound();
            }

            if (!await _authorization.CanEditAsync(User, post))
            {
                LogEditDenied(postId, threadId);
                return Forbid();
            }

            ThreadId = threadId;
            Input = new DiscussionEditViewModel { Title = post.Title, Content = post.Content };
            return Page();
        }

        public async Task<IActionResult> OnPostAsync(int threadId, int postId)
        {
            Post? post = await _posts.GetAsync(postId);
            if (post is null || post.DiscussionThreadId != threadId)
            {
                return NotFound();
            }

            if (!await _authorization.CanEditAsync(User, post))
            {
                LogEditDenied(postId, threadId);
                return Forbid();
            }

            ThreadId = threadId;

            if (!ModelState.IsValid)
            {
                return Page();
            }

            bool updated = await _posts.UpdateAsync(new Post
            {
                Id = postId,
                Title = Input.Title,
                Content = Input.Content
            });

            if (!updated)
            {
                return NotFound();
            }

            return RedirectToPage("/Discussions/Details", new { threadId });
        }

        private void LogEditDenied(int postId, int threadId)
        {
            _logger.LogWarning(
                "Edit denied for post {PostId} in thread {ThreadId} for user {UserId}",
                postId, threadId, User.FindFirstValue(ClaimTypes.NameIdentifier));
        }
    }
}
