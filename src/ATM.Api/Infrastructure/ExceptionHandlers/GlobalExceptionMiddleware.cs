namespace ATM.Api.Infrastructure.ExceptionHandlers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ATM.Contracts.Constants;

public class GlobalExceptionMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionMiddleware> _logger;

    public GlobalExceptionMiddleware(RequestDelegate next, ILogger<GlobalExceptionMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext ctx)
    {
        try
        {
            await _next(ctx);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(ctx, ex);
        }
    }

    private static Task HandleExceptionAsync(HttpContext ctx, Exception exception)
    {
        ctx.Response.ContentType = "application/problem+json";

        var problemDetails = exception switch
        {
            DbUpdateConcurrencyException =>
                new ProblemDetails
                {
                    Status = 409,
                    Type = "https://api.example.com/errors/concurrency-conflict",
                    Title = "Concurrency Conflict",
                    Detail = "Account was modified by another request. Please retry.",
                    Instance = ctx.Request.Path
                },

            InvalidOperationException when exception.Message.Contains("not found") =>
                new ProblemDetails
                {
                    Status = 404,
                    Type = "https://api.example.com/errors/account-not-found",
                    Title = "Account Not Found",
                    Detail = exception.Message,
                    Instance = ctx.Request.Path
                },

            InvalidOperationException when exception.Message.Contains("Insufficient funds") =>
                new ProblemDetails
                {
                    Status = 400,
                    Type = "https://api.example.com/errors/insufficient-funds",
                    Title = "Insufficient Funds",
                    Detail = exception.Message,
                    Instance = ctx.Request.Path
                },

            ArgumentException =>
                new ProblemDetails
                {
                    Status = 400,
                    Type = "https://api.example.com/errors/validation-error",
                    Title = "Validation Error",
                    Detail = exception.Message,
                    Instance = ctx.Request.Path
                },

            _ =>
                new ProblemDetails
                {
                    Status = 500,
                    Type = "https://api.example.com/errors/internal-server-error",
                    Title = "Internal Server Error",
                    Detail = "An unexpected error occurred. Please try again.",
                    Instance = ctx.Request.Path
                }
        };

        ctx.Response.StatusCode = problemDetails.Status ?? 500;
        return ctx.Response.WriteAsJsonAsync(problemDetails);
    }
}
