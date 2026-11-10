using DiscussionBoard.Authorization;
using DiscussionBoard.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace DiscussionBoard.Pages.Admin
{
    [Authorize(Roles = ApplicationRoles.Admin)]
    public class UsersModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _users;
        private readonly IApplicationAuthorizationService _authorization;

        public UsersModel(UserManager<ApplicationUser> users, IApplicationAuthorizationService authorization)
        {
            _users = users;
            _authorization = authorization;
        }

        [BindProperty(SupportsGet = true)]
        public string? SelectedUserId { get; set; }

        public List<SelectListItem> UserOptions { get; private set; } = new();
        public ApplicationUser? SelectedUser { get; private set; }
        public bool SelectedUserIsAdmin { get; private set; }

        [TempData] public string? StatusMessage { get; set; }
        [TempData] public bool StatusIsError { get; set; }

        public async Task OnGetAsync()
        {
            UserOptions = await _users.Users
                .OrderBy(u => u.Email)
                .Select(u => new SelectListItem
                {
                    Value = u.Id,
                    Text = (u.DisplayName == "" ? u.UserName : u.DisplayName) + " (" + u.Email + ")"
                })
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(SelectedUserId))
            {
                SelectedUser = await _users.FindByIdAsync(SelectedUserId);
                if (SelectedUser is not null)
                    SelectedUserIsAdmin = await _users.IsInRoleAsync(SelectedUser, ApplicationRoles.Admin);
            }
        }

        public async Task<IActionResult> OnPostAsync()
        {
            ApplicationUser? user = string.IsNullOrWhiteSpace(SelectedUserId)
                ? null
                : await _users.FindByIdAsync(SelectedUserId);

            if (user is null)
            {
                SetStatus("Please select a valid user.", isError: true);
                return RedirectToPage();
            }

            SetStatus($"Selected {user.Email}.", isError: false);
            return RedirectToPage(new { SelectedUserId });
        }

        public async Task<IActionResult> OnPostUpdateRoleAsync(string operation, string roleName)
        {
            if (roleName != ApplicationRoles.Admin)
            {
                SetStatus("That role is not supported.", isError: true);
                return RedirectToPage(new { SelectedUserId });
            }

            string targetId = SelectedUserId ?? string.Empty;
            IdentityResult result = operation switch
            {
                "add" => await _authorization.AddRoleAsync(User, targetId, roleName),
                "remove" => await _authorization.RemoveRoleAsync(User, targetId, roleName),
                _ => IdentityResult.Failed(new IdentityError { Description = "Unknown operation." })
            };

            if (result.Succeeded)
                SetStatus(operation == "add" ? "User added to the Admin role." : "User removed from the Admin role.", false);
            else
                SetStatus(string.Join(" ", result.Errors.Select(e => e.Description)), true);

            return RedirectToPage(new { SelectedUserId });
        }

        public Task<IActionResult> OnPostAddAsync() => OnPostUpdateRoleAsync("add", ApplicationRoles.Admin);
        public Task<IActionResult> OnPostRemoveAsync() => OnPostUpdateRoleAsync("remove", ApplicationRoles.Admin);

        private void SetStatus(string message, bool isError)
        {
            StatusMessage = message;
            StatusIsError = isError;
        }
    }
}
