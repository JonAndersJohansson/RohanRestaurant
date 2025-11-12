using Microsoft.Extensions.Caching.Memory;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace Services.Chatbot.Clients
{
    public class OpenAIClient : IOpenAIClient
    {
        private readonly IChatCompletionService _chatCompletionService;
        private readonly IMemoryCache _memoryCache;

        private readonly string _menuFilePath =
            Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "data", "menu.txt");

        private static string CacheKey(string sessionId) => $"chat:{sessionId}";

        public OpenAIClient(IChatCompletionService chatCompletionService, IMemoryCache memoryCache)
        {
            _chatCompletionService = chatCompletionService;
            _memoryCache = memoryCache;
        }

        public async Task<string> AskAsync(string userMessage, string sessionId, CancellationToken ct = default)
        {
            var history = GetOrCreateHistory(sessionId);

            if (LooksLikeMenuQuestion(userMessage) || IsSectionQuestion(userMessage) || IsAllergenQuestion(userMessage))
            {
                var menu = TryGetMenuFromFile();
                if (!string.IsNullOrWhiteSpace(menu))
                {
                    var snippet = ExtractRelevantMenu(menu!, userMessage, maxChars: 3000);
                    if (!string.IsNullOrWhiteSpace(snippet))
                    {
                        history.AddSystemMessage(
                            "DATA (intern meny – använd endast detta vid menyfrågor):\n" + snippet);
                    }
                }
            }

            history.AddUserMessage(userMessage);

            var settings = new OpenAIPromptExecutionSettings
            {
                MaxTokens = 400,
                Temperature = 0.2
            };

            var reply = await _chatCompletionService.GetChatMessageContentAsync(
                history,
                settings,
                cancellationToken: ct);

            var text = reply?.Content ?? string.Empty;
            history.AddAssistantMessage(text);
            return text;
        }

        public void Clear(string sessionId) => _memoryCache.Remove(CacheKey(sessionId));

        private ChatHistory GetOrCreateHistory(string sessionId)
        {
            return _memoryCache.GetOrCreate(CacheKey(sessionId), entry =>
            {
                entry.SlidingExpiration = TimeSpan.FromMinutes(30);

                var history = new ChatHistory();
                history.AddSystemMessage(
                    "Du är Éomer som arbetar på restaurangen 'Meduseld' i Edoras. Du talar svenska och kan gärna färga tonen med " +
                    "Rohan-referenser." + 
                    "Svara endast på frågor om restaurangen, den har Rohan-tema" + 
                    "Om något saknas i underlaget: säg att du inte vet och hänvisa till contact@meduseld.se.");
                history.AddSystemMessage($"Dagens datum (UTC): {DateTime.UtcNow:yyyy-MM-dd}.");

                return history;
            })!;
        }

        // -------------------------------------------------------
        //                MENY: Hjälpmetoder
        // -------------------------------------------------------

        private string? TryGetMenuFromFile()
        {
            if (string.IsNullOrWhiteSpace(_menuFilePath) || !File.Exists(_menuFilePath))
                return null;

            var cacheKey = $"menu:file:{_menuFilePath}";
            if (_memoryCache.TryGetValue(cacheKey, out string cached))
                return cached;

            var text = File.ReadAllText(_menuFilePath);

            _memoryCache.Set(cacheKey, text, new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                Priority = CacheItemPriority.Low
            });

            return text;
        }

        private bool LooksLikeMenuQuestion(string msg)
        {
            if (string.IsNullOrWhiteSpace(msg)) return false;
            msg = msg.ToLowerInvariant();
            string[] keys = {
                "meny","menyn","rätter","rätt","allergi","allergen","veg","vegetarisk","vegansk",
                "gluten","laktos","honung","öppettider","öppet","pris","priser","frukost","lunch",
                "middag","efterrätt","efterrätter","dessert","dryck","drycker","barn", "kontakt", "adress", "gata"
            };
            return keys.Any(k => msg.Contains(k));
        }

        private sealed class MenuBlocks
        {
            public Dictionary<string, string> Sections { get; } = new(StringComparer.OrdinalIgnoreCase);
            public string OverviewLine =>
                "Sektioner: " + string.Join(", ",
                    new[] { "FRUKOST", "LUNCH", "MIDDAG", "EFTERRÄTTER", "DRYCKER", "ÖPPETTIDER", "KONTAKT" }
                    .Where(Sections.ContainsKey));
        }

        private MenuBlocks ParseMenu(string menuText)
        {
            var blocks = new MenuBlocks();
            var lines = menuText.Replace("\r\n", "\n").Split('\n');
            string? current = null;
            var buffer = new List<string>();

            void Flush()
            {
                if (!string.IsNullOrWhiteSpace(current))
                    blocks.Sections[current!] = string.Join("\n", buffer).Trim();
                buffer.Clear();
            }

            foreach (var raw in lines)
            {
                var line = raw.TrimEnd();

                if (!string.IsNullOrWhiteSpace(line) && line.EndsWith(":") && line.ToUpperInvariant() == line)
                {
                    Flush();
                    current = line.TrimEnd(':').Trim();
                    continue;
                }
                buffer.Add(line);
            }
            Flush();
            return blocks;
        }

        private static readonly string[] SectionKeywords = {
            "frukost","lunch","middag","efterrätt","efterrätter","dessert","dryck","drycker","öppettider","öppet","stängt", "kontakt","adress","telefon","mail"
        };

        private static readonly (string key, string[] synonyms)[] SectionMap = new[]
        {
            ("FRUKOST",    new[]{ "frukost" }),
            ("LUNCH",      new[]{ "lunch" }),
            ("MIDDAG",     new[]{ "middag","kväll","afton" }),
            ("EFTERRÄTTER",new[]{ "efterrätt","efterrätter","dessert","desserter","sötsaker" }),
            ("DRYCKER",    new[]{ "dryck","drycker","dricka" }),
            ("ÖPPETTIDER", new[]{ "öppettider","öppet","stängt","stängd","tider" }),
            ("KONTAKT",    new[]{ "kontakt","adress","gata","telefon", "telefonnummer", "mail","e-post","email" }),
        };

        private static readonly string[] AllergenTerms = {
            "gluten","laktos","nöt","nötter","mandel","honung","ägg","fisk","skaldjur",
            "soja","selleri","senap","sesam","sulfiter","jordnöt","jordnötter",
            "fläsk","fläskkött","kyckling","nötkött","lamm","lammlägg","korn"
        };

        private bool IsSectionQuestion(string msg) =>
            SectionKeywords.Any(k => msg.Contains(k, StringComparison.OrdinalIgnoreCase));

        private string? SectionFromMessage(string msg)
        {
            foreach (var (section, keys) in SectionMap)
                if (keys.Any(k => msg.Contains(k, StringComparison.OrdinalIgnoreCase)))
                    return section;
            return null;
        }

        private bool IsAllergenQuestion(string msg) =>
            AllergenTerms.Any(a => msg.Contains(a, StringComparison.OrdinalIgnoreCase));

        private string ExtractBySection(MenuBlocks blocks, string section)
        {
            if (blocks.Sections.TryGetValue(section, out var body) && !string.IsNullOrWhiteSpace(body))
                return $"{blocks.OverviewLine}\n\n[{section}]\n{body}".Trim();

            var all = string.Join("\n\n",
                blocks.Sections.Select(kv => $"[{kv.Key}]\n{kv.Value}"));
            return $"{blocks.OverviewLine}\n\n[HELA MENYN]\n{all}";
        }

        private string ExtractByAllergen(string menuText, string userMessage, int maxChars)
        {
            var lines = menuText.Replace("\r\n", "\n").Split('\n');
            var wanted = AllergenTerms
                .Where(a => userMessage.Contains(a, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (wanted.Count == 0) wanted = new List<string>(AllergenTerms);

            var chunks = new List<string>();
            for (int i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (wanted.Any(a => line.Contains(a, StringComparison.OrdinalIgnoreCase)))
                {
                    var start = Math.Max(0, i - 1);
                    var end = Math.Min(lines.Length - 1, i + 1);
                    var piece = string.Join("\n", lines[start..(end + 1)]).Trim();
                    if (!string.IsNullOrWhiteSpace(piece))
                        chunks.Add(piece);
                }
            }

            var unique = chunks.Distinct().ToList();
            var result = string.Join("\n---\n", unique);
            if (result.Length > maxChars) result = result[..maxChars] + "\n…(kortat)";
            return result;
        }

        private string ExtractRelevantMenu(string menuText, string userMessage, int maxChars)
        {
            var blocks = ParseMenu(menuText);

            if (IsSectionQuestion(userMessage))
            {
                var sec = SectionFromMessage(userMessage);
                if (sec != null) return Truncate(ExtractBySection(blocks, sec), maxChars);
            }

            if (IsAllergenQuestion(userMessage))
            {
                var a = ExtractByAllergen(menuText, userMessage, maxChars);
                if (!string.IsNullOrWhiteSpace(a)) return a;
            }

            var overview = blocks.OverviewLine;
            var firstTwo = new[] { "FRUKOST", "LUNCH" }
                .Where(blocks.Sections.ContainsKey)
                .Select(s => $"[{s}]\n{blocks.Sections[s]}");
            var combined = (overview + "\n\n" + string.Join("\n\n", firstTwo)).Trim();
            return Truncate(combined, maxChars);

            static string Truncate(string s, int max)
                => s.Length > max ? s[..max] + "\n…(kortat)" : s;
        }
    }
}
