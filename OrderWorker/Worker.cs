using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using OrderWorker.Models;
using OrderWorker.Services;

namespace OrderWorker;

public class Worker : BackgroundService
{
    private const string ProcessQueueName = "order.process";
    private const string EventExchangeName = "order.events";

    private readonly ILogger<Worker> _logger;
    private readonly OrderStore _store;
    private readonly ConnectionFactory _factory;

    public Worker(ILogger<Worker> logger, OrderStore store, IConfiguration configuration)
    {
        _logger = logger;
        _store = store;
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        _factory = new ConnectionFactory { HostName = hostName };
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var connection = await _factory.CreateConnectionAsync(stoppingToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);

        await channel.QueueDeclareAsync(
            queue: ProcessQueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.ExchangeDeclareAsync(
            exchange: EventExchangeName,
            type: ExchangeType.Fanout,
            durable: true,
            autoDelete: false,
            arguments: null,
            cancellationToken: stoppingToken);

        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: stoppingToken);

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) =>
        {
            var bodyText = Encoding.UTF8.GetString(ea.Body.ToArray());
            try
            {
                var msg = JsonSerializer.Deserialize<OrderProcessMessage>(bodyText);
                if (msg is null)
                {
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                    return;
                }

                // 1. Chuyển sang Processing
                var processingOrder = await _store.UpdateStatusAsync(msg.OrderId, OrderStatus.Processing);
                if (processingOrder is null)
                {
                    _logger.LogWarning("Không tìm thấy đơn {OrderId} trong dữ liệu.", msg.OrderId);
                    await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
                    return;
                }

                _logger.LogInformation("Đơn {OrderId} -> {Status}", processingOrder.Id, processingOrder.Status);
                await PublishStatusEventAsync(channel, processingOrder, null, stoppingToken);

                // 2. Mô phỏng xử lý đơn hàng bất đồng bộ
                await Task.Delay(3000, stoppingToken);

                var shouldFail = processingOrder.Items.Any(i =>
                    i.ProductName.Contains("fail", StringComparison.OrdinalIgnoreCase) ||
                    i.ProductName.Contains("loi", StringComparison.OrdinalIgnoreCase));

                var finalStatus = shouldFail ? OrderStatus.Failed : OrderStatus.Completed;
                var reason = shouldFail ? "Giả lập lỗi xử lý đơn hàng." : null;

                // 3. Cập nhật Completed hoặc Failed
                var finalOrder = await _store.UpdateStatusAsync(msg.OrderId, finalStatus);
                if (finalOrder is not null)
                {
                    _logger.LogInformation("Đơn {OrderId} -> {Status}", finalOrder.Id, finalOrder.Status);
                    await PublishStatusEventAsync(channel, finalOrder, reason, stoppingToken);
                }

                await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Lỗi khi xử lý message: {Message}", bodyText);
                await channel.BasicNackAsync(ea.DeliveryTag, multiple: false, requeue: true, cancellationToken: stoppingToken);
            }
        };

        await channel.BasicConsumeAsync(
            queue: ProcessQueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken);

        await Task.Delay(Timeout.Infinite, stoppingToken);
    }

    private static async Task PublishStatusEventAsync(
        IChannel channel,
        Order order,
        string? reason,
        CancellationToken cancellationToken)
    {
        var evt = new OrderStatusChangedEvent(
            order.Id,
            order.CustomerName,
            order.Status,
            DateTime.UtcNow,
            reason);

        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(evt));
        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: EventExchangeName,
            routingKey: string.Empty,
            mandatory: false,
            basicProperties: props,
            body: bytes,
            cancellationToken: cancellationToken);
    }
}