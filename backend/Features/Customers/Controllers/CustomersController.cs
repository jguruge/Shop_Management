using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Customers.DTOs;
using ShopManagement.Api.Features.Customers.Services;
using ShopManagement.Api.Features.Receivables.DTOs;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Customers.Controllers;

[ApiController]
[Route("api/customers")]
public class CustomersController(CustomerService customers, ReceivablesService receivables) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<CustomerListItem>> List([FromQuery] CustomerQuery query, CancellationToken ct) => customers.ListAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<CustomerDetail> Get(int id, CancellationToken ct) => customers.GetAsync(id, ct);

    [HttpPost]
    public Task<CustomerDetail> Create(SaveCustomerRequest request, CancellationToken ct) => customers.SaveAsync(null, request, ct);

    [HttpPut("{id:int}")]
    public Task<CustomerDetail> Update(int id, SaveCustomerRequest request, CancellationToken ct) => customers.SaveAsync(id, request, ct);

    [HttpDelete("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await customers.DeleteAsync(id, ct); return NoContent(); }

    [HttpGet("{id:int}/credit-check")]
    public Task<CreditCheck> CreditCheck(int id, [FromQuery] decimal amount = 0, CancellationToken ct = default) =>
        receivables.CheckCreditAsync(id, amount, ct);

    [HttpGet("{id:int}/purchases")]
    public Task<IReadOnlyList<PurchaseHistoryItem>> Purchases(int id, CancellationToken ct) => customers.PurchasesAsync(id, ct);

    [HttpGet("{id:int}/payments")]
    public Task<IReadOnlyList<PaymentDto>> Payments(int id, CancellationToken ct) => receivables.PaymentsAsync(id, ct);

    [HttpPost("{id:int}/payments")]
    public Task<PaymentDto> Pay(int id, PaymentRequest request, CancellationToken ct) => receivables.RecordPaymentAsync(id, request, ct);

    [HttpGet("{id:int}/statement")]
    public Task<Statement> Statement(int id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        receivables.StatementAsync(id, from ?? ShopClock.Today.AddMonths(-3), to ?? ShopClock.Today, ct);

    [HttpGet("{id:int}/statement.pdf")]
    public async Task<IActionResult> StatementPdf(int id, [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        File(await customers.StatementPdfAsync(id, from ?? ShopClock.Today.AddMonths(-3), to ?? ShopClock.Today, ct),
            "application/pdf", $"statement-{id}.pdf");

    [HttpGet("{id:int}/notes")]
    public Task<IReadOnlyList<NoteDto>> Notes(int id, CancellationToken ct) => customers.NotesAsync(id, ct);

    [HttpPost("{id:int}/notes")]
    public Task<NoteDto> AddNote(int id, AddNoteRequest request, CancellationToken ct) => customers.AddNoteAsync(id, request, ct);

    [HttpGet("{id:int}/reminders")]
    public Task<IReadOnlyList<ReminderDto>> Reminders(int id, CancellationToken ct) => customers.RemindersAsync(id, ct);

    [HttpGet("{id:int}/reminder-text")]
    public async Task<object> ReminderText(int id, [FromQuery] string language = "en", CancellationToken ct = default) =>
        new { message = await customers.ReminderTextAsync(id, language, ct) };

    [HttpPost("{id:int}/reminders")]
    public Task<ReminderDto> SendReminder(int id, SendReminderRequest request, CancellationToken ct) => customers.SendReminderAsync(id, request, ct);
}
