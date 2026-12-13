using System.Text;
using System.Text.Json;
using RabbitMQ.Client;
using OrderApi.Models;

namespace OrderApi.Messaging;

public class RabbitMqPublisher
{
    private const string QueueName = "order.process";
    private readonly ConnectionFactory _factory;

    public RabbitMqPublisher(IConfiguration configuration)
    {
        var hostName = configuration["RabbitMQ:HostName"] ?? "localhost";
        _factory = new ConnectionFactory { HostName = hostName };
    }

    public async Task PublishOrderCreatedAsync(Order order, CancellationToken cancellationToken = default)
    {
        await using var connection = await _factory.CreateConnectionAsync(cancellationToken);
        await using var channel = await connection.CreateChannelAsync(cancellationToken: cancellationToken);

        await channel.QueueDeclareAsync(
            queue: QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            arguments: null,
            cancellationToken: cancellationToken);

        var payload = new OrderProcessMessage(order.Id, order.CreatedAt);
        var body = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload));

        var props = new BasicProperties
        {
            Persistent = true,
            ContentType = "application/json"
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: QueueName,
            mandatory: false,
            basicProperties: props,
            body: body,
            cancellationToken: cancellationToken);
    }
}