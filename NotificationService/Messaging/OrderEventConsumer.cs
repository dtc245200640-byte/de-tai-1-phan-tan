using System.Text;
using Microsoft.AspNetCore.SignalR;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using NotificationService.Hubs;

namespace NotificationService.Messaging;

public class OrderEventConsumer : BackgroundService
{
    private const string EventExchangeName = "order.events";
    private readonly ILogger<OrderEventConsumer> _logger;
    private readonly IHubContext<OrderHub> _hubContext;
    private readonly ConnectionFactory _factory;

    public OrderEventConsumer(
        ILogger<OrderEventConsumer> logger,
        IHubContext<OrderHub> hubContext,
        IConfiguration configuration)
    {
        _logger = logger;
        _hubContext = hubContext;
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        _factory = new ConnectionFactory { HostName = hostName };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: EventExchangeName,
            type: ExchangeType.Fanout,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        var queueDeclare = await channel.QueueDeclareAsync(
            queue: string.Empty,
            durable: false,
            exclusive: true,
            autoDelete: true,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.QueueBindAsync(
            queue: queueDeclare.QueueName,
            exchange: EventExchangeName,
            routingKey: string.Empty,
            cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var payloadJson = Encoding.UTF8.GetString(ea.Body.ToArray());
            _logger.LogInformation("Nhận event từ RabbitMQ: {Payload}", payloadJson);

            await _hubContext.Clients.All.SendAsync("OrderStatusChanged", payloadJson, stoppingToken);
            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        };

        await channel.BasicConsumeAsync(
            queue: queueDeclare.QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }
}