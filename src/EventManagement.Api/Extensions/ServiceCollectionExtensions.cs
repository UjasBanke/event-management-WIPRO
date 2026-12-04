using EventManagement.Application.Services;

namespace EventManagement.Api.Extensions;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers the application (use-case) layer.</summary>
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<SeatAllocator>();
        services.AddScoped<IEventService, EventService>();
        services.AddScoped<IBookingService, BookingService>();
        services.AddScoped<IReportService, ReportService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IReminderService, ReminderService>();
        return services;
    }
}
