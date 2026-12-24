using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace MedicalCenter.Api.Middleware;

public sealed class ProblemDetailsMiddleware
{
    private readonly RequestDelegate _next;

    public ProblemDetailsMiddleware(RequestDelegate next) => _next = next;

    public async Task InvokeAsync(HttpContext context)
    {
        await _next(context);

        if (context.Response.HasStarted ||
            context.Response.StatusCode is < 400 or >= 500 ||
            context.Response.ContentLength is > 0)
        {
            return;
        }

        var status = context.Response.StatusCode;
        var problem = new ProblemDetails
        {
Type = status switch
            {
                StatusCodes.Status401Unauthorized => "https://medical-center.example/errors/unauthorized",
                StatusCodes.Status403Forbidden => "https://medical-center.example/errors/forbidden",
                StatusCodes.Status404NotFound => "https://medical-center.example/errors/not-found",
                StatusCodes.Status405MethodNotAllowed => "https://medical-center.example/errors/method-not-allowed",
                _ => $"https://medical-center.example/errors/http-{status}"
            },
            Title = status switch
            {
                StatusCodes.Status401Unauthorized => "Unauthorized",
                StatusCodes.Status403Forbidden => "Forbidden",
                StatusCodes.Status404NotFound => "Not Found",
                StatusCodes.Status405MethodNotAllowed => "Method Not Allowed",
                _ => "Request failed"
            },
            Status = status,
            Detail = status switch
            {
                StatusCodes.Status401Unauthorized => "Authentication is required.",
                StatusCodes.Status403Forbidden => "You do not have permission to perform this action.",
                StatusCodes.Status404NotFound => "The requested resource was not found.",
                StatusCodes.Status405MethodNotAllowed => "The HTTP method is not allowed for this endpoint.",
                _ => "The request was invalid."
            },
            Instance = context.Request.Path
        };

        var json = JsonSerializer.Serialize(problem, JsonSerializerOptions.Web);
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(json);
    }
}

public static class ProblemDetailsMiddlewareExtensions
{
    public static IApplicationBuilder UseProblemDetails(this IApplicationBuilder app)
        => app.UseMiddleware<ProblemDetailsMiddleware>();
}