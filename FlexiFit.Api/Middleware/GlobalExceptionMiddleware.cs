using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.EntityFrameworkCore;
using FirebaseAdmin.Auth;

namespace FlexiFit.Api.Middleware;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;
    private readonly IWebHostEnvironment _environment;

    public GlobalExceptionMiddleware(
        RequestDelegate next,
        ILogger<GlobalExceptionMiddleware> logger,
        IWebHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            // I-pass ang request sa susunod na middleware
            await _next(context);
        }
        catch (Exception ex)
        {
            // Hawakan ang error at i-log
            _logger.LogError(ex, "Unhandled exception: {Message}", ex.Message);

            // IPASA ANG _environment DITO
            await HandleExceptionAsync(context, ex);
        }
    }

    private Task HandleExceptionAsync(HttpContext context, Exception exception)
    {
        context.Response.ContentType = "application/json";

        var (statusCode, message, errorCode) = MapException(exception);

        context.Response.StatusCode = statusCode;

        var response = new
        {
            statusCode,
            errorCode,
            message,
            // Stack trace ONLY in development
            details = _environment.IsDevelopment() ? exception.StackTrace : null
        };

        var options = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        };

        return context.Response.WriteAsync(
            JsonSerializer.Serialize(response, options));
    }

    private static (int statusCode, string message, string errorCode) MapException(Exception ex)
    {
        // ── AUTHENTICATION / AUTHORIZATION ──
        if (ex is FirebaseAuthException)
        {
            return (401, "Session expired. Please log in again.", "TOKEN_EXPIRED");
        }

        if (ex is UnauthorizedAccessException)
        {
            return (401, "You are unauthorized to perform this action.", "UNAUTHORIZED");
        }

        // ── NOT FOUND ──
        if (ex is KeyNotFoundException)
        {
            return (404, ex.Message, "NOT_FOUND");
        }

        // ── CONFLICT (unique constraint violations) ──
        if (ex is DbUpdateException dbEx)
        {
            if (dbEx.InnerException is Npgsql.PostgresException pgEx
                && pgEx.SqlState == "23505")
            {
                return (409, "Resource already exists.", "CONFLICT");
            }
            return (500, "Database update failed.", "DB_ERROR");
        }

        // ── BAD REQUEST (validation / business rules) ──
        if (ex is ArgumentException)
        {
            return (400, ex.Message, "INVALID_ARGUMENT");
        }

        // Business logic with explicit message (e.g., "Workout already completed")
        if (ex is InvalidOperationException)
        {
            var msg = ex.Message.ToLower();
            if (msg.Contains("already") || msg.Contains("not allowed") ||
                msg.Contains("invalid") || msg.Contains("must"))
            {
                return (400, ex.Message, "INVALID_OPERATION");
            }
            // System-level InvalidOperationException (like Npgsql strategy) → 500
            return (500, "An internal error occurred.", "INTERNAL_ERROR");
        }

        // ── FALLBACK: 500 ──
        return (500, "An unexpected error occurred. Please try again later.", "INTERNAL_ERROR");
    }
}