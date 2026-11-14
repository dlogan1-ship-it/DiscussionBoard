using DiscussionBoard.Authorization;
using DiscussionBoard.Models;
using DiscussionBoard.Pages.Discussions;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages
{
    [Authorize]
    public class ThreadEditModel : PageModel
    {
        private readonly DiscussionThreadService _threads;
        private readonly IApplicationAuthorizationService _authorization;

        [BindProperty]
        public ThreadInput Input { get; set; } = new();

        public int ThreadId { get; private set; }

        public ThreadEditModel(DiscussionThreadService threads, IApplicationAuthorizationService authorization)
        {
            _threads = threads;
            _authorization = authorization;
        }

        public async Task<IActionResult> OnGetAsync(int id)
        {
            DiscussionThread? thread = await _threads.GetAsync(id);
            if (thread is null)
            {
                return NotFound();
            }

            if (!await _authorization.CanEditAsync(User, thread))
            {
                return Forbid();
            }

            ThreadId = id;
            Input = new ThreadInput { Title = thread.Title, Content = thread.Content };
            return Page();
        }

        public async Task<IActionResult> OnPostAsync(int id)
        {
            DiscussionThread? thread = await _threads.GetAsync(id);
            if (thread is null)
            {
                return NotFound();
            }

            if (!await _authorization.CanEditAsync(User, thread))
            {
                return Forbid();
            }

            ThreadId = id;

            if (!ModelState.IsValid)
            {
                return Page();
            }

            bool updated = await _threads.UpdateAsync(new DiscussionThread
            {
                Id = id,
                Title = Input.Title,
                Content = Input.Content
            });

            if (!updated)
            {
                return NotFound();
            }

            return RedirectToPage("/Discussions/Details", new { threadId = id });
        }
    }
}
