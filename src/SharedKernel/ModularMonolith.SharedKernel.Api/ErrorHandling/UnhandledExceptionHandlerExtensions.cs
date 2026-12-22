namespace ModularMonolith.SharedKernel.Api.ErrorHandling;

/// <summary>Registers the one answer for an exception nobody handled.</summary>
public static class UnhandledExceptionHandlerExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>
        /// Registers <see cref="UnhandledExceptionHandler"/>. The host puts
        /// <c>UseExceptionHandler()</c> first in its pipeline for it to run.
        /// </summary>
        /// <returns>The same service collection, for chaining.</returns>
        public IServiceCollection AddUnhandledExceptionHandler()
        {
            ArgumentNullException.ThrowIfNull(services);

            // The parameterless UseExceptionHandler() refuses to start without these services.
            services.AddProblemDetails();

            return services.AddExceptionHandler<UnhandledExceptionHandler>();
        }
    }
}
