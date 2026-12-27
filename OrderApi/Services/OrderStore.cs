using System.Text.Json;
using OrderApi.Models;

namespace OrderApi.Services;

public class OrderStore
{
    private static readonly SemaphoreSlim Mutex = new(1, 1);
    private readonly string _filePath;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    public OrderStore(IWebHostEnvironment env)
    {
        // Lưu file dùng chung ở thư mục gốc solution để OrderWorker có thể đọc/cập nhật
        var rootDir = Directory.GetParent(env.ContentRootPath)?.FullName ?? env.ContentRootPath;
        _filePath = Path.Combine(rootDir, "orders-data.json");
    }

    public async Task<List<Order>> GetAllAsync()
    {
        await Mutex.WaitAsync();
        try
        {
            return await ReadOrdersInternalAsync();
        }
        finally
        {
            Mutex.Release();
        }
    }

    public async Task<Order?> GetByIdAsync(Guid id)
    {
        var orders = await GetAllAsync();
        return orders.FirstOrDefault(o => o.Id == id);
    }

    public async Task<Order> AddAsync(Order order)
    {
        await Mutex.WaitAsync();
        try
        {
            var orders = await ReadOrdersInternalAsync();
            orders.Add(order);
            await WriteOrdersInternalAsync(orders);
            return order;
        }
        finally
        {
            Mutex.Release();
        }
    }

    private async Task<List<Order>> ReadOrdersInternalAsync()
    {
        if (!File.Exists(_filePath))
            return [];

        var json = await File.ReadAllTextAsync(_filePath);
        if (string.IsNullOrWhiteSpace(json))
            return [];

        return JsonSerializer.Deserialize<List<Order>>(json) ?? [];
    }

    private async Task WriteOrdersInternalAsync(List<Order> orders)
    {
        var json = JsonSerializer.Serialize(orders, _jsonOptions);
        await File.WriteAllTextAsync(_filePath, json);
    }
}   