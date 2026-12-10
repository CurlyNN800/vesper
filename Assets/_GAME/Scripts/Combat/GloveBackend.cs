using System;
using System.Reflection;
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

        private const float PollSeconds = 5f;

        private readonly string appId;
        private readonly string apiKey;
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
        public bool VestConnected => !broken && vest;
        private volatile string status = "SDK не найден";

        public BhapticsBackend(string appId, string apiKey, string typeName = TypeName)
        {
            this.appId = appId;
            this.apiKey = apiKey;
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
            Available = isPlayerRunning != null && registryAndInit != null && wsIsConnected != null && isDeviceConnected != null && playDot != null;
            status = Available ? "ожидание bHaptics Player" : "SDK другой версии";
        }

        public bool Available { get; }

        public bool Connected => !broken && (left || right);

        public string Status => status;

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
                    left = false;
                    right = false;
                    vest = false;
                    status = "bHaptics Player не запущен";
                    return;
                }

                if (!started)
                {
                    started = registryAndInit(apiKey ?? "", appId ?? "", "{}");
                    status = "подключение к bHaptics Player";
                    return;
                }

                if (!wsIsConnected())
                {
                    left = false;
                    right = false;
                    vest = false;
                    status = "нет связи с bHaptics Player";
                    return;
                }

                left = isDeviceConnected(LeftPosition);
                right = isDeviceConnected(RightPosition);
                vest = isDeviceConnected(3);
                status = left && right ? "обе перчатки" : left ? "левая перчатка" : right ? "правая перчатка" : "перчаток нет";
            }
            catch (Exception e)
            {
                broken = true;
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

        public void PlayVest(bool front, int[] motors, int milliseconds)
        {
            if (!VestConnected || closed) return;
            try { playDot(-1, front ? 1 : 2, milliseconds, motors, motors.Length); }
            catch (Exception e) { Debug.LogWarning("[Vest] " + e.GetType().Name); }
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
