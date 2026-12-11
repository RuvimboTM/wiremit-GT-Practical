using Npgsql;
using NpgsqlTypes;
using Wiremit.Transfers.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddOpenApi();

builder.Services.AddCors(options =>
{
    options.AddPolicy("WebUiCors", policy =>
        policy.WithOrigins("http://localhost:5500", "http://127.0.0.1:5500")
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is not configured.");

builder.Services.AddSingleton(_ => NpgsqlDataSource.Create(connectionString));

var app = builder.Build();

app.UseCors("WebUiCors");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();

// GET /health
app.MapGet("/health", async (NpgsqlDataSource db, CancellationToken ct) =>
{
    await using var conn = await db.OpenConnectionAsync(ct);
    await using var cmd = new NpgsqlCommand("SELECT 1;", conn);
    await cmd.ExecuteScalarAsync(ct);

    return Results.Ok(new { status = "ok" });
});

// GET /customers
app.MapGet("/customers", async (NpgsqlDataSource db, CancellationToken ct) =>
{
    await using var conn = await db.OpenConnectionAsync(ct);
    await using var cmd = new NpgsqlCommand(
        "SELECT id, full_name FROM customers ORDER BY full_name;", conn);

    var customers = new List<CustomerResponse>();
    await using var reader = await cmd.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
        customers.Add(new CustomerResponse(reader.GetInt32(0), reader.GetString(1)));
    }

    return Results.Ok(customers);
});

// GET /customers/{id}/recipients
app.MapGet("/customers/{id:int}/recipients", async (int id, NpgsqlDataSource db, CancellationToken ct) =>
{
    await using var conn = await db.OpenConnectionAsync(ct);
    await using var cmd = new NpgsqlCommand(
        "SELECT id, full_name, country_code FROM recipients WHERE customer_id = @id ORDER BY full_name;", conn);
    cmd.Parameters.AddWithValue("id", id);

    var recipients = new List<RecipientResponse>();
    await using var reader = await cmd.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
        recipients.Add(new RecipientResponse(
            reader.GetInt32(0),
            reader.GetString(1),
            reader.GetString(2)));
    }

    return Results.Ok(recipients);
});

// POST /transfers
app.MapPost("/transfers", async (CreateTransferRequest request, NpgsqlDataSource db, CancellationToken ct) =>
{
    if (request.CustomerId <= 0)
    {
        return Results.BadRequest(new { error = "customerId must be a positive integer." });
    }

    if (request.RecipientId <= 0)
    {
        return Results.BadRequest(new { error = "recipientId must be a positive integer." });
    }

    decimal fee;
    try
    {
        fee = FeeCalculation.CalculateFee(request.Amount);
    }
    catch (ArgumentOutOfRangeException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }

    var amount = decimal.Round(request.Amount, 2, MidpointRounding.AwayFromZero);
    var total = amount + fee;

    await using var conn = await db.OpenConnectionAsync(ct);

    // Verify customer exists
    await using (var checkCustomer = new NpgsqlCommand("SELECT 1 FROM customers WHERE id = @customerId;", conn))
    {
        checkCustomer.Parameters.AddWithValue("customerId", request.CustomerId);
        var exists = await checkCustomer.ExecuteScalarAsync(ct);
        if (exists is null)
        {
            return Results.BadRequest(new { error = $"Customer {request.CustomerId} does not exist." });
        }
    }

    // Verify recipient exists and belongs to customer
    await using (var checkRecipient = new NpgsqlCommand(
        "SELECT 1 FROM recipients WHERE id = @recipientId AND customer_id = @customerId;", conn))
    {
        checkRecipient.Parameters.AddWithValue("recipientId", request.RecipientId);
        checkRecipient.Parameters.AddWithValue("customerId", request.CustomerId);
        var belongs = await checkRecipient.ExecuteScalarAsync(ct);
        if (belongs is null)
        {
            return Results.BadRequest(new { error = $"Recipient {request.RecipientId} does not belong to customer {request.CustomerId}." });
        }
    }

    const string insertSql = """
        INSERT INTO transfers (customer_id, recipient_id, amount, fee, total, status)
        VALUES (@customerId, @recipientId, @amount, @fee, @total, 'PENDING')
        RETURNING id, customer_id, recipient_id, amount, fee, total, status, created_at;
        """;

    await using var insertCmd = new NpgsqlCommand(insertSql, conn);
    insertCmd.Parameters.AddWithValue("customerId", request.CustomerId);
    insertCmd.Parameters.AddWithValue("recipientId", request.RecipientId);
    insertCmd.Parameters.AddWithValue("amount", amount);
    insertCmd.Parameters.AddWithValue("fee", fee);
    insertCmd.Parameters.AddWithValue("total", total);

    await using var reader = await insertCmd.ExecuteReaderAsync(ct);
    await reader.ReadAsync(ct);

    var created = ReadTransfer(reader);
    return Results.Created($"/transfers/{created.Id}", created);
});

// GET /transfers/{id}
app.MapGet("/transfers/{id:int}", async (int id, NpgsqlDataSource db, CancellationToken ct) =>
{
    await using var conn = await db.OpenConnectionAsync(ct);
    const string sql = """
        SELECT id, customer_id, recipient_id, amount, fee, total, status, created_at
        FROM transfers
        WHERE id = @id;
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("id", id);

    await using var reader = await cmd.ExecuteReaderAsync(ct);
    if (!await reader.ReadAsync(ct))
    {
        return Results.NotFound(new { error = $"Transfer {id} was not found." });
    }

    return Results.Ok(ReadTransfer(reader));
});

// PATCH /transfers/{id}/cancel
app.MapPatch("/transfers/{id:int}/cancel", async (int id, NpgsqlDataSource db, CancellationToken ct) =>
{
    await using var conn = await db.OpenConnectionAsync(ct);

    string? currentStatus;
    await using (var selectCmd = new NpgsqlCommand("SELECT status FROM transfers WHERE id = @id;", conn))
    {
        selectCmd.Parameters.AddWithValue("id", id);
        var result = await selectCmd.ExecuteScalarAsync(ct);
        if (result is null)
        {
            return Results.NotFound(new { error = $"Transfer {id} was not found." });
        }
        currentStatus = result.ToString();
    }

    if (!string.Equals(currentStatus, "PENDING", StringComparison.OrdinalIgnoreCase))
    {
        return Results.Conflict(new { error = $"Only PENDING transfers can be cancelled. Current status: {currentStatus}." });
    }

    const string updateSql = """
        UPDATE transfers
        SET status = 'CANCELLED'
        WHERE id = @id
        RETURNING id, customer_id, recipient_id, amount, fee, total, status, created_at;
        """;

    await using var updateCmd = new NpgsqlCommand(updateSql, conn);
    updateCmd.Parameters.AddWithValue("id", id);

    await using var reader = await updateCmd.ExecuteReaderAsync(ct);
    await reader.ReadAsync(ct);

    return Results.Ok(ReadTransfer(reader));
});

// GET /customers/{id}/transfers?status=...
app.MapGet("/customers/{id:int}/transfers", async (int id, string? status, NpgsqlDataSource db, CancellationToken ct) =>
{
    string? normalizedStatus = null;
    if (!string.IsNullOrWhiteSpace(status))
    {
        normalizedStatus = status.Trim().ToUpperInvariant();
        if (normalizedStatus is not ("PENDING" or "PAID" or "FAILED" or "CANCELLED"))
        {
            return Results.BadRequest(new { error = "Invalid status filter. Allowed values: PENDING, PAID, FAILED, CANCELLED." });
        }
    }

    await using var conn = await db.OpenConnectionAsync(ct);
    const string sql = """
        SELECT id, customer_id, recipient_id, amount, fee, total, status, created_at
        FROM transfers
        WHERE customer_id = @customerId
          AND (@status IS NULL OR status = @status)
        ORDER BY created_at DESC, id DESC;
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("customerId", id);
    cmd.Parameters.Add("status", NpgsqlDbType.Text).Value = (object?)normalizedStatus ?? DBNull.Value;
    var transfers = new List<TransferResponse>();
    await using var reader = await cmd.ExecuteReaderAsync(ct);
    while (await reader.ReadAsync(ct))
    {
        transfers.Add(ReadTransfer(reader));
    }

    return Results.Ok(transfers);
});

app.Run();

static TransferResponse ReadTransfer(NpgsqlDataReader reader) =>
    new(
        Id: reader.GetInt32(0),
        CustomerId: reader.GetInt32(1),
        RecipientId: reader.GetInt32(2),
        Amount: reader.GetDecimal(3),
        Fee: reader.GetDecimal(4),
        Total: reader.GetDecimal(5),
        Status: reader.GetString(6),
        CreatedAt: reader.GetFieldValue<DateTimeOffset>(7)
    );

record CreateTransferRequest(int CustomerId, int RecipientId, decimal Amount);

record TransferResponse(
    int Id,
    int CustomerId,
    int RecipientId,
    decimal Amount,
    decimal Fee,
    decimal Total,
    string Status,
    DateTimeOffset CreatedAt
);

record CustomerResponse(int Id, string FullName);

record RecipientResponse(int Id, string FullName, string CountryCode);

public partial class Program { }