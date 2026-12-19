using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seasbroker.Modules.Charter.Application;

namespace Seasbroker.Modules.Charter;

public static class DependencyInjection
{
    public static IServiceCollection AddCharterModule(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();

        services.AddScoped<ICharterSettings, CharterSettings>();
        services.AddScoped<ICharterUser, CharterUser>();
        services.AddScoped<ICharterVesselService, CharterVesselService>();
        services.AddScoped<ICharterMatchingService, CharterMatchingService>();
        services.AddScoped<ICharterNotifier, CharterNotifier>();
        services.AddSingleton<ICharterEmailSender, SmtpCharterEmailSender>();
        services.AddScoped<CharterMapper>();
        services.AddScoped<ICharterRequestService, CharterRequestService>();
        services.AddScoped<ICharterQuotationService, CharterQuotationService>();
        services.AddScoped<ICharterBookingService, CharterBookingService>();
        services.AddScoped<ICharterAdminService, CharterAdminService>();
        services.AddScoped<ICharterChatService, CharterChatService>();

        services.AddHostedService<CharterRuleSeeder>();
        services.AddHostedService<VesselDocumentReminder>();
        services.AddHostedService<Application.Ais.AisStreamTracker>();

        services.AddExceptionHandler<CharterExceptionHandler>();
        services.AddProblemDetails();

        return services;
    }

    public static IMvcBuilder AddCharterModuleControllers(this IMvcBuilder mvcBuilder) =>
        mvcBuilder.AddApplicationPart(typeof(DependencyInjection).Assembly);
}

public static class CharterModuleApplicationBuilderExtensions
{
    public static WebApplication UseCharterModule(this WebApplication app)
    {
        app.UseExceptionHandler();
        return app;
    }
}

public class CharterExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken ct)
    {
        ErrorResponse? response = exception switch
        {
            CharterException ex => new ErrorResponse
            {
                Message = ex.Message,
                Status = ex.StatusCode,
                Data = string.IsNullOrWhiteSpace(ex.Details) ? new { } : new { details = ex.Details },
            },
            // Two people changed the same booking at once: the second one loses.
            DbUpdateConcurrencyException when httpContext.Request.Path.StartsWithSegments("/api/charter") => new ErrorResponse
            {
                Message = "This record was changed by someone else. Reload and try again.",
                Status = StatusCodes.Status409Conflict,
            },
            // Unique-index races (e.g. two quotation requests for the same vessel) surface as 409, not 500.
            DbUpdateException when httpContext.Request.Path.StartsWithSegments("/api/charter") => new ErrorResponse
            {
                Message = "The change conflicts with existing data. Reload and try again.",
                Status = StatusCodes.Status409Conflict,
            },
            _ => null,
        };

        if (response is null) return false;

        httpContext.Response.StatusCode = response.Status;
        await httpContext.Response.WriteAsJsonAsync(response, ct);
        return true;
    }
}
