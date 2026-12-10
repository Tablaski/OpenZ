#if OPENZ_EOS
using System;
using Epic.OnlineServices;
using Epic.OnlineServices.Connect;
using Epic.OnlineServices.Platform;

namespace OpenZ.Multiplayer
{
    internal sealed class FindPlayersEosConnection : IDisposable
    {
        internal readonly struct Configuration
        {
            internal readonly string ProductId, SandboxId, DeploymentId, ClientId, ClientSecret;

            internal Configuration(string productId, string sandboxId, string deploymentId, string clientId, string clientSecret)
            {
                ProductId = productId;
                SandboxId = sandboxId;
                DeploymentId = deploymentId;
                ClientId = clientId;
                ClientSecret = clientSecret;
            }

            internal static Configuration FromEnvironment() => new(
                Environment.GetEnvironmentVariable("OPENZ_EOS_PRODUCT_ID"),
                Environment.GetEnvironmentVariable("OPENZ_EOS_SANDBOX_ID"),
                Environment.GetEnvironmentVariable("OPENZ_EOS_DEPLOYMENT_ID"),
                Environment.GetEnvironmentVariable("OPENZ_EOS_CLIENT_ID"),
                Environment.GetEnvironmentVariable("OPENZ_EOS_CLIENT_SECRET"));

            internal bool IsComplete =>
                !string.IsNullOrWhiteSpace(ProductId) && !string.IsNullOrWhiteSpace(SandboxId) &&
                !string.IsNullOrWhiteSpace(DeploymentId) && !string.IsNullOrWhiteSpace(ClientId) &&
                !string.IsNullOrWhiteSpace(ClientSecret);
        }

        static bool initialized;
        readonly PlatformInterface platform;
        readonly ConnectInterface connect;
        ulong authExpiration;
        bool signingIn, disposed;
        string playerName;

        internal PlatformInterface Platform => platform;
        internal ProductUserId UserId { get; private set; }
        internal event Action<Result> SignInCompleted;

        internal FindPlayersEosConnection(Configuration configuration, string version)
        {
            if (!configuration.IsComplete)
                throw new ArgumentException("Find Players requires an Epic Online Services configuration.", nameof(configuration));

            if (!initialized)
            {
                var initialization = new InitializeOptions { ProductName = "OpenZ-VK", ProductVersion = version };
                var result = PlatformInterface.Initialize(ref initialization);
                if (result != Result.Success && result != Result.AlreadyConfigured)
                    throw new InvalidOperationException("Epic Online Services initialization failed (" + result + ").");
                initialized = true;
            }

            var options = new Options
            {
                ProductId = configuration.ProductId,
                SandboxId = configuration.SandboxId,
                DeploymentId = configuration.DeploymentId,
                ClientCredentials = new ClientCredentials { ClientId = configuration.ClientId, ClientSecret = configuration.ClientSecret },
                Flags = PlatformFlags.DisableOverlay,
                TickBudgetInMilliseconds = 1
            };
            platform = PlatformInterface.Create(ref options)
                ?? throw new InvalidOperationException("Epic Online Services could not open this deployment.");
            connect = platform.GetConnectInterface();
        }

        // Call on the same thread that owns the EOS platform. Tick dispatches completion callbacks.
        internal void SignIn(string displayName)
        {
            if (disposed || signingIn || UserId != null) return;
            playerName = displayName;
            signingIn = true;
            var options = new CreateDeviceIdOptions { DeviceModel = "OpenZ-VK Desktop" };
            connect.CreateDeviceId(ref options, null, (ref CreateDeviceIdCallbackInfo info) =>
            {
                if (info.ResultCode == Result.Success || info.ResultCode == Result.DuplicateNotAllowed)
                    Login();
                else
                    CompleteSignIn(info.ResultCode, null);
            });
        }

        void Login()
        {
            var options = new LoginOptions
            {
                Credentials = new Credentials { Type = ExternalCredentialType.DeviceidAccessToken },
                UserLoginInfo = new UserLoginInfo { DisplayName = playerName }
            };
            connect.Login(ref options, null, (ref LoginCallbackInfo info) =>
            {
                if (info.ResultCode != Result.InvalidUser || info.ContinuanceToken == null)
                {
                    CompleteSignIn(info.ResultCode, info.LocalUserId);
                    return;
                }

                var registration = new CreateUserOptions { ContinuanceToken = info.ContinuanceToken };
                connect.CreateUser(ref registration, null, (ref CreateUserCallbackInfo created) =>
                    CompleteSignIn(created.ResultCode, created.LocalUserId));
            });
        }

        void CompleteSignIn(Result result, ProductUserId user)
        {
            signingIn = false;
            UserId = result == Result.Success ? user : null;
            if (UserId != null && authExpiration == 0)
            {
                var options = new AddNotifyAuthExpirationOptions();
                authExpiration = connect.AddNotifyAuthExpiration(ref options, null, (ref AuthExpirationCallbackInfo info) =>
                {
                    if (disposed || signingIn || !Equals(UserId, info.LocalUserId)) return;
                    signingIn = true;
                    Login();
                });
            }
            SignInCompleted?.Invoke(result);
        }

        internal void Tick()
        {
            if (!disposed) platform.Tick();
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (authExpiration != 0) connect.RemoveNotifyAuthExpiration(authExpiration);
            platform.Release();
            UserId = null;
        }
    }
}
#endif
