using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace OpenZ.Replay
{
    internal static class DebugReportDelivery
    {
        const string Endpoint = "https://script.google.com/macros/s/AKfycbyoJBZ1ZN89rTqE_L4qwr-LgBzAnksdwXuxDJ89ZPbzkvdEGpWgfIC00HuWxiytDeLB/exec";
        const int MaxReplyBytes = 2048, RetainedReports = 50;
        const string Marker = ".send";
        static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() =>
            new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }) { Timeout = TimeSpan.FromMinutes(6) });
        static readonly SemaphoreSlim UploadLock = new SemaphoreSlim(1);
        static readonly SemaphoreSlim QueueChanged = new SemaphoreSlim(0);
        static Task startupPrune = Task.CompletedTask;
        static CancellationTokenSource menuCancellation;
        static Task menuUpload;
        static UploadProgress menuProgress;
        enum DeliveryResult { RetryLater, Rejected, Delivered }

        sealed class UploadProgress
        {
            public volatile int Total, ConfirmedPercent;
        }

        internal static (int confirmed, int total, int percent) Progress
        {
            get
            {
                var progress = menuProgress;
                if (progress == null) return default;
                int total = progress.Total;
                int value = progress.ConfirmedPercent;
                return total == 0 ? default : (value / 100, total, value % 100);
            }
        }

        [Serializable]
        sealed class Receipt
        {
            public bool ok;
            public string id, sha256, error;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void StartRetention()
        {
            if (Application.isEditor || Application.isBatchMode) return;
            string directory = DebugSession.DebugDirectory;
            startupPrune = Task.Run(() => PruneOldReports(directory));
        }

        [Serializable] sealed class ReportLink { public string recordingId; }

        static HashSet<Guid> LinkedMatches(string directory)
        {
            var linked = new HashSet<Guid>();
            foreach (string path in Directory.EnumerateFiles(directory, "debug-*.zip"))
            {
                if (!TryGetReportId(Path.GetFileName(path), out _)) continue;
                try
                {
                    using var archive = ZipFile.OpenRead(path);
                    var entry = archive.GetEntry("report.json");
                    if (entry == null || entry.Length > 1024 * 1024) continue;
                    using var reader = new StreamReader(entry.Open());
                    var link = JsonUtility.FromJson<ReportLink>(reader.ReadToEnd());
                    if (Guid.TryParseExact(link?.recordingId, "N", out var id)) linked.Add(id);
                }
                catch (Exception ex) when (ex is IOException || ex is InvalidDataException ||
                    ex is UnauthorizedAccessException || ex is ArgumentException) { }
            }
            return linked;
        }

        internal static void PruneOldReports(string directory)
        {
            try
            {
                if (!Directory.Exists(directory)) return;
                var removable = new DirectoryInfo(directory).EnumerateFiles("debug-*.*")
                    .Where(file => TryGetReportId(file.Name, out _) && !File.Exists(file.FullName + Marker))
                    .GroupBy(file => file.Extension, StringComparer.OrdinalIgnoreCase)
                    .SelectMany(group => group.OrderByDescending(file => file.Name.Substring(6, 15), StringComparer.Ordinal)
                        .ThenByDescending(file => file.LastWriteTimeUtc)
                        .ThenByDescending(file => file.Name, StringComparer.Ordinal)
                        .Skip(RetainedReports))
                    .OrderBy(file => file.Extension.Equals(".br", StringComparison.OrdinalIgnoreCase)).ToArray();
                HashSet<Guid> linked = null;
                foreach (var file in removable)
                {
                    try
                    {
                        // Prune old ZIPs first. A retained or pending report must still open its match.
                        if (file.Extension.Equals(".br", StringComparison.OrdinalIgnoreCase) &&
                            TryGetReportId(file.Name, out var id) && (linked ??= LinkedMatches(directory)).Contains(id)) continue;
                        file.Delete();
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    { /* Leave unavailable files for the next startup. */ }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            { /* Local retention is best effort. */ }
        }

        static bool TryGetReportId(string name, out Guid id)
        {
            id = default;
            return (name.Length == 58 && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ||
                name.Length == 57 && name.EndsWith(".br", StringComparison.OrdinalIgnoreCase)) &&
                name.StartsWith("debug-", StringComparison.Ordinal) && name[21] == '-' &&
                DateTime.TryParseExact(name.Substring(6, 15), "yyyyMMdd-HHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _) &&
                Guid.TryParseExact(name.Substring(22, 32), "N", out id);
        }

        internal static string Queue(string path)
        {
            try
            {
                using (File.Create(path + Marker)) { }
                QueueChanged.Release();
                return "Report saved.";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "Saved locally. Could not queue the report.";
            }
        }

        // Called on Unity's main thread when the game's menu or network state changes.
        internal static void SetMenuAvailable(bool available)
        {
            if (available)
            {
                if (menuCancellation != null || Application.isBatchMode) return;
                string directory = DebugSession.DebugDirectory;
                menuCancellation = new CancellationTokenSource();
                var token = menuCancellation.Token;
                var progress = menuProgress = new UploadProgress();
                menuUpload = Task.Run(() => SendPending(directory, progress, token));
            }
            else if (menuCancellation != null)
            {
                var previous = menuCancellation;
                menuCancellation = null;
                menuProgress = null;
                previous.Cancel();
                _ = menuUpload.ContinueWith(task =>
                {
                    if (task.IsFaulted) Debug.LogWarning("Debug delivery stopped: " + task.Exception.GetBaseException().Message);
                    previous.Dispose();
                }, TaskScheduler.Default);
                menuUpload = null;
            }
        }

        static async Task SendPending(string directory, UploadProgress progress, CancellationToken cancellation)
        {
            await startupPrune.ConfigureAwait(false);
            await UploadLock.WaitAsync(cancellation).ConfigureAwait(false);
            try
            {
                while (true)
                {
                    cancellation.ThrowIfCancellationRequested();
                    while (QueueChanged.Wait(0)) { }
                    await SendBatch(directory, progress, cancellation, Client).ConfigureAwait(false);
                    await QueueChanged.WaitAsync(TimeSpan.FromMinutes(5), cancellation).ConfigureAwait(false);
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
            finally { UploadLock.Release(); }
        }

        static async Task SendBatch(string directory, UploadProgress progress, CancellationToken cancellation, Lazy<HttpClient> client)
        {
            try
            {
                if (!Directory.Exists(directory)) return;
                var paths = Directory.EnumerateFiles(directory, "debug-*" + Marker)
                    .OrderBy(path => path, StringComparer.Ordinal)
                    .Select(marker => marker.Substring(0, marker.Length - Marker.Length))
                    .Where(path => TryGetReportId(Path.GetFileName(path), out _) && File.Exists(path))
                    .ToArray();
                int confirmed = 0;
                progress.ConfirmedPercent = 0;
                progress.Total = paths.Length;
                foreach (string path in paths)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (!TryGetReportId(Path.GetFileName(path), out var id)) continue;
                    try
                    {
                        using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 32768, useAsync: true);
                        if (file.Length > 0 && await Send(client.Value, id.ToString("N"), file,
                            path.EndsWith(".br", StringComparison.OrdinalIgnoreCase), progress, confirmed, cancellation).ConfigureAwait(false) == DeliveryResult.Delivered)
                        {
                            File.Delete(path + Marker);
                            confirmed++;
                        }
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                        ex is HttpRequestException || ex is OperationCanceledException || ex is ArgumentException)
                    {
                        cancellation.ThrowIfCancellationRequested();
                    }
                    finally { progress.ConfirmedPercent = confirmed * 100; }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is HttpRequestException || ex is OperationCanceledException || ex is ArgumentException)
            { /* Keep the queue for the next eligible menu. */ }
            finally { progress.Total = 0; }
        }

        static async Task<DeliveryResult> Send(HttpClient client, string id, Stream file, bool match,
            UploadProgress progress, int confirmed, CancellationToken cancellation)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromMinutes(5));
            var token = timeout.Token;
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
            var content = new ArchiveBody(id, file, match, progress, confirmed, token);
            request.Content = content;
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                return await ReadReceipt(response, content, id, token).ConfigureAwait(false);

            var location = response.Headers.Location;
            // Apps Script serves its receipts from a separate Google host. Fetch only the receipt there.
            if ((response.StatusCode != HttpStatusCode.Found && response.StatusCode != HttpStatusCode.SeeOther) ||
                location == null || !location.IsAbsoluteUri || location.Scheme != Uri.UriSchemeHttps ||
                location.Host != "script.googleusercontent.com" || !location.IsDefaultPort || location.UserInfo.Length != 0)
                return DeliveryResult.RetryLater;
            using var receiptRequest = new HttpRequestMessage(HttpMethod.Get, location);
            using var receipt = await client.SendAsync(receiptRequest, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            return receipt.IsSuccessStatusCode ? await ReadReceipt(receipt, content, id, token).ConfigureAwait(false) :
                DeliveryResult.RetryLater;
        }

        static async Task<DeliveryResult> ReadReceipt(HttpResponseMessage response, ArchiveBody content, string id, CancellationToken token)
        {
            if (response.Content.Headers.ContentType?.MediaType != "application/json" || content.Hash == null)
                return DeliveryResult.RetryLater;
            using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            var data = new byte[MaxReplyBytes + 1];
            int length = 0;
            while (length < data.Length)
            {
                int read = await stream.ReadAsync(data, length, data.Length - length, token).ConfigureAwait(false);
                if (read == 0) break;
                length += read;
            }
            if (length == 0 || length > MaxReplyBytes) return DeliveryResult.RetryLater;
            var reply = JsonUtility.FromJson<Receipt>(Encoding.UTF8.GetString(data, 0, length));
            if (reply?.ok == true)
                return reply.id == id && string.Equals(reply.sha256, content.Hash, StringComparison.OrdinalIgnoreCase)
                    ? DeliveryResult.Delivered : DeliveryResult.RetryLater;
            return reply?.error is "zip" or "size" or "format" or "conflict" ? DeliveryResult.Rejected : DeliveryResult.RetryLater;
        }

        sealed class ArchiveBody : HttpContent
        {
            static readonly byte[] Suffix = Encoding.ASCII.GetBytes("\"}");
            readonly byte[] prefix;
            readonly Stream source;
            readonly UploadProgress progress;
            readonly int confirmed;
            readonly CancellationToken token;
            internal string Hash { get; private set; }

            internal ArchiveBody(string id, Stream source, bool match, UploadProgress progress, int confirmed, CancellationToken token)
            {
                this.source = source;
                this.progress = progress;
                this.confirmed = confirmed;
                this.token = token;
                prefix = Encoding.ASCII.GetBytes("{\"fork\":\"OpenZ-VK\",\"id\":\"" + id + "\",\"" + (match ? "br" : "zip") + "\":\"");
                Headers.ContentType = new MediaTypeHeaderValue("application/json");
            }

            protected override bool TryComputeLength(out long length)
            {
                length = prefix.Length + ((source.Length + 2) / 3) * 4 + Suffix.Length;
                return true;
            }

            protected override async Task SerializeToStreamAsync(Stream stream, TransportContext context)
            {
                source.Position = 0;
                using var sha = SHA256.Create();
                using var input = new CryptoStream(source, sha, CryptoStreamMode.Read, leaveOpen: true);
                await stream.WriteAsync(prefix, 0, prefix.Length, token).ConfigureAwait(false);
                // A full block has no Base64 padding and can be sent independently of the next one.
                var raw = new byte[24 * 1024];
                var chars = new char[32 * 1024];
                var encoded = new byte[chars.Length];
                long sent = 0, length = source.Length;
                while (true)
                {
                    int count = 0;
                    while (count < raw.Length)
                    {
                        int read = await input.ReadAsync(raw, count, raw.Length - count, token).ConfigureAwait(false);
                        if (read == 0) break;
                        count += read;
                    }
                    if (count == 0) break;
                    int charCount = Convert.ToBase64CharArray(raw, 0, count, chars, 0);
                    int size = Encoding.ASCII.GetBytes(chars, 0, charCount, encoded, 0);
                    await stream.WriteAsync(encoded, 0, size, token).ConfigureAwait(false);
                    sent += count;
                    progress.ConfirmedPercent = confirmed * 100 + (int)Math.Min(99, 100.0 * sent / length);
                    if (count < raw.Length) break;
                }
                await stream.WriteAsync(Suffix, 0, Suffix.Length, token).ConfigureAwait(false);
                Hash = BitConverter.ToString(sha.Hash).Replace("-", "");
            }
        }
    }
}
