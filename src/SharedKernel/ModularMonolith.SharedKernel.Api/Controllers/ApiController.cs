using ErrorOr;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.Extensions.DependencyInjection;

namespace ModularMonolith.SharedKernel.Api.Controllers;

/// <summary>
/// Base controller for every module's endpoints. It maps an <see cref="Error"/> to a response in
/// one place, so no module decides its own status codes.
/// </summary>
[Authorize]
[ApiController]
public abstract class ApiController : ControllerBase
{
    private ISender? _sender;

    /// <summary>Dispatches commands and queries to their handlers.</summary>
    protected ISender Sender =>
        _sender ??= HttpContext.RequestServices.GetRequiredService<ISender>();

    /// <summary>
    /// Turns a list of errors into a response. All-validation errors become a validation problem;
    /// anything else becomes a problem response built from the first error.
    /// </summary>
    /// <param name="errors">The errors to render.</param>
    /// <returns>The response.</returns>
    protected ActionResult Problem(IReadOnlyList<Error> errors)
    {
        ArgumentNullException.ThrowIfNull(errors);

        if (errors.Count == 0)
        {
            return Problem();
        }

        return errors.All(error => error.Type == ErrorType.Validation)
            ? ValidationProblem(errors)
            : Problem(errors[0]);
    }

    private static void AddMetadata(IDictionary<string, object?> extensions, Error error)
    {
        if (error.Metadata is null)
        {
            return;
        }

        foreach (var (key, value) in error.Metadata)
        {
            extensions[key] = value;
        }
    }

    private ObjectResult Problem(Error error)
    {
        var statusCode = error.NumericType switch
        {
            (int)ErrorType.Conflict => StatusCodes.Status409Conflict,
            (int)ErrorType.Validation => StatusCodes.Status400BadRequest,
            (int)ErrorType.NotFound => StatusCodes.Status404NotFound,
            (int)ErrorType.Unauthorized => StatusCodes.Status401Unauthorized,
            (int)ErrorType.Forbidden => StatusCodes.Status403Forbidden,
            >= 400 and < 600 => error.NumericType,
            _ => StatusCodes.Status500InternalServerError,
        };

        var result = Problem(statusCode: statusCode, title: error.Description);

        if (result.Value is ProblemDetails problemDetails)
        {
            problemDetails.Extensions["code"] = error.Code;
            AddMetadata(problemDetails.Extensions, error);
        }

        return result;
    }

    private ActionResult ValidationProblem(IReadOnlyList<Error> errors)
    {
        var modelState = new ModelStateDictionary();

        foreach (var error in errors)
        {
            modelState.AddModelError(error.Code, error.Description);
        }

        var result = ValidationProblem(modelState);

        if (result is ObjectResult { Value: ValidationProblemDetails problemDetails })
        {
            foreach (var error in errors)
            {
                AddMetadata(problemDetails.Extensions, error);
            }
        }

        return result;
    }
}
