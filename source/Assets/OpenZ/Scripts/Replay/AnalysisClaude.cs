using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace OpenZ.Replay
{
    // The user's native Claude Code installation owns sign-in and all credentials.
    internal static class AnalysisClaude
    {
        [Serializable] sealed class Status { public bool loggedIn; public string authMethod; }
        [Serializable] sealed class Result { public bool is_error; public string result, subtype; }

        static string Executable()
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (string path in new[] {
                Path.Combine(home, ".local", "bin", "claude.exe"),
                Path.Combine(local, "Microsoft", "WinGet", "Links", "claude.exe") })
                if (Path.IsPathRooted(path) && File.Exists(path)) return path;
            throw new IOException("Install the native Claude Code CLI for Windows, then check the session again.");
        }

        static async Task<string> Run(string executable, string arguments, string prompt, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            bool login = arguments == "auth login";
            var start = new ProcessStartInfo(executable, arguments)
            {
                WorkingDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                UseShellExecute = false, CreateNoWindow = !login,
                RedirectStandardInput = !login, RedirectStandardOutput = !login, RedirectStandardError = !login
            };
            if (!login) start.StandardOutputEncoding = Encoding.UTF8;
            start.EnvironmentVariables["CLAUDE_CODE_SAFE_MODE"] = "1";
            using var process = new Process { StartInfo = start };
            try { process.Start(); }
            catch (System.ComponentModel.Win32Exception) { throw new IOException("Could not start Claude Code. Check its installation."); }
            using var stop = token.Register(() =>
            {
                try { if (!process.HasExited) process.Kill(); }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            });
            try
            {
                string output = "";
                if (!login)
                {
                    var stdout = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
                    using (var input = process.StandardInput.BaseStream)
                    {
                        if (prompt != null)
                        {
                            byte[] bytes = Encoding.UTF8.GetBytes(prompt);
                            await input.WriteAsync(bytes, 0, bytes.Length, token).ConfigureAwait(false);
                        }
                    }
                    output = await stdout.ConfigureAwait(false);
                    await stderr.ConfigureAwait(false);
                }
                process.WaitForExit();
                token.ThrowIfCancellationRequested();
                if (process.ExitCode != 0)
                    throw new IOException(prompt == null ? "Sign in with your Claude subscription in Claude Code." :
                        "Claude Code failed. Check your session, quota, model and replay size.");
                return output;
            }
            catch (IOException) when (token.IsCancellationRequested) { throw new OperationCanceledException(token); }
        }

        internal static async Task<string> Connect(bool login, CancellationToken token)
        {
            string executable = Executable();
            if (login) await Run(executable, "auth login", null, token).ConfigureAwait(false);
            // Print mode can prefer an environment credential over an interactive login.
            foreach (string variable in new[] { "ANTHROPIC_API_KEY", "ANTHROPIC_AUTH_TOKEN", "ANTHROPIC_BASE_URL",
                "CLAUDE_CODE_OAUTH_TOKEN", "CLAUDE_CODE_USE_BEDROCK", "CLAUDE_CODE_USE_VERTEX", "CLAUDE_CODE_USE_FOUNDRY" })
                if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(variable)))
                    throw new IOException("Claude subscription unavailable. Check the " + variable + " environment setting.");
            string json = await Run(executable, "auth status", null, token).ConfigureAwait(false);
            var status = JsonUtility.FromJson<Status>(json);
            if (status == null || !status.loggedIn || status.authMethod != "claude.ai")
                throw new IOException("Select a Claude subscription in Claude Code. Check for API key overrides.");
            return executable;
        }

        internal static async Task<string> Review(string model, string prompt, CancellationToken token, Action<string> progress)
        {
            if (model is not ("sonnet" or "opus" or "haiku")) throw new IOException("Choose a Claude model.");
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromMinutes(5));
            progress?.Invoke("Checking Claude session");
            string executable = await Connect(false, deadline.Token).ConfigureAwait(false);
            progress?.Invoke("Waiting for Claude");
            const string options = "-p --output-format json --no-session-persistence --max-turns 1 " +
                "--tools \"\" --strict-mcp-config --disallowedTools \"mcp__*\" --disable-slash-commands --model ";
            string json = await Run(executable, options + model, prompt, deadline.Token).ConfigureAwait(false);
            var reply = JsonUtility.FromJson<Result>(json);
            if (reply == null || reply.is_error || reply.subtype != "success" || string.IsNullOrWhiteSpace(reply.result))
                throw new IOException("Claude did not complete the review. Check your plan limits and replay size.");
            return reply.result.Trim();
        }
    }
}
