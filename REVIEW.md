# Part 2 — Code review

## Part 2A — C# ASP.NET Core

The search is an exact customer-name lookup enriched with tax from a dependency. The create action persists an order. I would block the merge on the SQL construction, embedded privileged credential and false success response.

| ID | Severity | Affected operation | Finding and requested change |
|---|---|---|---|
| CS-01 | Critical | `Search` concatenates `customer` into the SQL command | Confirmed SQL injection. Request data can change the command instead of being compared as a customer name. Bound parameters or an EF Core equality predicate keep values separate from command text. The possible damage increases with the database principal's permissions. |
| CS-02 | Critical | Connection string in `Search` | The source embeds a password, production-looking host details and the privileged `sa` account. If real, treat the credential as compromised. Rotate or revoke it, review access, replace it with a limited application principal and remove the leaked value from distributed source and history through the team's incident process. Load configuration through user secrets locally or a protected deployment secret store. Moving the value alone does not revoke existing copies. |
| CS-03 | High | `Create` catches every exception and returns `Ok()` | A failed insert is indistinguishable from success. Clients can proceed with an order that does not exist, and the catch removes diagnostic evidence. Return 201 only after a successful save. Let centralized exception handling log unexpected failures and emit generic ProblemDetails. Map known persistence conflicts only when there is a specific domain contract. |
| CS-04 | High | `Create(Order order)` binds a persistence model | Any writable property on the entity can be populated by the caller. The exact impact depends on the missing model and serializer. Use an allowlisted create DTO and map its fields explicitly. Validate required fields and storage bounds, and add domain validation only where documented rules exist. |
| CS-05 | High | Access to `Search` and `Create` | Neither action shows authorization. A host-wide policy could already apply, so exposure is conditional. Confirm identity, order-read/write permissions and customer or tenant scope at the host boundary. A supplied customer name is a filter and cannot authorize access to orders. |
| CS-06 | High | Unbounded query and serial tax requests | A match on many orders can generate many outbound requests, while the open reader holds a database connection throughout the loop. Limit results, project before materializing, close the read before HTTP calls and cap total dependency time. Measure before using small bounded concurrency. Batching requires provider support. |
| CS-07 | High | Synchronous ADO.NET, blocking `.Result` and `SaveChanges()` | Connection open, query execution, reader iteration, network waits and persistence all tie up request threads. Under concurrent load this can starve the thread pool and increase tail latency. `.Result` can wrap failures in `AggregateException` and does not inherently deadlock ASP.NET Core. Await database and HTTP I/O and propagate request cancellation. |
| CS-08 | Medium | Connection, command and reader lifetimes | The three ADO.NET objects are undisposed on success and exceptions. The reader and connection can retain resources and delay pool reuse. If ADO.NET is necessary, dispose each object with `using` or `await using` where supported. EF Core can own the normal connection lifetime here. |
| CS-09 | Medium | A new `HttpClient` per row | Repeated clients with independent handlers undermine connection reuse and can exhaust sockets under load. Inject a short-lived typed client through `IHttpClientFactory` so handlers can be pooled and refreshed. |
| CS-10 | Medium | `GetStringAsync` and `decimal.Parse` | One network error, non-success response, malformed body or culture mismatch fails enrichment without a deliberate response policy. Use a bounded response, explicit invariant parsing, a per-call timeout and a page-wide time budget. Return a clear gateway error if any tax is unavailable. Avoid automatic retries here. If the provider warrants retries, limit them to transient, safe GET failures within the same time budget and honor rate-limit guidance. |
| CS-11 | Medium | `new ShopDbContext()` and a separate ADO.NET path | Direct construction bypasses shared configuration and DI disposal. Two data access paths make it easier to target different databases or apply inconsistent query rules. Register a scoped context and use EF for both paths. A scoped context still cannot execute multiple operations concurrently. |
| CS-12 | Medium | `SELECT *`, casts and returned `Order` entities | The query fetches columns the method never reads. Casts depend on schema type and nullability, while serialized entities couple the API to writable persistence fields. Project the required columns into typed results and map optional fields according to actual schema. Keep the public response contract explicit. |
| CS-13 | Low | Magic strings and mixed responsibilities | The controller combines persistence, dependency URL construction, parse rules and HTTP responses. Move dependency behavior into a small typed client and bind endpoint settings through configuration. Keep exception diagnostics server-side and avoid logging credentials, raw customer names or dependency bodies. |

### Proposed implementation

Assumptions for this example are an integer generated order ID, a required `nvarchar(200)` customer name and a `decimal(18,2)` total. Match these to the real schema before deploying. The example validates storage representability and leaves business rules such as pricing and permitted totals to the order domain.

Search keeps SQL equality and the database collation, without trimming the supplied value or switching to substring matching. The response changes from an unbounded array to a page of at most 20 orders in ascending ID order. Pass the returned `nextAfterId` with the same customer filter to retrieve the next page. The extra row determines whether a next page exists. Tax requests run sequentially within the page budget, after the read completes.

The example dependency is configured with `Tax:BaseUrl`, such as `https://api.example.com/`. It is assumed to return a plain, invariant decimal for `GET tax/{id}` with the same meaning the original assigns to `Order.Tax`. The sample does not establish whether that value is a rate or amount, so the implementation does not recalculate it. If any tax lookup fails, the entire search page fails with 502 or 504. Caller cancellation propagates. No tax value is invented. The host must supply authentication and order authorization before these routes are exposed. The illustrative GET gives the created resource a valid Location.

`Program.cs` (ASP.NET Core Web SDK and the EF Core SQL Server provider)

```csharp
using Microsoft.EntityFrameworkCore;
using OrdersReview;

var builder = WebApplication.CreateBuilder(args);
var connection = builder.Configuration.GetConnectionString("Shop")
    ?? throw new InvalidOperationException("Configure ConnectionStrings:Shop.");

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddDbContext<ShopDbContext>(options => options.UseSqlServer(connection));
builder.Services.AddHttpClient<TaxClient>(client =>
{
    var baseAddress = builder.Configuration["Tax:BaseUrl"]
        ?? throw new InvalidOperationException("Configure Tax:BaseUrl.");
    client.BaseAddress = new Uri(baseAddress.TrimEnd('/') + "/", UriKind.Absolute);
    client.Timeout = TimeSpan.FromSeconds(2);
    client.MaxResponseContentBufferSize = 4096;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.MapControllers();
app.Run();
```

`Orders.cs`

```csharp
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace OrdersReview;

public sealed class Order
{
    public int Id { get; set; }
    public required string CustomerName { get; set; }
    public decimal Total { get; set; }
}

public sealed class ShopDbContext(DbContextOptions<ShopDbContext> options) : DbContext(options)
{
    public DbSet<Order> Orders => Set<Order>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Order>().Property(x => x.CustomerName).HasMaxLength(200).IsRequired();
        modelBuilder.Entity<Order>().Property(x => x.Total).HasPrecision(18, 2);
    }
}

public sealed record CreateOrderRequest(
    [Required, StringLength(200)] string CustomerName,
    [Required] decimal? Total);

public sealed record OrderResponse(int Id, string CustomerName, decimal Total);
public sealed record SearchOrderResponse(int Id, decimal Total, decimal Tax);
public sealed record SearchPage(IReadOnlyList<SearchOrderResponse> Items, int? NextAfterId);

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(
    ShopDbContext db, TaxClient taxClient, ILogger<OrdersController> logger) : ControllerBase
{
    [HttpGet("search")]
    public async Task<ActionResult<SearchPage>> Search(
        [FromQuery, Required, StringLength(200)] string customer,
        [FromQuery] int? afterId,
        CancellationToken cancellationToken,
        [FromQuery, Range(1, 20)] int pageSize = 20)
    {
        var query = db.Orders.AsNoTracking().Where(order => order.CustomerName == customer);
        if (afterId is int cursor)
            query = query.Where(order => order.Id > cursor);

        var rows = await query.OrderBy(order => order.Id)
            .Select(order => new { order.Id, order.Total })
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(TimeSpan.FromSeconds(5));
        var results = new List<SearchOrderResponse>(Math.Min(pageSize, rows.Count));
        try
        {
            foreach (var order in rows.Take(pageSize))
            {
                var tax = await taxClient.GetTaxAsync(order.Id, budget.Token);
                results.Add(new SearchOrderResponse(order.Id, order.Total, tax));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Tax lookup exceeded the search time budget.");
            return Problem(statusCode: 504, title: "Tax lookup timed out.");
        }
        catch (TaxLookupException ex)
        {
            logger.LogWarning("Tax lookup failed. Gateway status {StatusCode}.", ex.StatusCode);
            return Problem(statusCode: ex.StatusCode, title: "Tax lookup could not be completed.");
        }

        int? nextAfterId = rows.Count > pageSize ? results[^1].Id : null;
        return new SearchPage(results, nextAfterId);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderResponse>> GetById(int id, CancellationToken cancellationToken)
    {
        var order = await db.Orders.AsNoTracking()
            .Where(order => order.Id == id)
            .Select(order => new OrderResponse(order.Id, order.CustomerName, order.Total))
            .SingleOrDefaultAsync(cancellationToken);
        if (order is null)
            return Problem(statusCode: 404, title: "Order not found.");

        return order;
    }

    [HttpPost]
    public async Task<ActionResult<OrderResponse>> Create(
        CreateOrderRequest request, CancellationToken cancellationToken)
    {
        var total = request.Total!.Value;
        if (total != decimal.Round(total, 2) || decimal.Abs(total) >= 10_000_000_000_000_000m)
        {
            ModelState.AddModelError(nameof(request.Total), "Total must fit decimal(18,2).");
            return ValidationProblem(ModelState);
        }

        var order = new Order { CustomerName = request.CustomerName, Total = total };
        db.Orders.Add(order);
        await db.SaveChangesAsync(cancellationToken);

        var response = new OrderResponse(order.Id, order.CustomerName, order.Total);
        return CreatedAtAction(nameof(GetById), new { id = order.Id }, response);
    }
}

public sealed class TaxClient(HttpClient client)
{
    public async Task<decimal> GetTaxAsync(int orderId, CancellationToken cancellationToken)
    {
        try
        {
            using var response = await client.GetAsync(
                $"tax/{orderId.ToString(CultureInfo.InvariantCulture)}", cancellationToken);

            if (!response.IsSuccessStatusCode)
                throw new TaxLookupException(502);

            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            const NumberStyles style = NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint;
            if (!decimal.TryParse(body.Trim(), style, CultureInfo.InvariantCulture, out var tax))
                throw new TaxLookupException(502);

            return tax;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TaxLookupException(504);
        }
        catch (HttpRequestException)
        {
            throw new TaxLookupException(502);
        }
    }
}

public sealed class TaxLookupException(int statusCode) : Exception
{
    public int StatusCode { get; } = statusCode;
}
```

Microsoft references for [DbContext lifetime](https://learn.microsoft.com/en-us/ef/core/dbcontext-configuration/) and [typed HTTP clients](https://learn.microsoft.com/en-us/dotnet/core/extensions/http-client).

## Part 2B — SQL Server

The report needs every qualifying order in 2025. The rewrite retains the contains pattern and the database's matching rules, excludes orders with a matching refund, and adds a unique tie-breaker for the report order.

| ID | Severity | Affected operation | Finding and requested change |
|---|---|---|---|
| SQL-01 | High, conditional | `NOT IN (SELECT OrderId FROM Refunds)` | A NULL from the subquery can make comparisons for nonrefunded orders UNKNOWN, so the WHERE clause discards them. The defect is observable only if a NULL can reach the subquery. Use correlated `NOT EXISTS` to reject an order only when a refund matches its ID. It represents a left anti-semi join and duplicate refund rows do not change the outcome. Speed depends on the plan, indexes and cardinalities. |
| SQL-02 | Medium | `YEAR(o.OrderDate) = 2025` | Computing a function on the column obscures the contiguous key range and can force scanning or residual filtering. Use inclusive start and exclusive next-year start against `OrderDate` itself. The half-open range includes the last representable instant of 2025 without relying on fractional-second precision. Confirm the stored time zone convention before choosing the boundaries. |
| SQL-03 | Medium | `c.Name LIKE '%' + @name + '%'` | The leading wildcard normally prevents a conventional B-tree seek on the substring. SQL Server may still scan a narrow index. Match selectivity varies with the input and collation, and estimates can be poor. A bound parameter is data. Percent, underscore and bracket expressions still have LIKE semantics. The rewrite retains that behavior. If the product means literal input, escape wildcard characters and specify `ESCAPE` as a separately tested contract change. |
| SQL-04 | Medium | `SELECT *` across both tables | Wide rows can cause more reads, reduce index coverage opportunities, increase sort and network costs, and return ambiguous column names. List the columns consumed by the report and alias overlapping names. The real projection should come from the report contract. |
| SQL-05 | Medium | `ORDER BY o.OrderDate DESC` and full report result | Tied dates have no stable order. A wide, large result can require a significant memory grant, spill a sort to tempdb, and make interactive responses slow. Add ID as a secondary sort key. Offer a bounded interactive page or cursor if needed and keep a separate export path that can still return the full result. |
| SQL-06 | Low | `FROM Orders o, Customers c` | An equivalent implicit inner join can produce the same execution plan. Explicit `INNER JOIN` makes the relationship visible and reduces the chance of an accidental Cartesian product when editing the filters. |

### Baseline report query

Assume `dbo` schemas, `Orders.Id` is unique and non-null, `OrderDate` is `datetime2(7)` under the report's existing calendar convention, and `Customers.Name` is Unicode. Bind `@start2025` to 2025-01-01, `@start2026` to 2026-01-01 and `@name` as a parameter matched to the actual name column type. If the stored types differ, match them so the indexed date column needs no implicit conversion. The proposed projection assumes the report uses the order ID, order date, customer identity and display name, and order total.

```sql
SELECT o.Id AS OrderId,
       o.OrderDate,
       o.CustomerId,
       c.Name AS CustomerName,
       o.Total
FROM dbo.Orders AS o
INNER JOIN dbo.Customers AS c ON c.Id = o.CustomerId
WHERE o.OrderDate >= @start2025
  AND o.OrderDate < @start2026
  AND c.Name LIKE N'%' + @name + N'%'
  AND NOT EXISTS (
      SELECT 1
      FROM dbo.Refunds AS r
      WHERE r.OrderId = o.Id
  )
ORDER BY o.OrderDate DESC, o.Id DESC;
```

For a paginated interactive view, run the same filters and order with an independently bounded `TOP (@pageSize)`. For subsequent pages only, add the following predicate and pass the last row's date and ID. Keyset pagination seeks past a position instead of discarding an increasingly large number of earlier rows. New or edited records can still change the report while paging. The complete report above remains available for export.

```sql
AND (o.OrderDate < @afterDate
     OR (o.OrderDate = @afterDate AND o.Id < @afterId))
```

### Candidate indexes

Inspect existing indexes and representative actual plans first. The following statements are alternatives for `Orders`, with a separate refund lookup candidate. Check existing primary key and covering indexes before adding anything. Foreign keys in SQL Server do not automatically create supporting indexes.

```sql
-- Alternative A. Date range drives the scan or seek.
CREATE INDEX IX_Orders_Date_Id
ON dbo.Orders (OrderDate DESC, Id DESC)
INCLUDE (CustomerId, Total);

-- Alternative B. Highly selective matching customers drive lookups into Orders.
CREATE INDEX IX_Orders_Customer_Date_Id
ON dbo.Orders (CustomerId, OrderDate DESC, Id DESC)
INCLUDE (Total);

-- Add only if a suitable leading OrderId key is missing.
CREATE INDEX IX_Refunds_OrderId
ON dbo.Refunds (OrderId);
```

A date-led index can restrict work to the year and may supply the requested global order if the plan preserves its ordering through the joins. A customer-led index can seek to the date range for each matching customer, with a final global sort often needed across customers. Included columns can cover projected values without widening the search key. Avoid storing large projection columns merely to make an index covering. If the clustered key is already carried in a nonclustered index, review whether explicitly adding ID is needed for coverage or for the requested tie-breaker order.

The customer primary key normally supports lookup by ID. A narrow index containing the name and customer ID could make a scan cheaper, with the leading wildcard still preventing an ordinary name seek. Prefix search can support a range seek if the business accepts changed matching semantics. Full-text search is useful for suitable token queries. Arbitrary substring matching may need a dedicated structure, such as a fragment index, whose write and storage cost should be measured.

Each additional index adds storage and write work. Compare existing and candidate plans using selective and common search terms, fresh representative statistics, actual versus estimated rows, logical reads, CPU time, memory grants and sort spills. A plan that fits a rare substring may perform poorly for a common one. Add the index that demonstrably helps the observed workload.

### Verification

The baseline query ran on the local SQL Server in a temporary synthetic database. It returned IDs `6, 4, 2`, including the start and last representable instant of 2025. It excluded the rows outside the year, the nonmatching customer and the refunded order. Duplicate refunds and a NULL refund ID did not change the correct result. A wildcard search retained LIKE behavior. This was a correctness check. No representative execution plan or latency improvement was measured.

Microsoft reference for [index keys, included columns and trade-offs](https://learn.microsoft.com/en-us/sql/relational-databases/sql-server-index-design-guide).
