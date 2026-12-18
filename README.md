# B2B Sipariş, Stok ve Şartname İstihbarat Asistanı (.NET + MCP + Agentic RAG)

Kurumsal B2B sistemlerindeki (MS SQL Server, ERP, nopCommerce vb.) yapısal verileri ve şirket içi dokümanları (iade/garanti/iskonto prosedürleri) **doğrudan LLM’e açmadan**, deterministik C# güvenlik kuralları ve **Model Context Protocol (MCP)** üzerinden sorgulayan örnek mimari.

## Mimari Genel Bakış

```mermaid
flowchart LR
    U["Kullanıcı / CLI"] --> C["B2B.AiClient\n(Microsoft.Extensions.AI - IChatClient)"]
    C -->|"Gemini Native SDK / OpenAI / Claude / Ollama"| LLM["LLM Sağlayıcısı"]
    C -->|"stdio JSON-RPC (MCP)"| M["B2B.McpServer\n(ModelContextProtocol C# SDK)"]
    M --> S[("MS SQL Server / Örnek Veri\n(Stok, Sipariş, Cari)")]
    M --> D[("docs/*.md, *.txt\n(Agentic RAG Prosedür İndeksi)")]
```

## Klasör Yapısı

```text
B2BIntelligenceAssistant/
├── B2BIntelligenceAssistant.sln
├── NuGet.Config
├── database/
│   └── schema.sql                     # Örnek B2B MS SQL Server şeması ve test verileri
├── docs/
│   └── iade-proseduru.md              # Agentic RAG için örnek bayi iade ve iskonto prosedürü
├── src/
│   ├── B2B.McpServer/                 # Salt-okunur SQL & RAG araçlarını sunan MCP Sunucusu
│   │   ├── Program.cs
│   │   └── Tools/
│   │       ├── B2BInventoryTools.cs   # get_low_stock_products, get_customer_order_summary, get_overdue_invoices
│   │       └── B2BPolicyRagTools.cs   # search_company_policies (bölüm bazlı RAG arama)
│   └── B2B.AiClient/                  # Model bağımsız IChatClient + denetim loglaması
│       └── Program.cs
└── tests/
    └── B2B.McpServer.Tests/           # xUnit sınır durum ve RAG doğrulama testleri
        └── B2BMcpToolsTests.cs
```

## Öne Çıkan Mühendislik Prensipleri

1. **Deterministik Güvenlik Sınırı:** Model asla serbest SQL yazmaz; sadece parametreli ve salt-okunur C# MCP araçlarını çağırır.
2. **Model Bağımsızlığı (`Microsoft.Extensions.AI`):** `IChatClient` soyutlaması sayesinde ortam değişkeniyle Google Gemini (`Google.GenAI`), Anthropic Claude, OpenAI veya lokal Ollama arasında geçiş yapılır.
3. **Agentic RAG (Hibrit Muhakeme):** Politika sorularında ajan hem SQL verisini (sipariş günü, bayi seviyesi, vadesi geçmiş fatura) hem de prosedür dokümanını birleştirip kaynak belirterek karar üretir.
4. **Denetim ve Doğrulama:** Tüm araç çağrıları `ILogger` ile loglanır ve MCP araçlarının sınır durumları xUnit ile test edilir.

## Kurulum ve Çalıştırma

### 1. Derleme ve Testler
```powershell
dotnet build src/B2B.McpServer/B2B.McpServer.csproj
dotnet build src/B2B.AiClient/B2B.AiClient.csproj
dotnet test tests/B2B.McpServer.Tests/B2B.McpServer.Tests.csproj
```

### 2. İstemciyi Çalıştırma (Google Gemini ile)
```powershell
$env:GEMINI_API_KEY="ANAHTARINIZ"
dotnet run --no-build --project src/B2B.AiClient/B2B.AiClient.csproj
```
*(İsteğe bağlı: `B2B_SQL_CONNECTION` ortam değişkeni verilirse örnek bellek içi veri yerine doğrudan MS SQL Server'a bağlanır.)*

### 3. Örnek Sorgu (SQL + RAG Birleşik Karar)
> `CUST-001 ve CUST-002 müşterileri son siparişlerini iade edebilir mi? Gerekçeleriyle açıkla.`

* **CUST-001 (Gold):** 12 gün önce sipariş, vadesi geçmiş fatura yok, Gold sınır 30 gün (`iade-proseduru.md`) -> **İade edebilir.**
* **CUST-002 (Silver):** 42 gün önce sipariş (14 gün sınırı aşılmış) + 15 gün gecikmiş 12.400 TL fatura -> **İade edemez.**
