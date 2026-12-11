using System;
using System.Reflection;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Vesper.Combat
{
    public interface IGloveBackend
    {
        bool Available { get; }

        bool Connected { get; }

        string Status { get; }

        void Tick(bool wanted);

        void Play(bool left, int[] motors, int milliseconds);

        void StopAll();

        void Shutdown();
    }

    public sealed class BhapticsBackend : IGloveBackend
    {
        public const string TypeName = "tact_csharp2.BhapticsSDK2Wrapper";
        public const int LeftPosition = 8;
        public const int RightPosition = 9;

        private const int VestPosition = 0;
        private const float PollSeconds = 2f;

        private readonly string appId;
        private readonly string apiKey;
        private readonly string defaultConfig;
        private readonly Action close;
        private readonly Func<bool> isPlayerRunning;
        private readonly Func<string, string, string, bool> registryAndInit;
        private readonly Func<bool> wsIsConnected;
        private readonly Func<int, bool> isDeviceConnected;
        private readonly Func<int, int, int, int[], int, int> playDot;
        private readonly Func<bool> stopAll;
        private readonly Action shutdown;

        private float nextPoll;
        private int polling;
        private volatile bool started;
        private volatile bool broken;
        private volatile bool closed;
        private volatile bool left;
        private volatile bool right;
        private volatile bool vest;
        private volatile bool playerConnected;
        private int connectionPolls;
        private bool vestFailureLogged;
        public bool VestConnected => !broken && vest;
        public bool CanSendVest => !broken && playerConnected && (vest || string.IsNullOrEmpty(apiKey));
        private volatile string status = "SDK не найден";

        public BhapticsBackend(string appId, string apiKey, string typeName = TypeName)
        {
            this.appId = string.IsNullOrWhiteSpace(appId) ? Environment.GetEnvironmentVariable("VESPER_BHAPTICS_APP_ID") : appId;
            this.apiKey = string.IsNullOrWhiteSpace(apiKey) ? Environment.GetEnvironmentVariable("VESPER_BHAPTICS_API_KEY") : apiKey;
            if (string.IsNullOrWhiteSpace(this.appId))
                this.appId = "VESPER";
            defaultConfig = ReadDefaultConfig();
            var type = FindType(typeName);
            if (type == null)
                return;
            isPlayerRunning = Bind<Func<bool>>(type, "isPlayerRunning");
            registryAndInit = Bind<Func<string, string, string, bool>>(type, "registryAndInit");
            wsIsConnected = Bind<Func<bool>>(type, "wsIsConnected");
            isDeviceConnected = Bind<Func<int, bool>>(type, "isbHapticsConnected");
            playDot = Bind<Func<int, int, int, int[], int, int>>(type, "playDot");
            stopAll = Bind<Func<bool>>(type, "stopAll");
            shutdown = Bind<Action>(type, "bHapticsShutdown");
            close = Bind<Action>(type, "wsClose");
            Available = isPlayerRunning != null && registryAndInit != null && wsIsConnected != null && isDeviceConnected != null && playDot != null;
            status = Available ? "ожидание bHaptics Player" : "SDK другой версии";
        }

        public bool Available { get; }

        public bool Connected => !broken && (left || right);

        public string Status => status;

        private static string ReadDefaultConfig()
        {
            var directory = Path.GetDirectoryName(Application.dataPath);
            var config = Path.Combine(directory, "bHapticsDefaultConfig.json");
            try
            {
                return File.Exists(config) ? File.ReadAllText(config) : string.Empty;
            }
            catch (IOException)
            {
                Debug.LogWarning("[Vest] Не удалось прочитать локальный bHapticsDefaultConfig.json.");
                return string.Empty;
            }
        }

        public static Type FindType(string typeName)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType(typeName, false);
                if (type != null)
                    return type;
            }

            return null;
        }

        private static T Bind<T>(Type type, string name) where T : Delegate
        {
            var method = type.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
            if (method == null)
                return null;
            try
            {
                return (T)Delegate.CreateDelegate(typeof(T), method);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }

        public void Tick(bool wanted)
        {
            if (!Available || broken || !wanted || Time.unscaledTime < nextPoll)
                return;
            nextPoll = Time.unscaledTime + PollSeconds;
            if (Interlocked.Exchange(ref polling, 1) == 1)
                return;
            Task.Run(Poll);
        }

        private void Poll()
        {
            try
            {
                if (closed)
                    return;
                if (!isPlayerRunning())
                {
                    if (started)
                        close?.Invoke();
                    started = false;
                    playerConnected = false;
                    connectionPolls = 0;
                    left = false;
                    right = false;
                    vest = false;
                    status = "bHaptics Player не запущен";
                    return;
                }

                if (!started)
                {
                    close?.Invoke();
                    var accepted = registryAndInit(apiKey ?? string.Empty, appId, defaultConfig);
                    started = true;
                    status = accepted ? "подключение к bHaptics Player" : "SDK ожидает ответа bHaptics Player";
                }

                playerConnected = wsIsConnected();
                if (!playerConnected)
                {
                    if (++connectionPolls >= 5)
                    {
                        close?.Invoke();
                        connectionPolls = 0;
                        started = false;
                    }
                    left = false;
                    right = false;
                    vest = false;
                    status = "нет связи с bHaptics Player";
                    return;
                }

                connectionPolls = 0;
                left = isDeviceConnected(LeftPosition);
                right = isDeviceConnected(RightPosition);
                vest = isDeviceConnected(VestPosition);
                status = vest ? "TactSuit подключён" : string.IsNullOrEmpty(apiKey) ? "Player подключён, прямой вывод без ключа" : left && right ? "обе перчатки" : left ? "левая перчатка" : right ? "правая перчатка" : "перчаток нет";
            }
            catch (Exception e)
            {
                broken = true;
                playerConnected = false;
                left = false;
                right = false;
                vest = false;
                status = "SDK недоступен: " + e.GetType().Name;
            }
            finally
            {
                Interlocked.Exchange(ref polling, 0);
            }
        }

        public void Play(bool leftHand, int[] motors, int milliseconds)
        {
            if (broken || closed || !(leftHand ? left : right))
                return;
            try
            {
                playDot(-1, leftHand ? LeftPosition : RightPosition, milliseconds, motors, motors.Length);
            }
            catch (Exception e)
            {
                broken = true;
                status = "SDK недоступен: " + e.GetType().Name;
            }
        }

        public int PlayVest(bool front, int[] motors, int milliseconds)
        {
            if (!CanSendVest || closed) return -1;
            var frame = new int[32];
            var offset = front ? 0 : 16;
            Array.Copy(motors, 0, frame, offset, 4);
            Array.Copy(motors, 4, frame, offset + 12, 4);
            try
            {
                var request = playDot(-1, VestPosition, milliseconds, frame, frame.Length);
                if (request < 0 && !vestFailureLogged)
                {
                    vestFailureLogged = true;
                    Debug.LogWarning("[Vest] bHaptics Player отклонил импульс TactSuit.");
                }
                return request;
            }
            catch (Exception e)
            {
                if (!vestFailureLogged)
                    Debug.LogWarning("[Vest] " + e.GetType().Name);
                vestFailureLogged = true;
                return -1;
            }
        }

        public void StopAll()
        {
            if (!started || broken || closed || stopAll == null)
                return;
            try
            {
                stopAll();
            }
            catch (Exception)
            {
                broken = true;
            }
        }

        public void Shutdown()
        {
            if (closed)
                return;
            closed = true;
            for (var i = 0; i < 100 && Interlocked.CompareExchange(ref polling, 0, 0) == 1; i++)
                Thread.Sleep(5);
            if (!started || broken || shutdown == null)
                return;
            try
            {
                shutdown();
            }
            catch (Exception)
            {
                broken = true;
            }
        }
    }
}
