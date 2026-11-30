using FleetFlow.Modules.Billing.Contracts.Customers;
using FleetFlow.Modules.Billing.Domain;
using FleetFlow.Modules.Billing.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace FleetFlow.Modules.Billing.Application;

/// <summary>Casos de uso de clientes. El filtro global del DbContext ya limita todo a la empresa actual.</summary>
internal sealed class CustomerService(BillingDbContext db)
{
    private const string DuplicateName = "Ya existe un cliente con ese nombre en la empresa.";

    public async Task<IReadOnlyList<CustomerDto>> ListAsync(CancellationToken ct) =>
        (await db.Customers.AsNoTracking().OrderBy(c => c.NormalizedName).ToListAsync(ct))
            .Select(c => c.ToDto())
            .ToList();

    public async Task<CustomerDto?> GetAsync(Guid id, CancellationToken ct) =>
        (await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct))?.ToDto();

    public async Task<BillingResult<CustomerDto>> CreateAsync(SaveCustomerRequest request, CancellationToken ct)
    {
        var errors = BillingValidator.Validate(request);
        if (errors.Count > 0)
        {
            return BillingResult<CustomerDto>.Invalid(errors);
        }

        var tenantId = db.CurrentTenantId ?? throw new InvalidOperationException("No hay empresa en el contexto.");
        if (await NameInUseAsync(request.Name!, exceptId: null, ct))
        {
            return BillingResult<CustomerDto>.Conflict(DuplicateName);
        }

        var customer = Customer.Create(tenantId, request.Name!, request.TaxId, request.Email!, request.Address, Tariffs(request));
        db.Customers.Add(customer);
        return await SaveAsync(customer, ct);
    }

    public async Task<BillingResult<CustomerDto>> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken ct)
    {
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (customer is null)
        {
            return BillingResult<CustomerDto>.NotFound();
        }

        var errors = BillingValidator.Validate(request);
        if (errors.Count > 0)
        {
            return BillingResult<CustomerDto>.Invalid(errors);
        }

        if (await NameInUseAsync(request.Name!, exceptId: id, ct))
        {
            return BillingResult<CustomerDto>.Conflict(DuplicateName);
        }

        customer.Update(request.Name!, request.TaxId, request.Email!, request.Address, Tariffs(request));
        return await SaveAsync(customer, ct);
    }

    private static IEnumerable<Tariff> Tariffs(SaveCustomerRequest request) => (request.Tariffs ?? []).Select(t => t.ToDomain());

    private Task<bool> NameInUseAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var normalized = Customer.Normalize(name);
        return db.Customers.AnyAsync(c => c.NormalizedName == normalized && c.Id != exceptId, ct);
    }

    private async Task<BillingResult<CustomerDto>> SaveAsync(Customer customer, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return BillingResult<CustomerDto>.Ok(customer.ToDto());
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Dos altas simultáneas con el mismo nombre: el índice único decide.
            return BillingResult<CustomerDto>.Conflict(DuplicateName);
        }
    }
}
