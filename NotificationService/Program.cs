using NotificationService.Hubs;
using NotificationService.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();
builder.Services.AddHostedService<OrderEventConsumer>();

var app = builder.Build();

app.UseDefaultFiles();
app.UseStaticFiles();
app.MapHub<OrderHub>("/hubs/orders");

app.Run();