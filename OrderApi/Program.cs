using OrderApi.Messaging;
using OrderApi.Models;
using OrderApi.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

builder.Services.AddSingleton<OrderStore>();
builder.Services.AddSingleton<RabbitMqPublisher>();

var app = builder.Build();

app.UseCors();

app.MapGet("/", () => Results.Ok(new
{
    service = "OrderApi",
    status = "Running",
    endpoints = new[] { "POST /orders", "GET /orders", "GET /orders/{id}" }
}));

app.MapPost("/orders", async (CreateOrderRequest request, OrderStore store, RabbitMqPublisher publisher) =>
{
    if (string.IsNullOrWhiteSpace(request.CustomerName))
        return Results.BadRequest(new { message = "Tên khách hàng không được để trống." });

    if (request.Items is null || request.Items.Count == 0)
        return Results.BadRequest(new { message = "Đơn hàng phải có ít nhất 1 sản phẩm." });

    if (request.Items.Any(i => string.IsNullOrWhiteSpace(i.ProductName) || i.Quantity <= 0 || i.UnitPrice < 0))
        return Results.BadRequest(new { message = "Tên sản phẩm không được trống, số lượng phải > 0 và đơn giá >= 0." });

    var order = new Order
    {
        Id = Guid.NewGuid(),
        CustomerName = request.CustomerName.Trim(),
        Items = request.Items.Select(i => new OrderItem
        {
            ProductName = i.ProductName.Trim(),
            Quantity = i.Quantity,
            UnitPrice = i.UnitPrice
        }).ToList(),
        Status = OrderStatus.Pending,
        CreatedAt = DateTime.UtcNow,
        UpdatedAt = DateTime.UtcNow
    };

    await store.AddAsync(order);
    await publisher.PublishOrderCreatedAsync(order);

    return Results.Created($"/orders/{order.Id}", order);
});

app.MapGet("/orders", async (OrderStore store) =>
{
    var orders = await store.GetAllAsync();
    return Results.Ok(orders);
});

app.MapGet("/orders/{id:guid}", async (Guid id, OrderStore store) =>
{
    var order = await store.GetByIdAsync(id);
    return order is null ? Results.NotFound(new { message = "Không tìm thấy đơn hàng." }) : Results.Ok(order);
});

app.Run();