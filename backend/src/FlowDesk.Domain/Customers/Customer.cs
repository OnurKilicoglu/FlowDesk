using FlowDesk.Domain.Common;
using FlowDesk.Domain.Users;

namespace FlowDesk.Domain.Customers;

public enum CustomerStatus
{
    Lead,
    Active,
    Inactive
}

public sealed record CustomerDetails(
    string CompanyName, string? ContactName, string? Email, string? Phone,
    string? Industry, string? Address, string? Notes, CustomerStatus Status);

public sealed class Customer : Entity, ITenantOwned
{
    public const int CompanyNameMaxLength = 160;
    public const int ContactNameMaxLength = 120;
    public const int PhoneMaxLength = 40;
    public const int IndustryMaxLength = 80;
    public const int AddressMaxLength = 400;
    public const int NotesMaxLength = 4000;

    private Customer() { }

    public Customer(Guid workspaceId, string companyName, CustomerStatus status, DateTimeOffset now)
    {
        WorkspaceId = workspaceId;
        CompanyName = Guard.Required(companyName, CompanyNameMaxLength, "Company name");
        Status = status;
        CreatedAt = UpdatedAt = now;
    }

    public Guid WorkspaceId { get; private set; }
    public string CompanyName { get; private set; } = null!;
    public string? ContactName { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? Industry { get; private set; }
    public string? Address { get; private set; }
    public string? Notes { get; private set; }
    public CustomerStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
    public DateTimeOffset? ArchivedAt { get; private set; }

    public void Update(CustomerDetails details, DateTimeOffset now)
    {
        CompanyName = Guard.Required(details.CompanyName, CompanyNameMaxLength, "Company name");
        ContactName = Guard.Optional(details.ContactName, ContactNameMaxLength, "Contact name");
        Email = Guard.Optional(details.Email, User.EmailMaxLength, "Email");
        Phone = Guard.Optional(details.Phone, PhoneMaxLength, "Phone");
        Industry = Guard.Optional(details.Industry, IndustryMaxLength, "Industry");
        Address = Guard.Optional(details.Address, AddressMaxLength, "Address");
        Notes = Guard.Optional(details.Notes, NotesMaxLength, "Notes");
        Status = details.Status;
        UpdatedAt = now;
    }

    public void Archive(DateTimeOffset now) => ArchivedAt ??= now;

    public void Restore() => ArchivedAt = null;
}
