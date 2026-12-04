using FleetFlow.Modules.Billing.Application;
using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Contracts.Invoices;
using FleetFlow.Modules.Billing.Contracts.Profile;
using FleetFlow.Modules.Billing.Contracts.Quotes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;

namespace FleetFlow.Modules.Billing.Api;

/// <summary>Endpoints REST de Billing bajo /api/billing (spec 004).</summary>
internal static class BillingEndpoints
{
    public static void MapBillingEndpoints(this RouteGroupBuilder billing)
    {
        var profile = billing.MapGroup("/profile");
        profile.MapGet("/", async Task<Results<Ok<BillingProfileDto>, NotFound>> (BillingProfileService service, CancellationToken ct) =>
                await service.GetAsync(ct) is { } dto ? TypedResults.Ok(dto) : TypedResults.NotFound())
            .RequireAuthorization(BillingModule.ReadPolicy);
        profile.MapPut("/", async Task<IResult> (SaveBillingProfileRequest request, BillingProfileService service, CancellationToken ct) =>
                ToResult(await service.SaveAsync(request, ct), TypedResults.Ok))
            .RequireAuthorization(BillingModule.AdminPolicy);

        var customers = billing.MapGroup("/customers").RequireAuthorization(BillingModule.ReadPolicy);
        customers.MapGet("/", async (CustomerService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)));
        customers.MapGet("/{id:guid}", async Task<Results<Ok<CustomerDto>, NotFound>> (Guid id, CustomerService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } dto ? TypedResults.Ok(dto) : TypedResults.NotFound());
        customers.MapPost("/", async Task<IResult> (SaveCustomerRequest request, CustomerService service, CancellationToken ct) =>
            ToResult(await service.CreateAsync(request, ct), dto => TypedResults.Created($"/api/billing/customers/{dto.Id}", dto)));
        customers.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveCustomerRequest request, CustomerService service, CancellationToken ct) =>
            ToResult(await service.UpdateAsync(id, request, ct), TypedResults.Ok));

        var invoices = billing.MapGroup("/invoices").RequireAuthorization(BillingModule.ReadPolicy);
        invoices.MapGet("/", async (int? year, int? month, InvoiceService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(year, month, ct)));
        invoices.MapGet("/{id:guid}", async Task<Results<Ok<InvoiceDto>, NotFound>> (Guid id, InvoiceService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } dto ? TypedResults.Ok(dto) : TypedResults.NotFound());
        invoices.MapGet("/{id:guid}/pdf", async Task<Results<FileContentHttpResult, NotFound>> (Guid id, InvoiceService service, CancellationToken ct) =>
            await service.GetPdfAsync(id, ct) is { } pdf
                ? TypedResults.File(pdf.Content, InvoiceDocument.ContentType, pdf.FileName)
                : TypedResults.NotFound());
        invoices.MapPost("/generate", async Task<IResult> (GenerateInvoicesRequest request, InvoiceGenerator generator, CancellationToken ct) =>
                ToResult(await generator.GenerateAsync(request.Year, request.Month, ct), TypedResults.Ok))
            .RequireAuthorization(BillingModule.AdminPolicy);

        // Presupuestos de servicios discrecionales (spec 024).
        var quotes = billing.MapGroup("/quotes").RequireAuthorization(BillingModule.ReadPolicy);
        quotes.MapGet("/", async (QuoteStatus? status, QuoteService service, CancellationToken ct) =>
            TypedResults.Ok(await service.ListAsync(status, ct)));
        quotes.MapGet("/{id:guid}", async Task<Results<Ok<QuoteDto>, NotFound>> (Guid id, QuoteService service, CancellationToken ct) =>
            await service.GetAsync(id, ct) is { } dto ? TypedResults.Ok(dto) : TypedResults.NotFound());
        quotes.MapPost("/", async Task<IResult> (SaveQuoteRequest request, QuoteService service, CancellationToken ct) =>
            ToResult(await service.CreateAsync(request, ct), dto => TypedResults.Created($"/api/billing/quotes/{dto.Id}", dto)));
        quotes.MapPut("/{id:guid}", async Task<IResult> (Guid id, SaveQuoteRequest request, QuoteService service, CancellationToken ct) =>
            ToResult(await service.UpdateAsync(id, request, ct), TypedResults.Ok));
        quotes.MapPost("/{id:guid}/send", async Task<IResult> (Guid id, QuoteService service, CancellationToken ct) =>
            ToResult(await service.SendAsync(id, ct), TypedResults.Ok));
        quotes.MapPost("/{id:guid}/status", async Task<IResult> (Guid id, ChangeQuoteStatusRequest request, QuoteService service, CancellationToken ct) =>
            ToResult(await service.ChangeStatusAsync(id, request, ct), TypedResults.Ok));
        quotes.MapPost("/{id:guid}/invoice", async Task<IResult> (Guid id, QuoteService service, CancellationToken ct) =>
            ToResult(await service.InvoiceAsync(id, ct), result => TypedResults.Created($"/api/billing/invoices/{result.InvoiceId}", result)));
        quotes.MapGet("/{id:guid}/pdf", async Task<IResult> (Guid id, QuoteService service, CancellationToken ct) =>
            ToResult(await service.GetPdfAsync(id, ct), pdf => TypedResults.File(pdf.Content, InvoiceDocument.ContentType, pdf.FileName)));
    }

    private static IResult ToResult<T>(BillingResult<T> result, Func<T, IResult> onSuccess) => result.Failure switch
    {
        BillingFailure.None => onSuccess(result.Value!),
        BillingFailure.Invalid => TypedResults.ValidationProblem(result.Errors!),
        BillingFailure.NotFound => TypedResults.NotFound(),
        BillingFailure.Conflict => TypedResults.Problem(title: "Conflicto", detail: result.Detail, statusCode: StatusCodes.Status409Conflict),
        _ => throw new InvalidOperationException($"Resultado inesperado: {result.Failure}"),
    };
}
