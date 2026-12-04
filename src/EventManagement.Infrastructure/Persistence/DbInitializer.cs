using EventManagement.Domain.Common;
using EventManagement.Domain.Entities;
using EventManagement.Domain.Enums;
using EventManagement.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventManagement.Infrastructure.Persistence;

/// <summary>Creates/updates the schema, the three roles, the Super Admin and (optionally) demo data.</summary>
public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var config = sp.GetRequiredService<IConfiguration>();
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("DbInitializer");
        var db = sp.GetRequiredService<AppDbContext>();

        // Once you have generated EF migrations (see docs/AZURE_DEPLOYMENT.md) they are applied on SQL Server.
        // Without migrations (or on SQLite for local dev) the schema is created directly from the model.
        if (db.Database.IsSqlServer() && db.Database.GetMigrations().Any())
            await db.Database.MigrateAsync(ct);
        else
            await db.Database.EnsureCreatedAsync(ct);

        var roles = sp.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        foreach (var role in Roles.All)
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole<Guid>(role));

        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();

        var adminEmail = config["Seed:AdminEmail"];
        var adminPassword = config["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            if (await users.FindByEmailAsync(adminEmail) is null)
            {
                var admin = await CreateUserAsync(users, "System Administrator", adminEmail, adminPassword, Roles.SuperAdmin);
                logger.LogInformation("Seeded Super Admin {Email} ({Id})", adminEmail, admin.Id);
            }
        }
        else
        {
            logger.LogWarning("Seed:AdminEmail / Seed:AdminPassword are not set - no Super Admin was created.");
        }

        if (config.GetValue<bool>("Seed:DemoData"))
            await SeedDemoDataAsync(users, db, config, logger, ct);
    }

    private static async Task<ApplicationUser> CreateUserAsync(UserManager<ApplicationUser> users, string name, string email, string password, string role)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(), UserName = email, Email = email, EmailConfirmed = true,
            FullName = name, IsActive = true, CreatedAtUtc = DateTime.UtcNow
        };
        var created = await users.CreateAsync(user, password);
        if (!created.Succeeded)
            throw new InvalidOperationException($"Could not seed {email}: {string.Join(" ", created.Errors.Select(e => e.Description))}");
        await users.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedDemoDataAsync(UserManager<ApplicationUser> users, AppDbContext db, IConfiguration config, ILogger logger, CancellationToken ct)
    {
        var demoPassword = config["Seed:DemoPassword"] ?? "Demo@12345";
        var organiser = await users.FindByEmailAsync("organiser@xyzevents.com")
                        ?? await CreateUserAsync(users, "Olivia Organiser", "organiser@xyzevents.com", demoPassword, Roles.Organiser);
        if (await users.FindByEmailAsync("participant@xyzevents.com") is null)
            await CreateUserAsync(users, "Priya Participant", "participant@xyzevents.com", demoPassword, Roles.Participant);

        var now = DateTime.UtcNow.Date.AddHours(10);
        Event Make(string title, string description, EventCategory cat, string place, int startsInDays, int hours, int capacity, bool publish)
        {
            var ev = new Event(title, description, cat, place, now.AddDays(startsInDays), now.AddDays(startsInDays).AddHours(hours), capacity, organiser.Id);
            if (publish) ev.Publish();
            return ev;
        }

        var demo = new[]
        {
            Make("Azure Fundamentals Bootcamp", "Two-day hands-on introduction to Azure: App Service, Azure SQL and GitHub Actions.", EventCategory.Training, "Hyderabad - Hall A", 7, 8, 30, true),
            Make("Annual Tech Conference 2027", "Keynotes, breakout tracks and a partner expo.", EventCategory.Conference, "Bengaluru Convention Centre", 21, 9, 300, true),
            Make("Intro to .NET 8 APIs (Webinar)", "Build and secure a Web API with JWT in 60 minutes.", EventCategory.Webinar, "Online - Teams", 3, 1, 2, true),
            Make("48-hour Hackathon", "Build something useful for our events platform.", EventCategory.Hackathon, "Pune Innovation Lab", 30, 48, 60, true),
            Make("Cultural Evening", "Music, food and games with the whole team.", EventCategory.Cultural, "Mumbai Rooftop", 14, 4, 80, false),
            Make("Clean Architecture Masterclass", "Layers, dependency rule and testing strategy for real-world .NET solutions.", EventCategory.Workshop, "Chennai - Lab 2", 5, 6, 3, true),
            Make("GitHub Actions CI/CD Workshop", "Build, test and deploy a .NET app to Azure with a fully automated pipeline.", EventCategory.Workshop, "Online - Teams", 9, 3, 40, true),
            Make("AI for Developers Summit", "Practical LLM, RAG and agent patterns from engineers shipping them in production.", EventCategory.Conference, "Hyderabad Tech Park", 18, 8, 150, true),
            Make("Cloud Security Essentials", "Identity, secrets, network rules and monitoring for Azure workloads.", EventCategory.Training, "Bengaluru - Hall C", 11, 7, 25, true),
            Make("React vs Blazor: Live Debate", "Two teams, one product brief - which frontend wins? Audience votes live.", EventCategory.Webinar, "Online - YouTube Live", 2, 2, 500, true),
            Make("Code Sprint: 6-hour Hackathon", "Solve algorithmic challenges in teams of two. Prizes for the top three.", EventCategory.Hackathon, "Pune Innovation Lab", 12, 6, 20, true),
            Make("SQL Performance Tuning Clinic", "Bring your slow queries. Learn indexes, execution plans and EF Core pitfalls.", EventCategory.Workshop, "Online - Teams", 6, 3, 2, true),
            Make("Leadership in Tech Fireside Chat", "An hour with engineering leaders on growing teams and careers.", EventCategory.Conference, "Delhi - Auditorium", 40, 2, 200, true),
            Make("Docker & Kubernetes Bootcamp", "Containers to clusters in two days. Draft - agenda being finalised.", EventCategory.Training, "Hyderabad - Hall B", 35, 16, 35, false)
        };
        // Idempotent: only add demo events whose title is not already in the database.
        var existing = (await db.Events.Select(e => e.Title).ToListAsync(ct)).ToHashSet();
        db.Events.AddRange(demo.Where(e => !existing.Contains(e.Title)));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded demo users and events.");
    }
}
