using FlowDesk.Application.Common;
using FlowDesk.Domain.Customers;
using FlowDesk.Domain.Users;
using FluentValidation;

namespace FlowDesk.Application.Customers;

public enum CustomerSort
{
    Name,
    CreatedAt
}

public sealed class CustomerQuery : PagedQuery
{
    public CustomerStatus? Status { get; init; }
    /// <summary>True lists only archived customers, false only current ones.</summary>
    public bool Archived { get; init; }
    public CustomerSort Sort { get; init; }
}

public sealed class CustomerQueryValidator : PagedQueryValidator<CustomerQuery>;

public sealed record SaveCustomerRequest(
    string CompanyName, string? ContactName, string? Email, string? Phone,
    string? Industry, string? Address, string? Notes, CustomerStatus? Status);

public sealed class SaveCustomerRequestValidator : AbstractValidator<SaveCustomerRequest>
{
    public SaveCustomerRequestValidator()
    {
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(Customer.CompanyNameMaxLength);
        RuleFor(x => x.ContactName).MaximumLength(Customer.ContactNameMaxLength);
        RuleFor(x => x.Email).EmailAddress().MaximumLength(User.EmailMaxLength)
            .When(x => !string.IsNullOrWhiteSpace(x.Email));
        RuleFor(x => x.Phone).MaximumLength(Customer.PhoneMaxLength);
        RuleFor(x => x.Industry).MaximumLength(Customer.IndustryMaxLength);
        RuleFor(x => x.Address).MaximumLength(Customer.AddressMaxLength);
        RuleFor(x => x.Notes).MaximumLength(Customer.NotesMaxLength);
        RuleFor(x => x.Status).NotNull();
    }
}

public sealed record CustomerListItem(
    Guid Id, string CompanyName, string? ContactName, string? Email, string? Industry,
    CustomerStatus Status, int ProjectCount, DateTimeOffset CreatedAt);

public sealed record CustomerDto(
    Guid Id, string CompanyName, string? ContactName, string? Email, string? Phone, string? Industry,
    string? Address, string? Notes, CustomerStatus Status, int ProjectCount,
    DateTimeOffset CreatedAt, DateTimeOffset? ArchivedAt);

public sealed record CustomerOption(Guid Id, string CompanyName);
