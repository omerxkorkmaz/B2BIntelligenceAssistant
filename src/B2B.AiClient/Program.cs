using System.ClientModel;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using OpenAI;

// Hafta 2: Microsoft.Extensions.AI (IChatClient) + MCP Tool Calling + Denetim Loglaması

using var loggerFactory = LoggerFactory.Create(builder =>
{
    builder.AddSimpleConsole(options =>
    {
        options.SingleLine = true;
        options.TimestampFormat = "HH:mm:ss ";
    });
    builder.SetMinimumLevel(LogLevel.Information);
});

var logger = loggerFactory.CreateLogger("B2B.AiClient");

// 1. MCP Sunucusuna stdio üzerinden bağlan
var serverProject = Path.GetFullPath(
    Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "B2B.McpServer", "B2B.McpServer.csproj"));

var transport = new StdioClientTransport(new StdioClientTransportOptions
{
    Name = "B2B.McpServer",
    Command = "dotnet",
    Arguments = ["run", "--no-build", "--project", serverProject]
});

await using var mcpClient = await McpClient.CreateAsync(transport);
var mcpTools = await mcpClient.ListToolsAsync();

Console.WriteLine($"[MCP] {mcpTools.Count} araç yüklendi:");
foreach (var tool in mcpTools)
{
    Console.WriteLine($"  - {tool.Name}: {tool.Description}");
}

// 2. Model Bağımsız IChatClient Kurulumu (OpenAI veya lokal Ollama)
IChatClient rawChatClient = CreateChatClient(logger);

// UseFunctionInvocation(): Model bir MCP aracı çağırmak istediğinde otomatik çalıştırıp sonucu modele geri besler.
IChatClient chatClient = new ChatClientBuilder(rawChatClient)
    .UseLogging(loggerFactory)
    .UseFunctionInvocation()
    .Build();

var chatOptions = new ChatOptions
{
    Tools = [.. mcpTools]
};

var history = new List<ChatMessage>
{
    new(ChatRole.System, """
        Sen bir B2B sipariş, stok, cari hesap ve prosedür istihbarat asistanısın.
        Sadece tanımlı MCP araçlarından (SQL veritabanı araçları ve şirket prosedür RAG aracı) dönen gerçek verilere dayanarak yanıt ver.
        İade, iskonto veya garanti gibi politika sorularında mutlaka hem müşteri/fatura verisini SQL araçlarından hem de güncel kuralları `search_company_policies` aracından kontrol edip kaynak dosyasını belirt.
        Veri bulunamazsa kesinlikle tahmin yürütme veya uydurma; 'kayıt bulunamadı' de.
        Yanıtlarını net, gerekçeli ve Türkçe ver.
        """)
};

Console.WriteLine("\nSoru sorabilirsiniz (çıkmak için 'exit' yazın):");
Console.WriteLine("Örnek: 'Kritik stok altındaki ürünleri ve CUST-002 müşterisinin gecikmiş faturasını kontrol et.'\n");

while (true)
{
    Console.Write("Siz > ");
    var input = Console.ReadLine();
    if (string.IsNullOrWhiteSpace(input))
    {
        continue;
    }

    if (input.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase))
    {
        break;
    }

    history.Add(new ChatMessage(ChatRole.User, input));

    try
    {
        var response = await chatClient.GetResponseAsync(history, chatOptions);
        var assistantText = response.Text ?? "(Boş yanıt)";
        Console.WriteLine($"\nAsistan > {assistantText}\n");
        history.Add(new ChatMessage(ChatRole.Assistant, assistantText));
    }
    catch (ClientResultException clientEx)
    {
        var rawBody = clientEx.GetRawResponse()?.Content?.ToString();
        logger.LogError(clientEx, "Model çağrısı başarısız oldu. Yanıt: {RawBody}", rawBody);
        Console.WriteLine($"\n[Hata] {clientEx.Message}");
        if (!string.IsNullOrWhiteSpace(rawBody))
        {
            Console.WriteLine($"[Detay] {rawBody}\n");
        }
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Model çağrısı başarısız oldu. Ollama çalışıyor mu veya API anahtarı tanımlı mı kontrol edin.");
        Console.WriteLine($"\n[Hata] {ex.Message}\n");
    }
}

static IChatClient CreateChatClient(ILogger logger)
{
    var geminiKey = Environment.GetEnvironmentVariable("GEMINI_API_KEY")
        ?? Environment.GetEnvironmentVariable("GOOGLE_GENAI_API_KEY");
    if (!string.IsNullOrWhiteSpace(geminiKey))
    {
        var model = Environment.GetEnvironmentVariable("GEMINI_MODEL") ?? "gemini-2.5-flash";
        logger.LogInformation("Sağlayıcı: Google Gemini Native SDK ({Model})", model);
        return new Google.GenAI.Client(apiKey: geminiKey)
            .AsIChatClient(model);
    }

    var anthropicKey = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY");
    if (!string.IsNullOrWhiteSpace(anthropicKey))
    {
        var model = Environment.GetEnvironmentVariable("ANTHROPIC_MODEL") ?? "claude-sonnet-4-20250514";
        logger.LogInformation("Sağlayıcı: Anthropic Claude ({Model})", model);
        var anthropicOptions = new OpenAIClientOptions
        {
            Endpoint = new Uri("https://api.anthropic.com/v1/")
        };
        return new OpenAIClient(new ApiKeyCredential(anthropicKey), anthropicOptions)
            .GetChatClient(model)
            .AsIChatClient();
    }

    var openAiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
    if (!string.IsNullOrWhiteSpace(openAiKey))
    {
        var model = Environment.GetEnvironmentVariable("OPENAI_MODEL") ?? "gpt-4o-mini";
        logger.LogInformation("Sağlayıcı: OpenAI ({Model})", model);
        return new OpenAIClient(openAiKey)
            .GetChatClient(model)
            .AsIChatClient();
    }

    // API anahtarı yoksa varsayılan olarak lokal Ollama (OpenAI uyumlu uç nokta) kullanılır.
    var ollamaEndpoint = Environment.GetEnvironmentVariable("OLLAMA_ENDPOINT") ?? "http://localhost:11434/v1";
    var ollamaModel = Environment.GetEnvironmentVariable("OLLAMA_MODEL") ?? "llama3.2";
    logger.LogInformation("Sağlayıcı: Lokal Ollama ({Endpoint}, Model: {Model})", ollamaEndpoint, ollamaModel);

    var options = new OpenAIClientOptions { Endpoint = new Uri(ollamaEndpoint) };
    return new OpenAIClient(new ApiKeyCredential("ollama"), options)
        .GetChatClient(ollamaModel)
        .AsIChatClient();
}
