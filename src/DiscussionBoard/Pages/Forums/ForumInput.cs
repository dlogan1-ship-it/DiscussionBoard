using System.ComponentModel.DataAnnotations;

namespace DiscussionBoard.Pages.Forums
{
    public class ForumInput
    {
        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }
    }
}
