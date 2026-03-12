using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);
var app = builder.Build();

ConcurrentDictionary<string, OrderStatus> orders = new(StringComparer.OrdinalIgnoreCase)
{
	["ORD-1001"] = new("ORD-1001", "Processing", DateTimeOffset.UtcNow.AddMinutes(45), "Warehouse-A"),
	["ORD-1002"] = new("ORD-1002", "Shipped", DateTimeOffset.UtcNow.AddHours(4), "Carrier-X"),
	["ORD-1003"] = new("ORD-1003", "Delivered", DateTimeOffset.UtcNow.AddDays(-1), "Front Door")
};

app.MapGet("/", () => Results.Ok(new { service = "mock-backend-api", status = "ok" }));

app.MapGet("/orders/{orderId}", (string orderId) =>
{
	if (!orders.TryGetValue(orderId, out OrderStatus? order))
	{
		return Results.NotFound(new
		{
			error = "Order not found",
			orderId
		});
	}

	return Results.Ok(order);
});

app.Run();

internal sealed record OrderStatus(
	string OrderId,
	string Status,
	DateTimeOffset Eta,
	string Location);
