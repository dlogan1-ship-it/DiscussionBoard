using DiscussionBoard.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace DiscussionBoard.Pages;

/// <summary>
/// Page model for the home page with application statistics.
/// </summary>
public class IndexModel : PageModel
{
    private readonly ApplicationStatisticsService _statisticsService;

    /// <summary>
    /// Creates the home page.
    /// </summary>
    /// <param name="statisticsService">Service that provides record counts.</param>
    public IndexModel(ApplicationStatisticsService statisticsService)
    {
        _statisticsService = statisticsService;
    }

    /// <summary>
    /// Current application statistics on the page.
    /// </summary>
    public ApplicationStatistics Statistics { get; private set; } = new(0, 0, 0, 0);

    /// <summary>
    /// Loads the current statistics.
    /// </summary>
    public async Task OnGetAsync()
    {
        Statistics = await _statisticsService.GetStatisticsAsync();
    }
}
