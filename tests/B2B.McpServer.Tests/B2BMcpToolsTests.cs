using B2B.McpServer.Tools;

namespace B2B.McpServer.Tests;

public class B2BMcpToolsTests
{
    [Fact]
    public async Task GetLowStockProducts_WithValidThreshold_ReturnsExpectedSkus()
    {
        var result = await B2BInventoryTools.GetLowStockProducts(threshold: 5);

        Assert.Contains("SKU-101", result);
        Assert.Contains("SKU-103", result);
    }

    [Fact]
    public async Task GetLowStockProducts_WithNegativeThreshold_ReturnsValidationError()
    {
        var result = await B2BInventoryTools.GetLowStockProducts(threshold: -1);

        Assert.StartsWith("Hata:", result);
    }

    [Fact]
    public async Task GetCustomerOrderSummary_ForExistingCustomer_ReturnsTierAndOrder()
    {
        var result = await B2BInventoryTools.GetCustomerOrderSummary("CUST-001");

        Assert.Contains("ABC Lojistik", result);
        Assert.Contains("Gold", result);
    }

    [Fact]
    public async Task GetCustomerOrderSummary_ForUnknownCustomer_ReturnsNotFoundMessage()
    {
        var result = await B2BInventoryTools.GetCustomerOrderSummary("CUST-999");

        Assert.Contains("Kayıt bulunamadı", result);
    }

    [Fact]
    public async Task GetOverdueInvoices_WithDefaultDays_ReturnsCust002OverdueInvoice()
    {
        var result = await B2BInventoryTools.GetOverdueInvoices();

        Assert.Contains("CUST-002", result);
        Assert.Contains("12400", result);
    }

    [Fact]
    public async Task GetOverdueInvoices_WithNegativeDays_ReturnsValidationError()
    {
        var result = await B2BInventoryTools.GetOverdueInvoices(minDaysOverdue: -5);

        Assert.StartsWith("Hata:", result);
    }

    [Fact]
    public void SearchCompanyPolicies_ForGoldReturnRule_ReturnsThirtyDayPolicyWithSource()
    {
        var result = B2BPolicyRagTools.SearchCompanyPolicies("Gold bayi iade süresi");

        Assert.Contains("iade-proseduru.md", result);
        Assert.Contains("30 takvim günü", result);
    }

    [Fact]
    public void SearchCompanyPolicies_ForOverdueInvoiceRule_ReturnsHoldPolicy()
    {
        var result = B2BPolicyRagTools.SearchCompanyPolicies("vadesi geçmiş fatura iade");

        Assert.Contains("iade-proseduru.md", result);
        Assert.Contains("beklemeye alınır", result);
    }

    [Fact]
    public void SearchCompanyPolicies_WithEmptyQuery_ReturnsValidationError()
    {
        var result = B2BPolicyRagTools.SearchCompanyPolicies("   ");

        Assert.StartsWith("Hata:", result);
    }
}
