using System;
using System.IO;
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
        const int MaxZipBytes = 8 * 1024 * 1024, MaxReplyBytes = 2048;
        const string Marker = ".send";
        static readonly Lazy<HttpClient> Client = new Lazy<HttpClient>(() =>
            new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false }));
        static readonly SemaphoreSlim UploadLock = new SemaphoreSlim(1);

        [Serializable]
        sealed class Receipt
        {
            public bool ok;
            public string id, sha256;
        }

        internal static string Queue(string path)
        {
            try
            {
                if (new FileInfo(path).Length > MaxZipBytes)
                    return "Saved locally. Reports over 8 MiB cannot be sent.";
                using (File.Create(path + Marker)) { }
                return "Saved. The report will be sent from the main menu.";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return "Saved locally. Could not queue the report.";
            }
        }

        internal static async Task SendPending(string directory, CancellationToken cancellation)
        {
            if (!await UploadLock.WaitAsync(0, cancellation).ConfigureAwait(false)) return;
            try
            {
                if (!Directory.Exists(directory)) return;
                foreach (string marker in Directory.EnumerateFiles(directory, "debug-*.zip" + Marker).OrderBy(path => path, StringComparer.Ordinal))
                {
                    cancellation.ThrowIfCancellationRequested();
                    string path = marker.Substring(0, marker.Length - Marker.Length);
                    string name = Path.GetFileNameWithoutExtension(path);
                    string suffix = name.Substring(name.LastIndexOf('-') + 1);
                    if (!Guid.TryParseExact(suffix, "N", out var id) || !File.Exists(path)) continue;
                    using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 32768, useAsync: true);
                    if (file.Length == 0 || file.Length > MaxZipBytes) continue;
                    if (await Send(id.ToString("N"), file, cancellation).ConfigureAwait(false))
                        File.Delete(marker);
                    else
                        break;
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                ex is HttpRequestException || ex is OperationCanceledException || ex is ArgumentException)
            { /* Keep the queue for the next visit to the main menu. */ }
            finally { UploadLock.Release(); }
        }

        static async Task<bool> Send(string id, Stream file, CancellationToken cancellation)
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
            timeout.CancelAfter(TimeSpan.FromSeconds(30));
            var token = timeout.Token;
            using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
            var content = new ZipBody(id, file, token);
            request.Content = content;
            using var response = await Client.Value.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
                return await HasReceipt(response, content, id, token).ConfigureAwait(false);

            var location = response.Headers.Location;
            // Apps Script serves its receipts from a separate Google host. Fetch only the receipt there.
            if ((response.StatusCode != HttpStatusCode.Found && response.StatusCode != HttpStatusCode.SeeOther) ||
                location == null || !location.IsAbsoluteUri || location.Scheme != Uri.UriSchemeHttps ||
                location.Host != "script.googleusercontent.com" || !location.IsDefaultPort || location.UserInfo.Length != 0)
                return false;
            using var receiptRequest = new HttpRequestMessage(HttpMethod.Get, location);
            using var receipt = await Client.Value.SendAsync(receiptRequest, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false);
            return receipt.IsSuccessStatusCode && await HasReceipt(receipt, content, id, token).ConfigureAwait(false);
        }

        static async Task<bool> HasReceipt(HttpResponseMessage response, ZipBody content, string id, CancellationToken token)
        {
            if (response.Content.Headers.ContentType?.MediaType != "application/json" || content.Hash == null)
                return false;
            using var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
            var data = new byte[MaxReplyBytes + 1];
            int length = 0;
            while (length < data.Length)
            {
                int read = await stream.ReadAsync(data, length, data.Length - length, token).ConfigureAwait(false);
                if (read == 0) break;
                length += read;
            }
            if (length == 0 || length > MaxReplyBytes) return false;
            var reply = JsonUtility.FromJson<Receipt>(Encoding.UTF8.GetString(data, 0, length));
            return reply?.ok == true && reply.id == id && string.Equals(reply.sha256, content.Hash, StringComparison.OrdinalIgnoreCase);
        }

        sealed class ZipBody : HttpContent
        {
            static readonly byte[] Suffix = Encoding.ASCII.GetBytes("\"}");
            readonly byte[] prefix;
            readonly Stream source;
            readonly CancellationToken token;
            internal string Hash { get; private set; }

            internal ZipBody(string id, Stream source, CancellationToken token)
            {
                this.source = source;
                this.token = token;
                prefix = Encoding.ASCII.GetBytes("{\"id\":\"" + id + "\",\"zip\":\"");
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
                    if (count < raw.Length) break;
                }
                await stream.WriteAsync(Suffix, 0, Suffix.Length, token).ConfigureAwait(false);
                Hash = BitConverter.ToString(sha.Hash).Replace("-", "");
            }
        }
    }
}
