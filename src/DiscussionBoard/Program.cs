using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using DiscussionBoard.Authorization;
using DiscussionBoard.Data;
using DiscussionBoard.Models;
using DiscussionBoard.Services;
using Serilog;
using Serilog.Formatting.Compact;
using Microsoft.AspNetCore.Authorization;
using System.Security.Cryptography;

namespace DiscussionBoard
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Get the location of the Logs folder for SeriLog
            string logPath = Path.Combine(builder.Environment.ContentRootPath, "Logs", "discussionboard-.json");

            builder.Configuration["Serilog:WriteTo:1:Args:path"] = logPath;

            builder.Services.AddSerilog((services, configuration) => configuration
                    .ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services));

            // builder.Services.AddSerilog((services, configuration) => configuration
            //     .WriteTo.Console()
            //     .WriteTo.File(
            //         new RenderedCompactJsonFormatter(),
            //         logPath,
            //         rollingInterval: RollingInterval.Day,
            //         shared: true)


            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ??
                                   throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlite(connectionString));

            builder.Services.AddDatabaseDeveloperPageExceptionFilter();

            builder.Services.AddDefaultIdentity<ApplicationUser>(options =>
                    options.SignIn.RequireConfirmedAccount = !builder.Environment.IsDevelopment())
                .AddRoles<IdentityRole>()
                .AddEntityFrameworkStores<ApplicationDbContext>();

            builder.Services.AddRazorPages(options =>
            {
                options.Conventions.AuthorizeFolder("/Forums");
                options.Conventions.AuthorizeFolder("/Discussions");
                options.Conventions.AuthorizePage("/MyProfile");
            });

            builder.Services.AddAntiforgery(options =>
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always);

            builder.Services.AddSingleton<ILogReader, JsonLogReader>();

            builder.Services.AddScoped<ForumService>();
            builder.Services.AddScoped<DiscussionThreadService>();
            builder.Services.AddScoped<PostService>();
            builder.Services.AddScoped<IUserProfileService, UserProfileService>();
            builder.Services.AddScoped<IApplicationAuthorizationService, ApplicationAuthorizationService>();
            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy(ApplicationAuthorizationPolicies.IsOwnerOrAdmin, policy =>
                    policy.AddRequirements(new IsOwnerOrAdminRequirement()));
            });
            builder.Services.AddScoped<IAuthorizationHandler, IsOwnerOrAdminHandler>();

            builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

            var app = builder.Build();

            app.Use(async (context, next) =>
            {
                var nonce = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
                context.Items["CspNonce"] = nonce;

                var headers = context.Response.Headers;
                headers["Content-Security-Policy"] =
                    "default-src 'self'; " +
                    $"script-src 'self' 'nonce-{nonce}'; " +
                    "style-src 'self'; " +
                    "img-src 'self' data:; " +
                    "font-src 'self'; " +
                    "connect-src 'self'; " +
                    "object-src 'none'; " +
                    "base-uri 'self'; " +
                    "form-action 'self'; " +
                    "frame-ancestors 'none'";
                headers["X-Frame-Options"] = "DENY";
                headers["X-Content-Type-Options"] = "nosniff";
                headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

                await next();
            });

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();

               // DevelopmentSeedService.SeedAsync(app.Services).GetAwaiter().GetResult();
               await DevelopmentSeedService.SeedAsync(app.Services);
            }
            else
            {
                app.UseExceptionHandler("/Error");
                // The default HSTS value is 30 days.
                // You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }

            app.UseHttpsRedirection();

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.MapStaticAssets();

            app.MapRazorPages()
                .WithStaticAssets();

            // if (args.Contains("--bootstrap-admin", StringComparer.Ordinal))
            // {
            //     if (!app.Environment.IsDevelopment())
            //     {
            //         throw new InvalidOperationException("This bootstrap tool is Admin only.");
            //     }
            //
            //     await AdminBootstrapper.BootstrapAsync(
            //         app.Services,
            //         app.Configuration["BootstrapAdmin:Email"]
            //     );
            //     return;
            // }

            app.Run();
        }
    }
}
