using System.Net;
using System.Text.RegularExpressions;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Tests.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DiscussionBoard.Tests.Features
{
    public sealed class VoteHttpSecurityTests
    {
        // Makes 2 users, 2 discussions, and a post in the second discussion
        private static async Task<(int threadId, int otherPostId)> SeedAsync(AuthenticationWebTestFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            db.Users.AddRange(
                new ApplicationUser { Id = "vote-owner", UserName = "vote-owner", Email = "vote-owner@example.test" },
                new ApplicationUser { Id = "vote-other", UserName = "vote-other", Email = "vote-other@example.test" });
            var forum = new Forum { Name = "Vote forum" };
            var thread = new DiscussionThread { Forum = forum, ApplicationUserId = "vote-owner", Title = "Vote thread", Content = "C" };
            var otherThread = new DiscussionThread { Forum = forum, ApplicationUserId = "vote-owner", Title = "Other thread", Content = "C" };
            var otherPost = new Post { DiscussionThread = otherThread, ApplicationUserId = "vote-owner", Title = "P", Content = "C" };
            db.DiscussionThreads.Add(thread);
            db.Posts.Add(otherPost);
            await db.SaveChangesAsync();
            return (thread.Id, otherPost.Id);
        }

        // Gets the antiforgery token from the page
        private static async Task<string> TokenAsync(HttpClient client, string path)
        {
            using var response = await client.GetAsync(path);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var html = await response.Content.ReadAsStringAsync();
            var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"", RegexOptions.IgnoreCase);
            if (!match.Success)
                match = Regex.Match(html, "value=\"([^\"]+)\"[^>]*name=\"__RequestVerificationToken\"", RegexOptions.IgnoreCase);
            Assert.True(match.Success, $"Antiforgery token not found in {path}");
            return WebUtility.HtmlDecode(match.Groups[1].Value);
        }

        // Sends a vote form
        private static Task<HttpResponseMessage> VoteAsync(HttpClient client, int threadId, string token,
            params (string key, string value)[] fields)
        {
            var values = new List<KeyValuePair<string, string>> { new("__RequestVerificationToken", token) };
            values.AddRange(fields.Select(f => new KeyValuePair<string, string>(f.key, f.value)));
            return client.PostAsync($"/Discussion/{threadId}?handler=Vote", new FormUrlEncodedContent(values));
        }

        // Reads all votes from the database
        private static async Task<List<Vote>> VotesAsync(AuthenticationWebTestFactory factory)
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            return await db.Votes.AsNoTracking().ToListAsync();
        }

        [Fact(DisplayName = "Voting HTTP - anonymous vote is rejected")]
        public async Task AnonymousVoteRejected()
        {
            using var factory = new AuthenticationWebTestFactory(enableTestUser: true);
            await factory.InitializeDatabaseAsync();
            var (threadId, _) = await SeedAsync(factory);
            using var client = factory.Client();

            using var response = await VoteAsync(client, threadId, "no-token",
                ("target", "Discussion"), ("targetId", threadId.ToString()), ("value", "1"));

            Assert.False(response.IsSuccessStatusCode);
            Assert.Empty(await VotesAsync(factory));
        }

        [Fact(DisplayName = "Voting HTTP - voter comes from login, not form data")]
        public async Task ForgedUserIdIgnored()
        {
            using var factory = new AuthenticationWebTestFactory(enableTestUser: true);
            await factory.InitializeDatabaseAsync();
            var (threadId, _) = await SeedAsync(factory);
            using var client = factory.AuthenticatedClient("vote-owner");
            var token = await TokenAsync(client, $"/Discussion/{threadId}");

            // Try to use another user's ID
            using var response = await VoteAsync(client, threadId, token,
                ("target", "Discussion"), ("targetId", threadId.ToString()), ("value", "1"),
                ("ApplicationUserId", "vote-other"), ("userId", "vote-other"));

            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var vote = Assert.Single(await VotesAsync(factory));
            Assert.Equal("vote-owner", vote.ApplicationUserId);
        }

        [Fact(DisplayName = "Voting HTTP - invalid vote value is rejected")]
        public async Task InvalidValueRejected()
        {
            using var factory = new AuthenticationWebTestFactory(enableTestUser: true);
            await factory.InitializeDatabaseAsync();
            var (threadId, _) = await SeedAsync(factory);
            using var client = factory.AuthenticatedClient("vote-owner");
            var token = await TokenAsync(client, $"/Discussion/{threadId}");

            using var response = await VoteAsync(client, threadId, token,
                ("target", "Discussion"), ("targetId", threadId.ToString()), ("value", "7"));

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Empty(await VotesAsync(factory));
        }

        [Fact(DisplayName = "Voting HTTP - post from another discussion is rejected")]
        public async Task PostFromOtherDiscussionRejected()
        {
            using var factory = new AuthenticationWebTestFactory(enableTestUser: true);
            await factory.InitializeDatabaseAsync();
            var (threadId, otherPostId) = await SeedAsync(factory);
            using var client = factory.AuthenticatedClient("vote-owner");
            var token = await TokenAsync(client, $"/Discussion/{threadId}");

            using var response = await VoteAsync(client, threadId, token,
                ("target", "Post"), ("targetId", otherPostId.ToString()), ("value", "1"));

            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
            Assert.Empty(await VotesAsync(factory));
        }
    }
}
