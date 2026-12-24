using FlowDesk.API.Workspaces;
using FlowDesk.Application.Common;
using FlowDesk.Application.Customers;
using FlowDesk.Domain.Workspaces;
using Microsoft.AspNetCore.Mvc;

namespace FlowDesk.API.Customers;

/// <summary>Members can read customers; admins and the owner maintain them.</summary>
[ApiController]
[Route("api/workspaces/{workspaceId:guid}/customers")]
[RequireWorkspaceRole(WorkspaceRole.Member)]
[Produces("application/json")]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
public sealed class CustomersController(CustomerService customers) : ControllerBase
{
    /// <summary>Searches, filters, sorts and pages through customers.</summary>
    [HttpGet]
    [ProducesResponseType<PagedResult<CustomerListItem>>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<PagedResult<CustomerListItem>> List(
        Guid workspaceId, [FromQuery] CustomerQuery query, CancellationToken ct) => customers.ListAsync(query, ct);

    /// <summary>Lists the names of all current customers, for selection fields.</summary>
    [HttpGet("options")]
    [ProducesResponseType<List<CustomerOption>>(StatusCodes.Status200OK)]
    public Task<List<CustomerOption>> Options(Guid workspaceId, CancellationToken ct) => customers.OptionsAsync(ct);

    /// <summary>Returns one customer.</summary>
    [HttpGet("{customerId:guid}")]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    public Task<CustomerDto> Get(Guid workspaceId, Guid customerId, CancellationToken ct) =>
        customers.GetAsync(customerId, ct);

    /// <summary>Adds a customer. Admins and the owner.</summary>
    [HttpPost]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(Guid workspaceId, SaveCustomerRequest request, CancellationToken ct)
    {
        var customer = await customers.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { workspaceId, customerId = customer.Id }, customer);
    }

    /// <summary>Replaces the details of a customer. Admins and the owner.</summary>
    [HttpPut("{customerId:guid}")]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType<CustomerDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public Task<CustomerDto> Update(
        Guid workspaceId, Guid customerId, SaveCustomerRequest request, CancellationToken ct) =>
        customers.UpdateAsync(customerId, request, ct);

    /// <summary>Hides a customer from lists and new projects, keeping its data. Admins and the owner.</summary>
    [HttpPost("{customerId:guid}/archive")]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Archive(Guid workspaceId, Guid customerId, CancellationToken ct)
    {
        await customers.SetArchivedAsync(customerId, true, ct);
        return NoContent();
    }

    /// <summary>Brings an archived customer back. Admins and the owner.</summary>
    [HttpPost("{customerId:guid}/restore")]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Restore(Guid workspaceId, Guid customerId, CancellationToken ct)
    {
        await customers.SetArchivedAsync(customerId, false, ct);
        return NoContent();
    }

    /// <summary>Permanently deletes a customer. Refused with 409 while it has projects. Admins and the owner.</summary>
    [HttpDelete("{customerId:guid}")]
    [RequireWorkspaceRole(WorkspaceRole.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(Guid workspaceId, Guid customerId, CancellationToken ct)
    {
        await customers.DeleteAsync(customerId, ct);
        return NoContent();
    }
}
