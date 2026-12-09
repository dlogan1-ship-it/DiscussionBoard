using DiscussionBoard.Services;

namespace DiscussionBoard.ViewModels
{
    /// <summary>Drawing vote buttons.</summary>
    /// <param name="ThreadId">Discussion the page is showing.</param>
    /// <param name="Target">Discussion or post.</param>
    /// <param name="TargetId">ID of the discussion or post.</param>
    /// <param name="Summary">Score and user's vote.</param>
    public sealed record VoteButtonsViewModel(int ThreadId, VoteTarget Target, int TargetId, VoteSummary Summary);
}
