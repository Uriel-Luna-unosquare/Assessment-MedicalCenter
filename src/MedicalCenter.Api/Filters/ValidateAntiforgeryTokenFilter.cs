using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace MedicalCenter.Api.Filters;

public sealed class ValidateAntiforgeryTokenFilter : IAsyncActionFilter
{
    private readonly IAntiforgery _antiforgery;

    public ValidateAntiforgeryTokenFilter(IAntiforgery antiforgery) => _antiforgery = antiforgery;

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        try
        {
            await _antiforgery.ValidateRequestAsync(context.HttpContext);
        }
        catch (AntiforgeryValidationException)
        {
            var problem = new ProblemDetails
            {
                Type = "https://medical-center.example/errors/invalid-antiforgery-token",
                Title = "Invalid antiforgery token",
                Status = StatusCodes.Status400BadRequest,
                Detail = "The request is missing a valid antiforgery token."
            };

            context.Result = new ObjectResult(problem)
            {
                StatusCode = StatusCodes.Status400BadRequest,
                ContentTypes = { "application/problem+json" }
            };
            return;
        }

        await next();
    }
}

[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
public sealed class ValidateAntiforgeryTokenAttribute : TypeFilterAttribute
{
    public ValidateAntiforgeryTokenAttribute() : base(typeof(ValidateAntiforgeryTokenFilter)) {}
}