using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using ModelContextProtocol.Server;

namespace B2B.McpServer.Tools;

/// <summary>
/// B2B stok, sipariş ve cari hesap sorgulamaları için salt-okunur (read-only) MCP araçları.
/// </summary>
[McpServerToolType]
public static class B2BInventoryTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [McpServerTool, Description("Belirtilen stok eşiğinin altındaki ürünleri listeler.")]
    public static async Task<string> GetLowStockProducts(
        [Description("Kritik stok eşik değeri (ör. 10)")] int threshold = 10,
        CancellationToken cancellationToken = default)
    {
        if (threshold < 0)
        {
            return "Hata: Stok eşiği 0'dan küçük olamaz.";
        }

        var connStr = Environment.GetEnvironmentVariable("B2B_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(connStr))
        {
            // SQL Server bağlantı dizesi verilmediğinde örnek bellek içi veriyle çalışır.
            var sample = new[]
            {
                new { Sku = "SKU-101", ProductName = "Endüstriyel Barkod Okuyucu X2", StockQuantity = 4, UnitPrice = 3450.00m },
                new { Sku = "SKU-103", ProductName = "Depo El Terminali Z9", StockQuantity = 2, UnitPrice = 14800.00m }
            }.Where(p => p.StockQuantity <= threshold);

            return JsonSerializer.Serialize(new { Source = "InMemorySample", Items = sample }, JsonOptions);
        }

        await using var conn = new SqlConnection(connStr);
        await conn.OpenAsync(cancellationToken);

        const string sql = """
            SELECT Sku, ProductName, StockQuantity, UnitPrice
            FROM Products
            WHERE StockQuantity <= @Threshold
            ORDER BY StockQuantity ASC
            """;

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@Threshold", threshold);

        var items = new List<object>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(new
            {
                Sku = reader.GetString(0),
                ProductName = reader.GetString(1),
                StockQuantity = reader.GetInt32(2),
                UnitPrice = reader.GetDecimal(3)
            });
        }

        return JsonSerializer.Serialize(new { Source = "SqlServer", Items = items }, JsonOptions);
    }

    [McpServerTool, Description("Müşteri koduna göre son sipariş özetini ve bayi seviyesini getirir.")]
    public static async Task<string> GetCustomerOrderSummary(
        [Description("Müşteri kodu (ör. CUST-001)")] string customerCode,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(customerCode))
        {
            return "Hata: Müşteri kodu boş olamaz.";
        }

        var connStr = Environment.GetEnvironmentVariable("B2B_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(connStr))
        {
            var sample = customerCode.Trim().ToUpperInvariant() switch
            {
                "CUST-001" => new { CustomerCode = "CUST-001", CompanyName = "ABC Lojistik A.Ş.", Tier = "Gold", LastOrderDaysAgo = 12, TotalAmount = 17250.00m, Status = "Completed" },
                "CUST-002" => new { CustomerCode = "CUST-002", CompanyName = "Marmara Toptan Ltd.", Tier = "Silver", LastOrderDaysAgo = 42, TotalAmount = 12400.00m, Status = "Completed" },
                _ => null
            };

            return sample is null
                ? $"Kayıt bulunamadı: {customerCode}"
                : JsonSerializer.Serialize(new { Source = "InMemorySample", Customer = sample }, JsonOptions);
        }

        await using var conn = new SqlConnection(connStr);
        await conn.OpenAsync(cancellationToken);

        const string sql = """
            SELECT TOP 5 c.CustomerCode, c.CompanyName, c.Tier, o.OrderDate, o.TotalAmount, o.Status
            FROM Customers c
            INNER JOIN Orders o ON o.CustomerId = c.Id
            WHERE c.CustomerCode = @CustomerCode
            ORDER BY o.OrderDate DESC
            """;

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@CustomerCode", customerCode.Trim());

        var orders = new List<object>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            orders.Add(new
            {
                CustomerCode = reader.GetString(0),
                CompanyName = reader.GetString(1),
                Tier = reader.GetString(2),
                OrderDate = reader.GetDateTime(3),
                TotalAmount = reader.GetDecimal(4),
                Status = reader.GetString(5)
            });
        }

        return orders.Count == 0
            ? $"Kayıt bulunamadı: {customerCode}"
            : JsonSerializer.Serialize(new { Source = "SqlServer", Orders = orders }, JsonOptions);
    }

    [McpServerTool, Description("Vadesi belirtilen gün sayısından fazla geçmiş ödenmemiş faturaları listeler.")]
    public static async Task<string> GetOverdueInvoices(
        [Description("Minimum gecikme gün sayısı (varsayılan 1)")] int minDaysOverdue = 1,
        CancellationToken cancellationToken = default)
    {
        if (minDaysOverdue < 0)
        {
            return "Hata: Gecikme gün sayısı negatif olamaz.";
        }

        var connStr = Environment.GetEnvironmentVariable("B2B_SQL_CONNECTION");
        if (string.IsNullOrWhiteSpace(connStr))
        {
            var sample = new[]
            {
                new { CustomerCode = "CUST-002", CompanyName = "Marmara Toptan Ltd.", DaysOverdue = 15, Amount = 12400.00m }
            }.Where(i => i.DaysOverdue >= minDaysOverdue);

            return JsonSerializer.Serialize(new { Source = "InMemorySample", OverdueInvoices = sample }, JsonOptions);
        }

        await using var conn = new SqlConnection(connStr);
        await conn.OpenAsync(cancellationToken);

        const string sql = """
            SELECT c.CustomerCode, c.CompanyName, DATEDIFF(DAY, i.DueDate, GETUTCDATE()) AS DaysOverdue, i.Amount
            FROM Invoices i
            INNER JOIN Orders o ON o.Id = i.OrderId
            INNER JOIN Customers c ON c.Id = o.CustomerId
            WHERE i.Paid = 0 AND DATEDIFF(DAY, i.DueDate, GETUTCDATE()) >= @MinDays
            ORDER BY DaysOverdue DESC
            """;

        await using var cmd = new SqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("@MinDays", minDaysOverdue);

        var invoices = new List<object>();
        await using var reader = await cmd.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            invoices.Add(new
            {
                CustomerCode = reader.GetString(0),
                CompanyName = reader.GetString(1),
                DaysOverdue = reader.GetInt32(2),
                Amount = reader.GetDecimal(3)
            });
        }

        return JsonSerializer.Serialize(new { Source = "SqlServer", OverdueInvoices = invoices }, JsonOptions);
    }
}
