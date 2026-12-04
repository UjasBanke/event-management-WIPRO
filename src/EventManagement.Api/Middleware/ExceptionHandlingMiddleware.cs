using System.Text.Json;
using EventManagement.Application.Exceptions;
using EventManagement.Domain.Common;
using Microsoft.AspNetCore.Mvc;

namespace EventManagement.Api.Middleware;

/// <summary>Turns application exceptions into consistent RFC 7807 problem responses.</summary>
public sealed class ExceptionHandlingMiddleware
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex) when (!context.RequestAborted.IsCancellationRequested)
        {
            var (status, title, detail) = Map(ex);
            if (status >= 500) _logger.LogError(ex, "Unhandled exception for {Path}", context.Request.Path);

            if (context.Response.HasStarted) throw;
            context.Response.Clear();
            context.Response.StatusCode = status;
            context.Response.ContentType = "application/problem+json";
            await context.Response.WriteAsync(JsonSerializer.Serialize(
                new ProblemDetails { Status = status, Title = title, Detail = detail }, Json));
        }
    }

    private static (int Status, string Title, string Detail) Map(Exception ex) => ex switch
    {
        NotFoundException e => (404, "Not found", e.Message),
        ConflictException e => (409, "Conflict", e.Message),
        ForbiddenException e => (403, "Forbidden", e.Message),
        UnauthorizedAppException e => (401, "Unauthorized", e.Message),
        ConcurrencyException => (409, "Please retry", "Too many people are booking this event right now. Please try again."),
        DomainException e => (400, "Request not allowed", e.Message),
        _ => (500, "Server error", "Something went wrong on our side. Please try again later.")
    };
}
