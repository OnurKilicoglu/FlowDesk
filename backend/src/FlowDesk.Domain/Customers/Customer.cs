using FlowDesk.Domain.Common;

namespace FlowDesk.Domain.Customers;

public enum CustomerStatus
{
    Lead,
    Active,
    Inactive
}

public sealed class Customer : Entity, ITenantOwned
{
    public const int CompanyNameMaxLength = 160;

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
    public CustomerStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }
}
