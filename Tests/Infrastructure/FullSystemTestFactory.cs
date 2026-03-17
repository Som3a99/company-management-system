using ERP.BLL.Interfaces;
using ERP.DAL.Data.Contexts;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Tests.Infrastructure
{
    /// <summary>
    /// WebApplicationFactory pre-loaded with full system seed data
    /// for end-to-end automated test scenarios matching the manual QA plan.
    /// </summary>
    public class FullSystemTestFactory : WebApplicationFactory<ERP.PL.Program>
    {
        private readonly string _dbName = $"erp-full-{Guid.NewGuid():N}";
        private bool _seeded;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureServices(services =>
            {
                // Replace the real database with an isolated in-memory instance
                services.RemoveAll(typeof(DbContextOptions<ApplicationDbContext>));
                services.RemoveAll(typeof(ApplicationDbContext));

                services.AddDbContext<ApplicationDbContext>(options =>
                    options.UseInMemoryDatabase(_dbName));

                // Replace authentication with the test scheme
                services.AddAuthentication(options =>
                {
                    options.DefaultAuthenticateScheme = TestAuthHandler.AuthScheme;
                    options.DefaultChallengeScheme = IdentityConstants.ApplicationScheme;
                    options.DefaultForbidScheme = TestAuthHandler.AuthScheme;
                }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.AuthScheme, _ => { });

                // Allow HTTP cookies in non-HTTPS test host
                services.PostConfigure<AntiforgeryOptions>(opts =>
                    opts.Cookie.SecurePolicy = CookieSecurePolicy.None);

                services.PostConfigure<CookieAuthenticationOptions>(
                    IdentityConstants.ApplicationScheme,
                    opts => opts.Cookie.SecurePolicy = CookieSecurePolicy.None);

                // Replace ICacheService with passthrough for deterministic tests
                services.RemoveAll<ICacheService>();
                services.AddSingleton<ICacheService, PassthroughCacheService>();
            });
        }

        protected override IHost CreateHost(IHostBuilder builder)
        {
            var host = base.CreateHost(builder);

            if (!_seeded)
            {
                using var scope = host.Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.Database.EnsureCreated();
                FullSystemTestHelper.SeedFullSystem(db);
                _seeded = true;
            }

            return host;
        }
    }
}
