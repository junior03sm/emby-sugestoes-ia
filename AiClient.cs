using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace EmbySugestoesIA
{
    public class MovieLine
    {
        public int Number;
        public string Title;
        public int? Year;
        public string Genres;
    }

    public class AiHttpException : InvalidOperationException
    {
        public int StatusCode { get; private set; }

        public AiHttpException(int statusCode, string message) : base(message)
        {
            StatusCode = statusCode;
        }
    }

    public class Suggestion
    {
        public string Name;
        public string Reason;
        public List<int> Numbers = new List<int>();
    }

    // Lógica sem dependência do Emby: monta o pedido, chama a IA e lê a resposta.
    public static class AiClient
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromMinutes(4) };

        public const string SystemPrompt =
            "Você é um curador de filmes. Receberá uma lista numerada de filmes da biblioteca do usuário. " +
            "Sugira categorias temáticas criativas e, dentro de cada uma, filmes DESSA lista. " +
            "Use somente os números que aparecem na lista. " +
            "Responda APENAS neste formato, sem nenhum outro texto:\n" +
            "CATEGORIA: <nome curto> | <motivo em uma frase>\n" +
            "<números dos filmes separados por vírgula>\n" +
            "Repita o bloco para cada categoria. Responda em português do Brasil.";

        public static string BuildUserPrompt(IList<MovieLine> movies, PluginConfiguration cfg)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Biblioteca (número | título (ano) | gêneros):");
            foreach (var m in movies)
            {
                sb.Append(m.Number).Append(" | ").Append(m.Title);
                if (m.Year.HasValue) sb.Append(" (").Append(m.Year.Value).Append(")");
                if (!string.IsNullOrWhiteSpace(m.Genres)) sb.Append(" | ").Append(m.Genres);
                sb.AppendLine();
            }
            sb.AppendLine();
            if (!string.IsNullOrWhiteSpace(cfg.Taste))
            {
                sb.AppendLine("Gosto do usuário: " + cfg.Taste.Trim());
                sb.AppendLine();
            }
            sb.AppendLine(
                "Crie " + cfg.NumCategories + " categorias, cada uma com até " + cfg.MoviesPerCategory +
                " filmes da lista acima. Misture categorias por clima/ocasião (ex.: noite leve, maratona) " +
                "com categorias por gênero ou época, e inclua alguns títulos menos óbvios.");
            return sb.ToString();
        }

        // Tenta de novo (espera 5, 15, 30 e 60 segundos) quando o provedor está sobrecarregado.
        public static async Task<string> AskAsync(PluginConfiguration cfg, string system, string user, CancellationToken ct)
        {
            int[] waits = { 5, 15, 30, 60 };
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return await AskOnceAsync(cfg, system, user, ct).ConfigureAwait(false);
                }
                catch (AiHttpException ex)
                {
                    bool temporary = ex.StatusCode == 429 || ex.StatusCode >= 500;
                    if (!temporary || attempt >= waits.Length) throw;
                    await Task.Delay(TimeSpan.FromSeconds(waits[attempt]), ct).ConfigureAwait(false);
                }
            }
        }

        private static async Task<string> AskOnceAsync(PluginConfiguration cfg, string system, string user, CancellationToken ct)
        {
            string provider = (cfg.Provider ?? "openai").Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(cfg.Model))
                throw new InvalidOperationException("Informe o modelo da IA nas configurações do plugin.");

            HttpRequestMessage req;
            string body;
            if (provider == "anthropic")
            {
                string baseUrl = string.IsNullOrWhiteSpace(cfg.BaseUrl) ? "https://api.anthropic.com" : cfg.BaseUrl.Trim().TrimEnd('/');
                req = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/v1/messages");
                req.Headers.Add("x-api-key", cfg.ApiKey.Trim());
                req.Headers.Add("anthropic-version", "2023-06-01");
                body = "{\"model\":\"" + Escape(cfg.Model.Trim()) + "\",\"max_tokens\":4096,\"system\":\"" + Escape(system) +
                       "\",\"messages\":[{\"role\":\"user\",\"content\":\"" + Escape(user) + "\"}]}";
            }
            else
            {
                string baseUrl = string.IsNullOrWhiteSpace(cfg.BaseUrl) ? "https://api.openai.com/v1" : cfg.BaseUrl.Trim().TrimEnd('/');
                req = new HttpRequestMessage(HttpMethod.Post, baseUrl + "/chat/completions");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", cfg.ApiKey.Trim());
                body = "{\"model\":\"" + Escape(cfg.Model.Trim()) + "\",\"messages\":[" +
                       "{\"role\":\"system\",\"content\":\"" + Escape(system) + "\"}," +
                       "{\"role\":\"user\",\"content\":\"" + Escape(user) + "\"}]}";
            }
            req.Content = new StringContent(body, Encoding.UTF8, "application/json");

            using (req)
            using (var resp = await Http.SendAsync(req, ct).ConfigureAwait(false))
            {
                string text = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                if (!resp.IsSuccessStatusCode)
                    throw new AiHttpException((int)resp.StatusCode, "A IA respondeu " + (int)resp.StatusCode + ": " + Truncate(text, 300));

                string content = ExtractString(text, provider == "anthropic" ? "text" : "content");
                if (string.IsNullOrWhiteSpace(content))
                    throw new InvalidOperationException("A resposta da IA veio vazia: " + Truncate(text, 300));
                return content;
            }
        }

        public static List<Suggestion> ParseSuggestions(string text, int maxNumber)
        {
            var result = new List<Suggestion>();
            if (string.IsNullOrEmpty(text)) return result;

            var header = new Regex(@"^[\s\*#`]*CATEGORIA\s*:\s*(.+?)[\s\*`]*$", RegexOptions.IgnoreCase);
            var digits = new Regex(@"\d+");
            Suggestion current = null;

            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;

                var m = header.Match(line);
                if (m.Success)
                {
                    string[] parts = m.Groups[1].Value.Split(new[] { '|' }, 2);
                    current = new Suggestion
                    {
                        Name = parts[0].Trim().Trim('*', '"'),
                        Reason = parts.Length > 1 ? parts[1].Trim() : ""
                    };
                    result.Add(current);
                    continue;
                }

                if (current == null) continue;
                foreach (Match d in digits.Matches(line))
                {
                    int n;
                    if (int.TryParse(d.Value, out n) && n >= 1 && n <= maxNumber && !current.Numbers.Contains(n))
                        current.Numbers.Add(n);
                }
            }
            return result;
        }

        public static string Escape(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder(s.Length + 16);
            foreach (char c in s)
            {
                switch (c)
                {
                    case '\\': sb.Append("\\\\"); break;
                    case '"': sb.Append("\\\""); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < 0x20) sb.Append("\\u").Append(((int)c).ToString("x4"));
                        else sb.Append(c);
                        break;
                }
            }
            return sb.ToString();
        }

        // Acha a primeira ocorrência de "chave": "texto" e devolve o texto já decodificado.
        public static string ExtractString(string json, string key)
        {
            string needle = "\"" + key + "\"";
            int pos = 0;
            while (true)
            {
                int i = json.IndexOf(needle, pos, StringComparison.Ordinal);
                if (i < 0) return null;
                int j = i + needle.Length;
                while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                if (j < json.Length && json[j] == ':')
                {
                    j++;
                    while (j < json.Length && char.IsWhiteSpace(json[j])) j++;
                    if (j < json.Length && json[j] == '"')
                        return DecodeString(json, j + 1);
                }
                pos = i + needle.Length;
            }
        }

        private static string DecodeString(string json, int start)
        {
            var sb = new StringBuilder();
            for (int i = start; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '"') return sb.ToString();
                if (c != '\\') { sb.Append(c); continue; }

                i++;
                if (i >= json.Length) break;
                char e = json[i];
                switch (e)
                {
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'u':
                        if (i + 4 < json.Length)
                        {
                            int code;
                            if (int.TryParse(json.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber,
                                    System.Globalization.CultureInfo.InvariantCulture, out code))
                                sb.Append((char)code);
                            i += 4;
                        }
                        break;
                    default: sb.Append(e); break; // \" \\ \/
                }
            }
            return sb.ToString();
        }

        private static string Truncate(string s, int max)
        {
            if (s == null) return "";
            return s.Length <= max ? s : s.Substring(0, max) + "...";
        }
    }
}
