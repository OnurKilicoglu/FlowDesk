using FlowDesk.Application.Activity;
using FlowDesk.Application.Common;
using FlowDesk.Application.Realtime;
using FlowDesk.Domain.Auditing;
using FlowDesk.Domain.Customers;
using Microsoft.EntityFrameworkCore;

namespace FlowDesk.Application.Customers;

public sealed class CustomerService(
    IAppDbContext db, ITenantContext tenant, ActivityRecorder activity, TimeProvider clock)
{
    public Task<PagedResult<CustomerListItem>> ListAsync(CustomerQuery query, CancellationToken ct)
    {
        var customers = db.Customers.AsNoTracking().Where(c => (c.ArchivedAt != null) == query.Archived);
        if (query.Status is { } status)
            customers = customers.Where(c => c.Status == status);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            customers = customers.Where(c => TextSearch.Fold(
                    c.CompanyName + " " + (c.ContactName ?? "") + " " + (c.Email ?? "") + " " + (c.Industry ?? ""))
                .Contains(TextSearch.Fold(term)));
        }

        // The id breaks ties, otherwise equal rows could repeat or vanish between pages.
        var sorted = (query.Sort, query.Descending) switch
        {
            (CustomerSort.CreatedAt, false) => customers.OrderBy(c => c.CreatedAt).ThenBy(c => c.Id),
            (CustomerSort.CreatedAt, true) => customers.OrderByDescending(c => c.CreatedAt).ThenBy(c => c.Id),
            (_, true) => customers.OrderByDescending(c => TextSearch.Fold(c.CompanyName)).ThenBy(c => c.Id),
            _ => customers.OrderBy(c => TextSearch.Fold(c.CompanyName)).ThenBy(c => c.Id)
        };
        return sorted.Select(c => new CustomerListItem(
                c.Id, c.CompanyName, c.ContactName, c.Email, c.Industry, c.Status,
                db.Projects.Count(p => p.CustomerId == c.Id), c.CreatedAt))
            .ToPageAsync(query, ct);
    }

    /// <summary>Every current customer, for choosing one in a form.</summary>
    public Task<List<CustomerOption>> OptionsAsync(CancellationToken ct) =>
        db.Customers.Where(c => c.ArchivedAt == null)
            .OrderBy(c => TextSearch.Fold(c.CompanyName)).ThenBy(c => c.Id)
            .Select(c => new CustomerOption(c.Id, c.CompanyName)).ToListAsync(ct);

    public async Task<CustomerDto> GetAsync(Guid id, CancellationToken ct) => await ToDtoAsync(await FindAsync(id, ct), ct);

    public async Task<CustomerDto> CreateAsync(SaveCustomerRequest request, CancellationToken ct)
    {
        await RequireFreeNameAsync(request.CompanyName, null, ct);
        var customer = new Customer(
            tenant.RequireWorkspaceId(), request.CompanyName, request.Status!.Value, clock.GetUtcNow());
        customer.Update(ToDetails(request), clock.GetUtcNow());
        db.Customers.Add(customer);
        Record("customer.created", customer);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(customer, ct);
    }

    public async Task<CustomerDto> UpdateAsync(Guid id, SaveCustomerRequest request, CancellationToken ct)
    {
        var customer = await FindAsync(id, ct);
        await RequireFreeNameAsync(request.CompanyName, id, ct);
        var before = (customer.CompanyName, customer.Status, customer.Industry, customer.ContactName, customer.Email,
            customer.Phone, customer.Address, customer.Notes);
        customer.Update(ToDetails(request), clock.GetUtcNow());
        var changes = new ChangeSet()
            .Add("Name", before.CompanyName, customer.CompanyName)
            .Add("Status", before.Status, customer.Status)
            .Add("Industry", before.Industry, customer.Industry)
            .AddHidden("Contact", before.ContactName, customer.ContactName)
            .AddHidden("Email", before.Email, customer.Email)
            .AddHidden("Phone", before.Phone, customer.Phone)
            .AddHidden("Address", before.Address, customer.Address)
            .AddHidden("Notes", before.Notes, customer.Notes);
        if (!changes.IsEmpty)
            Record("customer.updated", customer, changes);
        await db.SaveChangesAsync(ct);
        return await ToDtoAsync(customer, ct);
    }

    public async Task SetArchivedAsync(Guid id, bool archived, CancellationToken ct)
    {
        var customer = await FindAsync(id, ct);
        if (archived)
            customer.Archive(clock.GetUtcNow());
        else
            customer.Restore();
        Record(archived ? "customer.archived" : "customer.restored", customer);
        await db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Only for customers without projects. The restricting foreign key guarantees it even if
    /// a project is added between this check and the delete.
    /// </summary>
    public async Task DeleteAsync(Guid id, CancellationToken ct)
    {
        var customer = await FindAsync(id, ct);
        if (await db.Projects.AnyAsync(p => p.CustomerId == id, ct))
            throw new ConflictException("customer_has_projects", "This customer has projects. Archive it instead.");
        db.Customers.Remove(customer);
        Record("customer.deleted", customer);
        await db.SaveChangesAsync(ct);
    }

    private void Record(string action, Customer customer, ChangeSet? changes = null)
    {
        activity.Record(action, AuditSubject.Customer, customer.Id, customer.CompanyName, changes);
        activity.Publish(RealtimeKind.Customer);
    }

    private async Task<Customer> FindAsync(Guid id, CancellationToken ct) =>
        await db.Customers.SingleOrDefaultAsync(c => c.Id == id, ct)
        ?? throw new NotFoundException("customer_not_found", "This customer does not exist.");

    private async Task RequireFreeNameAsync(string name, Guid? exceptId, CancellationToken ct)
    {
        var trimmed = name.Trim();
        if (await db.Customers.AnyAsync(c => c.CompanyName == trimmed && c.Id != exceptId, ct))
            throw FieldError.For(nameof(SaveCustomerRequest.CompanyName), "This name is already in use.");
    }

    private static CustomerDetails ToDetails(SaveCustomerRequest r) =>
        new(r.CompanyName, r.ContactName, r.Email, r.Phone, r.Industry, r.Address, r.Notes, r.Status!.Value);

    private async Task<CustomerDto> ToDtoAsync(Customer c, CancellationToken ct) => new(
        c.Id, c.CompanyName, c.ContactName, c.Email, c.Phone, c.Industry, c.Address, c.Notes, c.Status,
        await db.Projects.CountAsync(p => p.CustomerId == c.Id, ct), c.CreatedAt, c.ArchivedAt);
}
