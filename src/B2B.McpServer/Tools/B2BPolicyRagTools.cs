using System.ComponentModel;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using ModelContextProtocol.Server;

namespace B2B.McpServer.Tools;

/// <summary>
/// Hafta 3 (Agentic RAG): Şirket prosedürlerini (docs/*.md, *.txt) parçalara ayırıp
/// soruya en uygun kuralları kaynak belirterek getiren MCP aracı.
/// </summary>
[McpServerToolType]
public static class B2BPolicyRagTools
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    [McpServerTool, Description("Şirketin iade, iskonto, garanti ve bayi prosedürlerini dokümanlardan arar ve ilgili maddeleri kaynak belirterek getirir.")]
    public static string SearchCompanyPolicies(
        [Description("Aranacak kural veya konu (ör. 'Gold bayi iade süresi ve vadesi geçmiş fatura kuralı')")] string query,
        [Description("Döndürülecek en fazla parça sayısı (varsayılan 3)")] int topK = 3)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return "Hata: Arama sorgusu boş olamaz.";
        }

        topK = Math.Clamp(topK, 1, 10);

        var docsDir = ResolveDocsDirectory();
        if (docsDir is null)
        {
            return "Hata: 'docs' klasörü bulunamadı.";
        }

        var files = Directory.GetFiles(docsDir, "*.md", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(docsDir, "*.txt", SearchOption.AllDirectories))
            .ToArray();

        if (files.Length == 0)
        {
            return "Bilgi: 'docs' klasöründe indekslenecek doküman bulunamadı.";
        }

        var chunks = new List<PolicyChunk>();
        foreach (var file in files)
        {
            var fileName = Path.GetFileName(file);
            var content = File.ReadAllText(file);
            chunks.AddRange(ChunkMarkdownBySection(fileName, content));
        }

        var queryTokens = Tokenize(query);
        var scored = chunks
            .Select(c => new
            {
                Chunk = c,
                Score = ScoreChunk(queryTokens, c)
            })
            .OrderByDescending(x => x.Score)
            .Take(topK)
            .Select(x => new
            {
                x.Chunk.SourceFile,
                x.Chunk.Section,
                RelevanceScore = Math.Round(x.Score, 3),
                x.Chunk.Content
            })
            .ToList();

        return JsonSerializer.Serialize(new
        {
            Query = query,
            TotalChunksIndexed = chunks.Count,
            Matches = scored
        }, JsonOptions);
    }

    private static string? ResolveDocsDirectory()
    {
        var envDocs = Environment.GetEnvironmentVariable("B2B_DOCS_DIR");
        if (!string.IsNullOrWhiteSpace(envDocs) && Directory.Exists(envDocs))
        {
            return envDocs;
        }

        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "docs");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
            current = current.Parent;
        }

        return null;
    }

    private static IEnumerable<PolicyChunk> ChunkMarkdownBySection(string sourceFile, string markdown)
    {
        var lines = markdown.Split(["\r\n", "\n"], StringSplitOptions.None);
        var currentSection = "Genel";
        var buffer = new List<string>();

        foreach (var line in lines)
        {
            if (line.StartsWith('#'))
            {
                if (buffer.Count > 0)
                {
                    var text = string.Join(Environment.NewLine, buffer).Trim();
                    if (!string.IsNullOrWhiteSpace(text))
                    {
                        yield return new PolicyChunk(sourceFile, currentSection, text);
                    }
                    buffer.Clear();
                }

                currentSection = line.TrimStart('#', ' ').Trim();
            }
            else
            {
                buffer.Add(line);
            }
        }

        if (buffer.Count > 0)
        {
            var tail = string.Join(Environment.NewLine, buffer).Trim();
            if (!string.IsNullOrWhiteSpace(tail))
            {
                yield return new PolicyChunk(sourceFile, currentSection, tail);
            }
        }
    }

    private static double ScoreChunk(HashSet<string> queryTokens, PolicyChunk chunk)
    {
        if (queryTokens.Count == 0)
        {
            return 0;
        }

        var sectionTokens = Tokenize(chunk.Section);
        var bodyTokens = Tokenize(chunk.Content);

        double score = 0;
        foreach (var qt in queryTokens)
        {
            if (sectionTokens.Any(t => t.Contains(qt, StringComparison.Ordinal) || qt.Contains(t, StringComparison.Ordinal)))
            {
                score += 2.0; // Başlık eşleşmesine daha yüksek ağırlık
            }
            if (bodyTokens.Any(t => t.Contains(qt, StringComparison.Ordinal) || qt.Contains(t, StringComparison.Ordinal)))
            {
                score += 1.0;
            }
        }

        return score / queryTokens.Count;
    }

    private static HashSet<string> Tokenize(string text)
    {
        var normalized = text.ToLowerInvariant()
            .Replace('ı', 'i')
            .Replace('ğ', 'g')
            .Replace('ü', 'u')
            .Replace('ş', 's')
            .Replace('ö', 'o')
            .Replace('ç', 'c');

        return Regex.Matches(normalized, @"[a-z0-9]{2,}")
            .Select(m => m.Value)
            .ToHashSet();
    }

    private sealed record PolicyChunk(string SourceFile, string Section, string Content);
}
