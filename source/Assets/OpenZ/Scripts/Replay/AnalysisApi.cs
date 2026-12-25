using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace OpenZ.Replay
{
    internal static class AnalysisApi
    {
        [Serializable] sealed class Message { public string role, content; }
        [Serializable] sealed class ChatRequest { public string model; public int max_tokens = 6000; public Message[] messages; }
        [Serializable] sealed class OpenAIRequest { public string model, input; public bool store = false; public int max_output_tokens = 6000; }
        [Serializable] sealed class Part { public string text, type; }
        [Serializable] sealed class Output { public Part[] content; }
        [Serializable] sealed class Choice { public Message message; }
        [Serializable] sealed class Reply { public Choice[] choices; public string model; public Part[] content; public Output[] output; }

        internal static string Prepare(AnalysisRecording match)
        {
            var text = new StringBuilder(AnalysisExport.TaskText(match.Info.id));
            text.AppendLine()
                .AppendLine("Return raw JSON only. You have the full event log selected for analysis and periodic observations. Report uncertainty between samples.")
                .AppendLine(AnalysisExport.Guide).AppendLine("Match observations follow.")
                .Append("Map ").Append(match.Info.map).Append(" Seat ").Append(match.Info.seat)
                .Append(" Dimensions in tiles ").Append(match.Map.width).Append('x').Append(match.Map.height)
                .AppendLine().AppendLine(match.Rules)
                .AppendLine("Samples in seconds. Changed objects only: id,type,team,x,y,hp,order,target. Minus prefix means no longer observed.");
            var previous = new System.Collections.Generic.Dictionary<int, string>();
            double next = 0;
            foreach (var frame in match.Frames)
            {
                if (frame.gameTime < next && frame != match.Frames.Last()) continue;
                next = frame.gameTime + 15;
                text.Append(Seconds(frame.gameTime)).Append(" zones ").AppendJoin(",", frame.territoryOwners).AppendLine();
                var current = new System.Collections.Generic.Dictionary<int, string>();
                foreach (var u in frame.objects)
                {
                    if (u.destroyed) continue;
                    string row = $"{u.id},{u.type},{u.owner},{u.x},{u.y},{u.hp},{u.order},{u.target}";
                    current[u.id] = row;
                    if (!previous.TryGetValue(u.id, out string old) || old != row) text.AppendLine(row);
                }
                foreach (int id in previous.Keys) if (!current.ContainsKey(id)) text.Append('-').AppendLine(id.ToString());
                previous = current;
            }
            int index = 0;
            text.AppendLine("Events in game seconds:");
            foreach (var entry in match.Events)
            {
                while (index + 1 < match.Frames.Length && match.Frames[index].tick < entry.tick) index++;
                text.Append(Seconds(match.Frames[index].gameTime)).Append(' ').AppendLine(entry.text);
            }
            return text.ToString();
        }

        static string Seconds(double time) => time.ToString("0.###", CultureInfo.InvariantCulture);

        internal enum Provider { OpenAI, Anthropic, Compatible, ChatGPT, Claude }

        [Serializable] sealed class PlanRequest
        {
            public string model;
            public Message[] input;
            public bool stream = true, store = false;
        }
        [Serializable] sealed class PlanEvent { public string type; public Reply response; }

        internal static string PlanBody(string model, string prompt, string effort)
        {
            string json = JsonUtility.ToJson(new PlanRequest { model = model,
                input = new[] { new Message { role = "user", content = prompt } } });
            if (string.IsNullOrEmpty(effort) || effort == "auto") return json;
            return json.TrimEnd('}') + @",""reasoning"":" + JsonUtility.ToJson(new AnalysisChatGPT.Effort { effort = effort }) + "}";
        }

        static async Task<Reply> ReadPlan(HttpContent content, CancellationToken token)
        {
            using var stream = await content.ReadAsStreamAsync().ConfigureAwait(false);
            using var stop = token.Register(stream.Dispose);
            using var reader = new StreamReader(stream);
            while (await reader.ReadLineAsync().ConfigureAwait(false) is string line)
            {
                token.ThrowIfCancellationRequested();
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                string data = line.Substring(5).Trim();
                if (data == "[DONE]") break;
                var item = JsonUtility.FromJson<PlanEvent>(data);
                if (item.type == "response.completed" && item.response?.output != null) return item.response;
                if (item.type is "response.failed" or "response.incomplete" or "error")
                    throw new IOException(data.Contains("subscription_sharing_usage_") ?
                        "ChatGPT plan quota unavailable. Check your limits in ChatGPT." : "ChatGPT could not complete this review.");
            }
            throw new IOException("ChatGPT stream interrupted. No comments saved.");
        }

        static Uri ChatEndpoint(string url)
        {
            if (!Uri.TryCreate(url?.Trim(), UriKind.Absolute, out var uri) ||
                !(uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback) ||
                uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                throw new InvalidDataException("Use an HTTPS base URL without credentials or query. HTTP is allowed on localhost.");
            string path = uri.GetLeftPart(UriPartial.Path).TrimEnd('/');
            return new Uri(path.EndsWith("/chat/completions", StringComparison.Ordinal) ? path : path + "/chat/completions");
        }

        internal static async Task<AnalysisNotes> Request(Provider provider, string url, string model, string key, string prompt,
            AnalysisRecording match, CancellationToken token, HttpMessageHandler handler = null, Action<string> progress = null,
            string account = null, string effort = null)
        {
            if (provider == Provider.Claude)
            {
                string review = await AnalysisClaude.Review(model, prompt, token, progress).ConfigureAwait(false);
                return ValidateReview(review, "Claude", model, match, token, progress);
            }
            bool plan = provider == Provider.ChatGPT;
            if (plan)
            {
                if (string.IsNullOrEmpty(account) || string.IsNullOrWhiteSpace(model)) throw new IOException("Select a ChatGPT account and model.");
                key = await AnalysisChatGPT.Access(account, token).ConfigureAwait(false);
            }
            bool claude = provider == Provider.Anthropic, compatible = provider == Provider.Compatible;
            var endpoint = compatible ? ChatEndpoint(url) : new Uri(claude
                ? "https://api.anthropic.com/v1/messages" : "https://api.openai.com/v1/responses");
            if (string.IsNullOrWhiteSpace(model) || !endpoint.IsLoopback && string.IsNullOrWhiteSpace(key))
                throw new InvalidDataException("Enter a model ID and API key. The key is optional on localhost.");
            string body = plan ? PlanBody(model, prompt, effort) : claude || compatible
                ? JsonUtility.ToJson(new ChatRequest { model = model, messages = new[] { new Message { role = "user", content = prompt } } })
                : JsonUtility.ToJson(new OpenAIRequest { model = model, input = prompt });
            using var client = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
                { Timeout = TimeSpan.FromMinutes(5), MaxResponseContentBufferSize = 4194304 };
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            if (claude)
            {
                request.Headers.Add("x-api-key", key.Trim());
                request.Headers.Add("anthropic-version", "2023-06-01");
            }
            else if (!string.IsNullOrWhiteSpace(key)) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
            request.Content = new StringContent(body, Encoding.UTF8, "application/json");
            progress?.Invoke("Waiting for the provider");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromMinutes(5));
            using var response = await client.SendAsync(request, plan ? HttpCompletionOption.ResponseHeadersRead :
                HttpCompletionOption.ResponseContentRead, deadline.Token).ConfigureAwait(false);
            if (plan && !response.IsSuccessStatusCode)
                throw new IOException((int)response.StatusCode == 429 ? "ChatGPT limit reached. Try later." :
                    $"ChatGPT HTTP {(int)response.StatusCode}. Check plan access, model and match size.");
            if (!response.IsSuccessStatusCode)
                throw new IOException($"Provider returned HTTP {(int)response.StatusCode}. Check model, key, context size and quota.");
            token.ThrowIfCancellationRequested();
            progress?.Invoke("Reading the response");
            var reply = plan ? await ReadPlan(response.Content, deadline.Token).ConfigureAwait(false) :
                JsonUtility.FromJson<Reply>(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
            var parts = claude ? reply.content : reply.output?.SelectMany(o => o.content ?? Array.Empty<Part>()).ToArray();
            string result = string.Concat((parts ?? Array.Empty<Part>()).Where(p => p.type is "text" or "output_text").Select(p => p.text)).Trim();
            if (compatible)
            {
                result = reply.choices?.FirstOrDefault()?.message?.content?.Trim();
                if (string.IsNullOrEmpty(result))
                    throw new InvalidDataException("Expected a Chat Completions response. Check the URL and model.");
            }
            string name = plan ? "ChatGPT" : compatible ? endpoint.IdnHost : claude ? "Anthropic" : "OpenAI";
            return ValidateReview(result, name, string.IsNullOrWhiteSpace(reply.model) ? model : reply.model, match, token, progress);
        }

        static AnalysisNotes ValidateReview(string result, string provider, string model, AnalysisRecording match,
            CancellationToken token, Action<string> progress)
        {
            if (result.StartsWith("```") && result.EndsWith("```") && result.Contains("\n"))
                result = result.Substring(result.IndexOf('\n') + 1).TrimEnd('`').Trim();
            token.ThrowIfCancellationRequested();
            progress?.Invoke("Checking comments and timestamps");
            var notes = AnalysisNotes.Parse(result);
            if (notes.comments.Any(comment => !comment.Marked))
                throw new InvalidDataException("The provider omitted highlights. Each comment needs a unit or area.");
            notes.Validate(match);
            notes.provider = provider;
            notes.model = model;
            return AnalysisNotes.Parse(JsonUtility.ToJson(notes));
        }
    }
}
