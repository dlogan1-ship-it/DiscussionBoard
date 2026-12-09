using DiscussionBoard.Authorization;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages.Forums
{
    [Authorize(Roles = ApplicationRoles.Admin)]
    public class CreateForumModel : PageModel
    {
        private readonly ForumService _forums;

        [BindProperty]
        public ForumInput Input { get; set; } = new();

        public CreateForumModel(ForumService forums)
        {
            _forums = forums;
        }

        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var forum = new Forum
            {
                Name = Input.Name.Trim(),
                Description = Input.Description?.Trim() ?? string.Empty
            };

            await _forums.AddAsync(forum);

            return RedirectToPage("/Forums/Details", new { id = forum.Id });
        }
    }
}
