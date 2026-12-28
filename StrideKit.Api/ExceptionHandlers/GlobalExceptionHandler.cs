using Microsoft.AspNetCore.Diagnostics;
using StrideKit.Application.Exceptions;
using StrideKit.Domain.Exceptions;

namespace StrideKit.Api.ExceptionHandlers
{
    public sealed class GlobalExceptionHandler : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler> _logger;

        public GlobalExceptionHandler(ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
        {
            var (status, detail) = exception switch
            {
                //Domain Errors
                DomainValidationException => (StatusCodes.Status400BadRequest, exception.Message),
                ArchivedShoeException => (StatusCodes.Status409Conflict, exception.Message),
                ShoeHistoryConflictException => (StatusCodes.Status409Conflict, exception.Message),
                //Application Errors
                MissingRunOwnerException => (StatusCodes.Status401Unauthorized, exception.Message),
                RegistrationFailedException registration => (StatusCodes.Status400BadRequest,
                    registration.Errors.Count > 0 ? string.Join(" ", registration.Errors) : registration.Message),
                LoginFailedException => (StatusCodes.Status400BadRequest, exception.Message),
                //Other Errors
                KeyNotFoundException => (StatusCodes.Status404NotFound, "The requested resource was not found."),
                ArgumentOutOfRangeException { ParamName: "id" } =>
                    (StatusCodes.Status400BadRequest, "The ID must be greater than zero."),
                _ => (StatusCodes.Status500InternalServerError, "An unexpected error occurred.")
            };

            if (status == StatusCodes.Status500InternalServerError)
                _logger.LogError(exception, "Unhandled exception processing {Path}", httpContext.Request.Path);

            await Results.Problem(statusCode: status, detail: detail).ExecuteAsync(httpContext);
            return true;
        }
    }
}
