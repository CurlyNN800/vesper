using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Vesper.Combat
{
    internal sealed class LocalVestPlayer : IDisposable
    {
        private static readonly Uri Endpoint = new Uri("ws://127.0.0.1:15881/v2/feedbacks");
        private readonly byte[] incoming = new byte[4096];
        private ClientWebSocket socket;
        private CancellationTokenSource handshake;
        private Task connecting;
        private Task<WebSocketReceiveResult> receiving;
        private Task sending;
        private float retryAt;

        public bool Connected => socket?.State == WebSocketState.Open;
        public string Status { get; private set; } = "локальный Player: ожидание";

        public void Tick(float now)
        {
            if (connecting != null)
            {
                if (!connecting.IsCompleted)
                    return;
                var ready = connecting.Status == TaskStatus.RanToCompletion && Connected;
                Observe(connecting);
                connecting = null;
                handshake?.Dispose();
                handshake = null;
                if (!ready)
                {
                    Disconnect("локальный Player недоступен");
                    retryAt = now + 3f;
                    return;
                }
                Status = "локальный канал bHaptics открыт";
            }

            if (sending?.IsCompleted == true)
            {
                var sent = sending.Status == TaskStatus.RanToCompletion;
                Observe(sending);
                sending = null;
                if (!sent)
                    Disconnect("ошибка отправки в локальный Player");
            }

            if (receiving?.IsCompleted == true)
            {
                var open = receiving.Status == TaskStatus.RanToCompletion &&
                           receiving.Result.MessageType != WebSocketMessageType.Close;
                Observe(receiving);
                receiving = null;
                if (!open)
                    Disconnect("локальный Player отключился");
            }

            if (Connected)
            {
                receiving ??= socket.ReceiveAsync(new ArraySegment<byte>(incoming), CancellationToken.None);
                return;
            }

            if (now < retryAt)
                return;
            Disconnect("подключение к локальному Player");
            retryAt = now + 3f;
            socket = new ClientWebSocket();
            handshake = new CancellationTokenSource(TimeSpan.FromSeconds(2));
            try
            {
                connecting = socket.ConnectAsync(Endpoint, handshake.Token);
            }
            catch (Exception ex) when (ex is PlatformNotSupportedException || ex is WebSocketException)
            {
                Disconnect("локальный Player: " + ex.GetType().Name);
            }
        }

        public bool Play(bool front, int[] motors, int duration)
        {
            if (!Connected || sending != null)
                return false;
            var bytes = Encoding.UTF8.GetBytes(BuildFrame(front, motors, duration));
            try
            {
                sending = socket.SendAsync(new ArraySegment<byte>(bytes), WebSocketMessageType.Text, true, CancellationToken.None);
                return true;
            }
            catch (Exception ex) when (ex is InvalidOperationException || ex is WebSocketException)
            {
                Disconnect("локальный Player: " + ex.GetType().Name);
                return false;
            }
        }

        internal static string BuildFrame(bool front, int[] motors, int duration)
        {
            var side = front ? "VestFront" : "VestBack";
            var dots = new StringBuilder();
            for (var i = 0; i < motors.Length; i++)
            {
                var intensity = Math.Min(100, motors[i]);
                if (intensity <= 0)
                    continue;
                if (dots.Length > 0)
                    dots.Append(',');
                var index = i < 4 ? i : i + 12;
                dots.Append("{\"Index\":").Append(index).Append(",\"Intensity\":").Append(intensity).Append('}');
            }

            return "{\"Register\":[],\"Submit\":[{\"Type\":\"frame\",\"Key\":\"VESPER_" + side +
                   "\",\"Frame\":{\"Position\":\"" + side + "\",\"PathPoints\":[],\"DotPoints\":[" + dots +
                   "],\"DurationMillis\":" + duration + "}}]}";
        }

        private static void Observe(Task task)
        {
            if (task != null)
                _ = task.ContinueWith(faulted => { _ = faulted.Exception; },
                    CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
        }

        private void Disconnect(string status)
        {
            socket?.Dispose();
            socket = null;
            handshake?.Dispose();
            handshake = null;
            Observe(connecting);
            Observe(receiving);
            Observe(sending);
            connecting = null;
            receiving = null;
            sending = null;
            Status = status;
        }

        public void Dispose() => Disconnect("локальный Player отключён");
    }
}
