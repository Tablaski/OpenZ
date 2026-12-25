using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace OpenZ.Replay
{
    // Sign in with ChatGPT for open-source desktop apps. Never share credentials with custom endpoints.
    internal static class AnalysisChatGPT
    {
        const string Issuer = "https://auth.openai.com", Resource = "https://api.openai.com/v1";
        const string Dynamic = "dynamic_agent_client";
        static readonly HttpClient Http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
            { Timeout = TimeSpan.FromSeconds(35), MaxResponseContentBufferSize = 2097152 };
        static readonly SemaphoreSlim Gate = new(1, 1);
        static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

        [Serializable] internal class Effort { public string effort; }
        [Serializable] internal class Model
        {
            public string slug, display_name, visibility;
            public Effort[] supported_reasoning_levels;
            internal string[] Levels => new[] { "auto" }.Concat((supported_reasoning_levels ?? Array.Empty<Effort>())
                .Select(x => x.effort).Where(x => !string.IsNullOrEmpty(x))).Distinct().ToArray();
        }
        [Serializable] class Catalog { public Model[] models; }
        [Serializable] class Tokens
        {
            public string access_token, refresh_token, id_token, scope;
            public long expires_in;
        }
        [Serializable] class Account { public string client, sub, email; public Tokens tokens; public long until; }
        [Serializable] class Vault { public string host; public int active; public List<Account> accounts = new(); }
        [Serializable] class Metadata { public string issuer, jwks_uri, revocation_endpoint; }
        [Serializable] class Key { public string kid, alg, kty, n, e; }
        [Serializable] class Keys { public Key[] keys; }
        [Serializable] class Identity { public string iss, aud, nonce, sub, email; public long exp; }

        // Windows user-scoped DPAPI. Keep the encrypted vault outside replay exports and preferences.
        [StructLayout(LayoutKind.Sequential)] struct Blob { public int size; public IntPtr bytes; }
        [DllImport("crypt32.dll")] static extern bool CryptProtectData(ref Blob input, IntPtr description,
            IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("crypt32.dll")] static extern bool CryptUnprotectData(ref Blob input, IntPtr description,
            IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr data);
        internal static byte[] Protect(byte[] bytes, bool encrypt)
        {
            var handle = GCHandle.Alloc(bytes, GCHandleType.Pinned);
            var input = new Blob { size = bytes.Length, bytes = handle.AddrOfPinnedObject() };
            Blob output = default;
            try
            {
                var z = IntPtr.Zero;
                if (!(encrypt ? CryptProtectData(ref input,z,z,z,z,1,out output) : CryptUnprotectData(ref input,z,z,z,z,1,out output)))
                    throw new IOException("Cannot access the Windows account vault.");
                var result = new byte[output.size];
                Marshal.Copy(output.bytes, result, 0, output.size);
                return result;
            }
            finally { handle.Free(); if (output.bytes != IntPtr.Zero) LocalFree(output.bytes); }
        }
        static string FileName => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "OpenZ-VK", "chatgpt.bin");
        // Serialize rotating refresh tokens across game instances as well as within a process.
        static FileStream LockVault()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FileName));
            try { return File.Open(FileName + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) { throw new IOException("ChatGPT is busy in another game instance. Try again."); }
        }

        static void Save(Vault vault)
        {
            string path = FileName, temp = path + "." + Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                File.WriteAllBytes(temp, Protect(Encoding.UTF8.GetBytes(JsonUtility.ToJson(vault)), true));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        static Vault Load()
        {
            if (File.Exists(FileName))
                return JsonUtility.FromJson<Vault>(Encoding.UTF8.GetString(Protect(File.ReadAllBytes(FileName), false)));
            var vault = new Vault { host = "urn:uuid:" + Guid.NewGuid() };
            Save(vault);
            return vault;
        }
        static string Encode(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
        static byte[] Decode(string s) => Convert.FromBase64String(s.Replace('-','+').Replace('_','/').PadRight((s.Length+3)/4*4,'='));
        static string RandomValue()
        {
            using var rng = RandomNumberGenerator.Create();
            var b = new byte[32];
            rng.GetBytes(b);
            return Encode(b);
        }
        static async Task<T> Get<T>(string url, CancellationToken ct, string access = null)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, url);
            if (access != null) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", access);
            using var res = await Http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) throw new IOException($"ChatGPT HTTP {(int)res.StatusCode}. Refresh or reconnect.");
            return JsonUtility.FromJson<T>(await res.Content.ReadAsStringAsync());
        }
        static async Task<Metadata> Discover(CancellationToken ct)
        {
            var meta = await Get<Metadata>(Issuer + "/.well-known/openid-configuration", ct);
            if (meta.issuer != Issuer || !meta.jwks_uri.StartsWith(Issuer + "/", StringComparison.Ordinal))
                throw new IOException("Invalid OpenAI discovery document.");
            return meta;
        }
        static async Task<Identity> Verify(string jwt, string client, string nonce, CancellationToken ct)
        {
            var parts = jwt.Split('.');
            var header = JsonUtility.FromJson<Key>(Encoding.UTF8.GetString(Decode(parts[0])));
            if (parts.Length != 3 || header.alg != "RS256" || string.IsNullOrEmpty(header.kid)) throw new InvalidDataException();
            var keys = await Get<Keys>((await Discover(ct)).jwks_uri, ct);
            var key = keys.keys.Single(k => k.kid == header.kid && k.kty == "RSA");
            using var rsa = RSA.Create();
            rsa.ImportParameters(new RSAParameters { Modulus = Decode(key.n), Exponent = Decode(key.e) });
            if (!rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0]+"."+parts[1]), Decode(parts[2]),
                HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) throw new InvalidDataException();
            var id = JsonUtility.FromJson<Identity>(Encoding.UTF8.GetString(Decode(parts[1])));
            if (id.iss != Issuer || id.aud != client || id.exp <= Now || id.nonce != nonce || string.IsNullOrEmpty(id.sub))
                throw new IOException("ChatGPT identity check failed.");
            return id;
        }
        static async Task Exchange(Account account, Dictionary<string,string> form, string nonce, CancellationToken ct)
        {
            form["resource"] = Resource;
            form["client_id"] = account.client;
            using var body = new FormUrlEncodedContent(form);
            using var res = await Http.PostAsync(Issuer + "/api/accounts/oauth/token", body, ct);
            if (!res.IsSuccessStatusCode) throw new IOException("ChatGPT authorization expired or declined. Reconnect.");
            var t = JsonUtility.FromJson<Tokens>(await res.Content.ReadAsStringAsync());
            if (nonce != null)
            {
                var id = await Verify(t.id_token, account.client, nonce, ct);
                if (!string.IsNullOrEmpty(account.sub) && account.sub != id.sub) throw new IOException("Wrong ChatGPT account.");
                account.sub = id.sub;
                account.email = id.email;
            }
            else
            {
                if (string.IsNullOrEmpty(t.refresh_token)) t.refresh_token = account.tokens.refresh_token;
                if (string.IsNullOrEmpty(t.scope)) t.scope = account.tokens.scope;
                t.id_token = account.tokens.id_token;
            }
            if (t.scope?.Split(' ').Contains("chatgpt.tokens.use.direct") != true || string.IsNullOrEmpty(t.access_token)
                || string.IsNullOrEmpty(t.refresh_token) || t.expires_in <= 0)
                throw new IOException("ChatGPT plan access unavailable. Check your subscription and permissions.");
            account.tokens = t;
            account.until = Now + t.expires_in;
        }

        static async Task Connect(Vault vault, Account account, Action<string> open, CancellationToken ct)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.ExclusiveAddressUse = true;
            listener.Start();
            string nonce = RandomValue(), state = RandomValue(), verifier = RandomValue(), code;
            string redirect = $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/auth/callback";
            try
            {
                using var stop = ct.Register(listener.Stop);
                using var sha = SHA256.Create();
                var args = new Dictionary<string,string> {
                    ["client_id"]=account.client ?? Dynamic, ["ext_agent_host_id"]=vault.host,
                    ["response_type"]="code", ["redirect_uri"]=redirect, ["resource"]=Resource,
                    ["scope"]="openid profile email offline_access resource.invoke chatgpt.tokens.use.direct",
                    ["state"]=state, ["nonce"]=nonce, ["code_challenge_method"]="S256",
                    ["code_challenge"]=Encode(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier))) };
                if (account.client == null) args["agent_name_hint"]="OpenZ-VK";
                else if (!string.IsNullOrEmpty(account.tokens?.id_token)) args["id_token_hint"]=account.tokens.id_token;
                using var query = new FormUrlEncodedContent(args);
                open(Issuer + "/api/accounts/authorize?" + await query.ReadAsStringAsync());
                using var socket = await listener.AcceptTcpClientAsync();
                using var close = ct.Register(socket.Close);
                using var stream = socket.GetStream();
                stream.ReadTimeout = 5000;
                var buffer = new byte[16384];
                int size = 0;
                string headers;
                do
                {
                    int n = stream.Read(buffer, size, buffer.Length-size);
                    if (n == 0) throw new InvalidDataException();
                    size += n;
                    headers = Encoding.ASCII.GetString(buffer,0,size);
                } while (!headers.Contains("\r\n\r\n"));
                var line = headers.Split('\r')[0].Split(' ');
                if (line[0] != "GET" || !line[1].StartsWith("/auth/callback?", StringComparison.Ordinal))
                    throw new InvalidDataException();
                var fields = line[1].Substring("/auth/callback?".Length).Split('&').Select(x => x.Split(new[]{'='},2))
                    .ToDictionary(x => x[0], x => WebUtility.UrlDecode(x[1]));
                if (!fields.TryGetValue("state",out var returned) || returned != state || fields.ContainsKey("error")
                    || !fields.TryGetValue("code",out code) || string.IsNullOrEmpty(code))
                    throw new IOException("ChatGPT sign-in cancelled or invalid.");
                fields.TryGetValue("client_id", out string client);
                if (client != null && account.client != null && client != account.client) throw new InvalidDataException();
                account.client ??= client;
                if (string.IsNullOrEmpty(account.client) || account.client == Dynamic) throw new InvalidDataException();
                var page = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\nReturn to OpenZ-VK to check your connection.");
                stream.Write(page,0,page.Length);
            }
            finally { listener.Stop(); }
            await Exchange(account, new Dictionary<string,string> { ["grant_type"]="authorization_code",
                ["code"]=code, ["code_verifier"]=verifier, ["redirect_uri"]=redirect }, nonce, ct);
        }

        static async Task<string> Access(Vault vault, Account a, CancellationToken ct)
        {
            if (a?.tokens == null || string.IsNullOrEmpty(a.tokens.refresh_token)) throw new IOException("Connect your ChatGPT account first.");
            if (a.until <= Now + 120)
            {
                await Exchange(a, new Dictionary<string,string> { ["grant_type"]="refresh_token",
                    ["refresh_token"]=a.tokens.refresh_token }, null, ct);
                Save(vault);
            }
            return a.tokens.access_token;
        }
        internal static async Task<string> Access(string client, CancellationToken ct)
        {
            await Gate.WaitAsync(ct);
            try
            {
                using var vaultLock = LockVault();
                var v = Load();
                var a = v.accounts.ElementAtOrDefault(v.active);
                if (a?.client != client) throw new IOException("Account changed. Refresh ChatGPT settings.");
                return await Access(v,a,ct);
            }
            finally { Gate.Release(); }
        }
        internal enum ActionType { Refresh, Connect, Add, Next, Logout }
        internal class State
        {
            internal string Name, Client, Status;
            internal bool Connected, Multiple;
            internal Model[] Models = Array.Empty<Model>();
        }
        internal static async Task<State> Update(ActionType action, Action<string> open, CancellationToken ct)
        {
            await Gate.WaitAsync(ct);
            var state = new State();
            try
            {
                using var vaultLock = LockVault();
                var v = Load();
                if (action == ActionType.Next && v.accounts.Count > 1)
                {
                    v.active = (v.active + 1) % v.accounts.Count;
                    Save(v);
                }
                var a = v.accounts.ElementAtOrDefault(v.active);
                void Describe()
                {
                    state.Name = a?.email ?? a?.sub ?? "Not connected";
                    state.Client = a?.client;
                    state.Multiple = v.accounts.Count > 1;
                    state.Connected = !string.IsNullOrEmpty(a?.tokens?.refresh_token);
                }
                Describe();
                if (action == ActionType.Connect || action == ActionType.Add)
                {
                    bool add = a == null || action == ActionType.Add;
                    if (add) a = new Account();
                    await Connect(v,a,open,ct);
                    if (add) { v.active = v.accounts.Count; v.accounts.Add(a); }
                    Save(v);
                    Describe();
                }
                if (!state.Connected) { state.Status = "Connect in your browser to use your ChatGPT plan."; return state; }
                if (action == ActionType.Logout)
                {
                    string refresh = a.tokens.refresh_token;
                    a.tokens = null;
                    Save(v);
                    Describe();
                    state.Status = "Signed out locally. Confirm disconnection in ChatGPT settings.";
                    try
                    {
                        var url = (await Discover(ct)).revocation_endpoint;
                        if (!url.StartsWith(Issuer + "/", StringComparison.Ordinal)) return state;
                        for (int i=0; i<2; i++)
                        {
                            using var form = new FormUrlEncodedContent(new Dictionary<string,string> {
                                ["token"]=refresh, ["token_type_hint"]="refresh_token", ["client_id"]=a.client });
                            HttpResponseMessage response;
                            try { response = await Http.PostAsync(url,form,ct); }
                            catch (HttpRequestException) when (i == 0) { await Task.Delay(750,ct); continue; }
                            using var res = response;
                            if (res.StatusCode == HttpStatusCode.OK) { state.Status = "Signed out."; break; }
                            if ((int)res.StatusCode < 500) break;
                            await Task.Delay(750,ct);
                        }
                    }
                    catch (Exception) { /* Local credentials already removed. */ }
                    return state;
                }
                var catalog = await Get<Catalog>(Resource + "/models",ct,await Access(v,a,ct));
                state.Models = catalog.models.Where(m => m.visibility == "list" && !string.IsNullOrEmpty(m.slug)).ToArray();
                state.Status = state.Models.Length == 0 ? "No models available for this plan." : "Ready. Usage counts against your ChatGPT plan.";
            }
            catch (Exception e) { state.Status = ct.IsCancellationRequested ? "Cancelled or timed out." :
                e.GetType() == typeof(IOException) ? e.Message : "Connection failed. Refresh or reconnect to ChatGPT."; }
            finally { Gate.Release(); }
            return state;
        }
    }
}
