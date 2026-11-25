using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Vesper.Debugging
{
    public sealed class TelemetryWriter : IDisposable
    {
        private const int Capacity = 1024;
        private const int FlushMs = 500;

        private readonly int columns;
        private readonly object gate = new object();
        private readonly AutoResetEvent wake = new AutoResetEvent(false);
        private readonly Thread thread;
        private readonly StreamWriter stream;
        private readonly char[] line = new char[2048];
        private float[] front;
        private float[] back;
        private string[] frontText;
        private string[] backText;
        private int count;
        private volatile bool stop;
        private volatile string error;

        public TelemetryWriter(string path, string header, int columns)
        {
            this.columns = columns;
            front = new float[Capacity * columns];
            back = new float[Capacity * columns];
            frontText = new string[Capacity];
            backText = new string[Capacity];
            stream = new StreamWriter(path, false, new UTF8Encoding(false), 1 << 16) { NewLine = "\n" };
            stream.WriteLine(header);
            thread = new Thread(Loop) { IsBackground = true, Name = "TelemetryWriter", Priority = ThreadPriority.BelowNormal };
            thread.Start();
        }

        public string Error => error;

        public int Dropped { get; private set; }

        public int Rows { get; private set; }

        public void Add(float[] values, string text)
        {
            lock (gate)
            {
                if (count >= Capacity)
                {
                    Dropped++;
                    return;
                }

                Array.Copy(values, 0, front, count * columns, columns);
                frontText[count] = text;
                count++;
                Rows++;
                if (count < Capacity / 2)
                    return;
            }

            wake.Set();
        }

        private void Loop()
        {
            try
            {
                while (!stop)
                {
                    wake.WaitOne(FlushMs);
                    Drain();
                    stream.Flush();
                }

                Drain();
                stream.Flush();
            }
            catch (Exception e)
            {
                error = e.Message;
            }
        }

        private void Drain()
        {
            int rows;
            float[] data;
            string[] texts;
            lock (gate)
            {
                rows = count;
                data = front;
                texts = frontText;
                front = back;
                frontText = backText;
                back = data;
                backText = texts;
                count = 0;
            }

            for (var r = 0; r < rows; r++)
            {
                var at = 0;
                for (var c = 0; c < columns; c++)
                {
                    Append(data[r * columns + c], ref at);
                    line[at++] = ';';
                }

                stream.Write(line, 0, at);
                stream.WriteLine(texts[r]);
                texts[r] = null;
            }
        }

        private void Append(float value, ref int at)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return;
            var scaled = (long)Math.Round(value * 1000.0);
            if (scaled < 0)
            {
                line[at++] = '-';
                scaled = -scaled;
            }

            var whole = scaled / 1000;
            var part = (int)(scaled % 1000);
            var start = at;
            do
            {
                line[at++] = (char)('0' + (int)(whole % 10));
                whole /= 10;
            }
            while (whole > 0);

            Array.Reverse(line, start, at - start);
            if (part == 0)
                return;
            line[at++] = '.';
            line[at++] = (char)('0' + part / 100);
            line[at++] = (char)('0' + part / 10 % 10);
            line[at++] = (char)('0' + part % 10);
        }

        public void Dispose()
        {
            stop = true;
            wake.Set();
            thread.Join(2000);
            try
            {
                stream.Dispose();
            }
            catch (Exception e)
            {
                error = e.Message;
            }
        }
    }
}
