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
using System.Net;
using Microsoft.AspNetCore.HttpOverrides;

namespace DiscussionBoard
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            string logPath = Path.Combine(builder.Environment.ContentRootPath, "Logs", "discussionboard-.json");

            builder.Configuration["Serilog:WriteTo:1:Args:configure:0:Args:path"] = logPath;

            builder.Services.AddSerilog((services, configuration) => configuration
                    .ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services));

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
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest);

            builder.Services.AddSingleton<ILogReader, JsonLogReader>();
            builder.Services.AddScoped<ForumService>();
            builder.Services.AddScoped<DiscussionThreadService>();
            builder.Services.AddScoped<PostService>();
            builder.Services.AddScoped<ApplicationStatisticsService>();
            builder.Services.AddScoped<VoteService>();
            builder.Services.AddScoped<IUserProfileService, UserProfileService>();
            builder.Services.AddScoped<IApplicationAuthorizationService, ApplicationAuthorizationService>();
            builder.Services.AddAuthorization(options =>
            {
                options.AddPolicy(ApplicationAuthorizationPolicies.IsOwnerOrAdmin, policy =>
                    policy.AddRequirements(new IsOwnerOrAdminRequirement()));
            });
            builder.Services.AddScoped<IAuthorizationHandler, IsOwnerOrAdminHandler>();

            builder.WebHost.ConfigureKestrel(options => options.AddServerHeader = false);

            string knownProxy = builder.Configuration.GetValue<string?>("KnownProxy") ?? "172.30.50.10";

            builder.Services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders =
                    ForwardedHeaders.XForwardedFor |
                    ForwardedHeaders.XForwardedProto;
                options.KnownProxies.Add(IPAddress.Parse(knownProxy));
                options.ForwardLimit = 1;
            });

            var app = builder.Build();

            using (var scope = app.Services.CreateScope())
            {
                try
                {
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    db.Database.Migrate();
                    app.Logger.LogInformation("Database migrations applied");
                }
                catch (Exception ex)
                {
                    app.Logger.LogCritical(ex, "Database migration failed");
                    throw;
                }

                if (app.Configuration.GetValue<bool>("StartupInitialization:Enabled"))
                {
                    try
                    {
                        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
                        if (!roles.RoleExistsAsync(ApplicationRoles.Admin).GetAwaiter().GetResult())
                        {
                            var result = roles.CreateAsync(new IdentityRole(ApplicationRoles.Admin))
                                .GetAwaiter().GetResult();
                            if (!result.Succeeded)
                                throw new InvalidOperationException("Unable to create Admin role");
                        }
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(ex, "Role initialization failed");
                        throw;
                    }

                    try
                    {
                        var email = app.Configuration["AdminAccount:Email"];
                        var password = app.Configuration["AdminAccount:Password"];
                        if (email is not null || password is not null)
                        {
                            if (string.IsNullOrWhiteSpace(email) ||
                                string.IsNullOrWhiteSpace(password) ||
                                !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(email))
                                throw new InvalidOperationException("Invalid administrator configuration");

                            var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                            var admin = users.FindByEmailAsync(email).GetAwaiter().GetResult();
                            if (admin is null)
                            {
                                admin = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
                                var created = users.CreateAsync(admin, password).GetAwaiter().GetResult();
                                if (!created.Succeeded)
                                    throw new InvalidOperationException("Administrator creation failed");

                                var assigned = users.AddToRoleAsync(admin, ApplicationRoles.Admin)
                                    .GetAwaiter().GetResult();
                                if (!assigned.Succeeded)
                                {
                                    var removed = users.DeleteAsync(admin).GetAwaiter().GetResult();
                                    if (!removed.Succeeded)
                                        throw new InvalidOperationException("Administrator cleanup failed; seek help");
                                    throw new InvalidOperationException("Administrator role assignment failed");
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        app.Logger.LogCritical(ex, "Administrator seeding failed");
                        throw;
                    }
                }
            }

            app.UseForwardedHeaders();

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

            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
                await DevelopmentSeedService.SeedAsync(app.Services);
            }

            else
            {
                app.UseExceptionHandler("/Error");
            }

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
