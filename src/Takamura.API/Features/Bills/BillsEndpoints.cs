using Microsoft.AspNetCore.Mvc;
using Takamura.API.Common;
using Takamura.Application.Features.Bills;
using Takamura.Application.Features.Bills.Change;
using Takamura.Application.Features.Bills.Create;
using Takamura.Application.Features.Bills.Delete;
using Takamura.Application.Features.Bills.List;
using Takamura.Application.Features.Bills.ListMerchants;
using Takamura.Application.Features.Bills.Retrieve;

namespace Takamura.API.Features.Bills;

public sealed record CreateBillRequest(DateOnly? Date, string? Merchant, string? Description, string? Currency, IReadOnlyList<BillLineInput>? Lines);

/// <summary>UC-025, UC-029: bills and merchants under their budget, one bill by its id (DEC-019).</summary>
public static class BillsEndpoints
{
    public static IEndpointRouteBuilder MapBills(this IEndpointRouteBuilder api)
    {
        var budgetBills = api.MapGroup("budgets/{budgetId:int}/bills").WithTags("Bills");
        budgetBills.MapPost(string.Empty, async (int budgetId, CreateBillRequest request, CreateBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new CreateBillInput(budgetId, request.Date, request.Merchant, request.Description, request.Currency, request.Lines), cancellationToken))
                    .ToCreated(bill => $"/api/bills/{bill.Id}"))
            .WithName("CreateBill")
            .WithSummary("Record a bill with its lines, each on its envelope")
            .Produces<RecordedBill>(StatusCodes.Status201Created)
            .ProducesBudgetProblems();
        budgetBills.MapGet(
                string.Empty,
                async (int budgetId, ListBillsService service, CancellationToken cancellationToken, DateOnly? from = null, DateOnly? to = null, int? categoryId = null, int? subCategoryId = null, string? merchant = null, string? search = null, string? originalCurrency = null, int? createdBy = null, int page = 1, int pageSize = 50) =>
                    (await service.Handle(new ListBillsInput(budgetId, from, to, categoryId, subCategoryId, merchant, search, originalCurrency, createdBy, page, pageSize), cancellationToken)).ToHttp())
            .WithName("ListBills")
            .WithSummary("List the budget's bills, newest first")
            .Produces<BillList>()
            .ProducesBudgetProblems();

        api.MapGroup("budgets/{budgetId:int}/merchants").WithTags("Bills")
            .MapGet(string.Empty, async (int budgetId, ListMerchantsService service, CancellationToken cancellationToken, string? search = null) =>
                (await service.Handle(new ListMerchantsInput(budgetId, search), cancellationToken)).ToHttp())
            .WithName("ListMerchants")
            .WithSummary("List merchants already used, most used first")
            .Produces<MerchantList>()
            .ProducesBudgetProblems();

        var bills = api.MapGroup("bills").WithTags("Bills");
        bills.MapPut("{billId:int}", async (int billId, CreateBillRequest request, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, ChangeBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new ChangeBillInput(billId, request.Date, request.Merchant, request.Description, request.Currency, request.Lines, ifMatch), cancellationToken)).ToVersioned())
            .WithName("ChangeBill")
            .WithSummary("Replace a bill and all its lines, or record a refund by lowering them")
            .Produces<RecordedBill>()
            .ProducesChangeProblems();
        bills.MapDelete("{billId:int}", async (int billId, [FromHeader(Name = EndpointConventions.IfMatch)] string? ifMatch, DeleteBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new DeleteBillInput(billId, ifMatch), cancellationToken)).ToHttp())
            .WithName("DeleteBill")
            .WithSummary("Delete a duplicate or fully refunded bill")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesChangeProblems();
        bills.MapGet("{billId:int}", async (int billId, RetrieveBillService service, CancellationToken cancellationToken) =>
                (await service.Handle(new RetrieveBillInput(billId), cancellationToken)).ToVersioned())
            .WithName("RetrieveBill")
            .WithSummary("Get one bill with its lines and totals by envelope and category")
            .Produces<BillDetail>()
            .ProducesProblem(StatusCodes.Status404NotFound);
        return api;
    }
}
