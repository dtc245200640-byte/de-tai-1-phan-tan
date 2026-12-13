using System.Text.Json;
using OrderWorker.Models;

namespace OrderWorker.Services;

public class OrderStore
{
    private static readonly SemaphoreSlim Mutex = new(1, 1);
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public OrderStore(IHostEnvironment env)
    {
        var rootDir = Directory.GetParent(env.ContentRootPath)?.FullName ?? env.ContentRootPath;
        _filePath = Path.Combine(rootDir, "orders-data.json");
    }

    public async Task<Order?> UpdateStatusAsync(Guid orderId, string newStatus)
    {
        await Mutex.WaitAsync();
        try
        {
            if (!File.Exists(_filePath))
                return null;

            var json = await File.ReadAllTextAsync(_filePath);
            if (string.IsNullOrWhiteSpace(json))
                return null;

            var orders = JsonSerializer.Deserialize<List<Order>>(json) ?? [];
            var order = orders.FirstOrDefault(o => o.Id == orderId);
            if (order is null)
                return null;

            order.Status = newStatus;
            order.UpdatedAt = DateTime.UtcNow;

            await File.WriteAllTextAsync(_filePath, JsonSerializer.Serialize(orders, _jsonOptions));
            return order;
        }
        finally
        {
            Mutex.Release();
        }
    }
}