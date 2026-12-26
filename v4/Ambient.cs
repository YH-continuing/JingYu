using System;
using System.Runtime.InteropServices;
using System.Threading;

// Local ambient noise, 44.1 kHz 16-bit stereo. No recordings or external assets.
internal sealed class Ambient : IDisposable
{
    const int Rate = 44100, Frames = 1323, Buffers = 3;
    readonly object gate = new object();
    Thread worker;
    bool disposed;
    int track, volume;
    string lastError;

    public string LastError { get { lock (gate) return lastError; } }
    // Raised on the audio thread. UI clients should dispatch asynchronously.
    public event Action<string> Failed;

    // 0 off, 1 light rain, 2 surf, 3 brown noise.
    public void Play(int track, int volume)
    {
        if (track < 0 || track > 3) throw new ArgumentOutOfRangeException("track");
        volume = Math.Max(0, Math.Min(100, volume));
        lock (gate)
        {
            if (disposed) return;
            this.track = track;
            this.volume = volume;
            lastError = null;
            if (worker != null || track == 0 || volume == 0) return;
            worker = new Thread(Run) { IsBackground = true, Name = "JingYu.Ambient" };
            worker.Start();
        }
    }

    void Run()
    {
        try
        {
            do
            {
                StreamAudio();
                lock (gate)
                {
                    // A new request may have arrived while old buffers were draining.
                    if (disposed || track == 0 || volume == 0)
                    {
                        worker = null;
                        return;
                    }
                }
            } while (true);
        }
        catch (Exception)
        {
            const string message = "环境音播放失败，请检查默认音频设备后重试。";
            Action<string> report;
            lock (gate)
            {
                worker = null;
                track = 0;
                if (disposed) return;
                lastError = message;
                report = Failed;
            }
            if (report != null)
            {
                try { report(message); }
                catch { /* A closing window may no longer accept UI updates. */ }
            }
        }
    }

    public void Dispose()
    {
        Thread current;
        lock (gate)
        {
            disposed = true;
            track = 0;
            current = worker;
        }
        if (current != null && current != Thread.CurrentThread) current.Join(350);
    }

    [StructLayout(LayoutKind.Sequential, Pack = 2)]
    struct Format
    {
        public ushort tag, channels;
        public uint rate, bytes;
        public ushort align, bits, extra;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Header
    {
        public IntPtr data;
        public uint length, recorded;
        public IntPtr user;
        public uint flags, loops;
        public IntPtr next, reserved;
    }

    [DllImport("winmm.dll")]
    static extern int waveOutOpen(out IntPtr device, uint id, ref Format fmt, IntPtr signal, IntPtr state, uint flags);
    [DllImport("winmm.dll")]
    static extern int waveOutPrepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")]
    static extern int waveOutWrite(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")]
    static extern int waveOutReset(IntPtr device);
    [DllImport("winmm.dll")]
    static extern int waveOutUnprepareHeader(IntPtr device, IntPtr header, int size);
    [DllImport("winmm.dll")]
    static extern int waveOutClose(IntPtr device);

    static void Check(int code)
    {
        if (code != 0) throw new InvalidOperationException("waveOut error " + code);
    }

    void StreamAudio()
    {
        const uint CallbackEvent = 0x50000;
        const int InQueue = 0x10;
        var format = new Format { tag = 1, channels = 2, rate = Rate, bytes = Rate * 4, align = 4, bits = 16 };
        int size = Marshal.SizeOf(typeof(Header)), flags = (int)Marshal.OffsetOf(typeof(Header), "flags");
        var headers = new IntPtr[Buffers];
        var pcm = new short[Frames * 2];
        var synth = new Synth();
        int prepared = 0;
        using (var ready = new AutoResetEvent(false))
        {
            IntPtr device;
            Check(waveOutOpen(out device, uint.MaxValue, ref format, ready.SafeWaitHandle.DangerousGetHandle(),
                              IntPtr.Zero, CallbackEvent));
            try
            {
                for (int i = 0; i < Buffers; i++)
                {
                    IntPtr block = headers[i] = Marshal.AllocHGlobal(size + Frames * 4);
                    var header = new Header { data = block + size, length = Frames * 4 };
                    Marshal.StructureToPtr(header, block, false);
                    Check(waveOutPrepareHeader(device, block, size));
                    prepared++;
                }
                int index = 0;
                bool draining = false;
                while (true)
                {
                    IntPtr block = headers[index];
                    if ((Marshal.ReadInt32(block, flags) & InQueue) != 0)
                    {
                        if (!ready.WaitOne(3000) && (Marshal.ReadInt32(block, flags) & InQueue) != 0)
                            throw new TimeoutException();
                        continue;
                    }
                    if (draining)
                    {
                        bool done = true;
                        foreach (IntPtr header in headers)
                        {
                            if ((Marshal.ReadInt32(header, flags) & InQueue) != 0)
                            {
                                done = false;
                                break;
                            }
                        }
                        if (done) return;
                    }
                    else
                    {
                        int mode, level;
                        lock (gate) { mode = track; level = volume; }
                        synth.Fill(pcm, mode, level);
                        Marshal.Copy(pcm, 0, block + size, pcm.Length);
                        Check(waveOutWrite(device, block, size));
                        draining = synth.Silent;
                    }
                    index = (index + 1) % Buffers;
                }
            }
            finally
            {
                waveOutReset(device);
                for (int i = 0; i < Buffers; i++)
                {
                    IntPtr h = headers[i];
                    if (h == IntPtr.Zero) continue;
                    int result = i < prepared ? waveOutUnprepareHeader(device, h, size) : 0;
                    for (int retry = 0; result == 33 && retry < 5; retry++)
                    {
                        ready.WaitOne(15);
                        result = waveOutUnprepareHeader(device, h, size);
                    }
                    // Never free a block still in use by a driver.
                    if (result != 33) Marshal.FreeHGlobal(h);
                }
                waveOutClose(device);
            }
        }
    }

    // Synth is independent of the output device and can be tested entirely offline.
    internal sealed class Synth
    {
        sealed class Channel
        {
            double rumble, dc, soft, mist, mid, bass, drops, tick, tickSmooth, wash, foam, spray, smooth;
            public double Process(Random rng, double white, double rain, double ocean, double brown, double swell)
            {
                double output = 0;
                if (brown > 0)
                {
                    // Leaky integration with a subsonic rolloff and a gentle high cut.
                    rumble += 0.0045 * (white - rumble);
                    dc += 0.0024 * (rumble - dc);
                    soft += 0.24 * (rumble - dc - soft);
                    output += brown * soft * 6.5;
                }
                if (rain > 0)
                {
                    // A constant soft bed and short, randomly spaced bursts of filtered noise.
                    mist += 0.46 * (white - mist);
                    mid += 0.099 * (mist - mid);
                    bass += 0.014 * (mid - bass);
                    if (rng.NextDouble() < 0.00092) tick += 0.18 + 0.9 * rng.NextDouble();
                    tick *= 0.9977;
                    tickSmooth += 0.022 * (tick - tickSmooth);
                    drops += 0.29 * (white - drops);
                    output += rain * (0.22 * (mist - bass) + 0.55 * (mid - bass)
                                       + 0.70 * tickSmooth * (drops - mid));
                }
                if (ocean > 0)
                {
                    wash += 0.019 * (white - wash);
                    foam += 0.10 * (white - foam);
                    spray += 0.37 * (white - spray);
                    output += ocean * ((1.08 + 0.77 * swell) * wash + (0.13 + 0.5 * swell) * (foam - wash)
                                        + (0.04 + 0.27 * swell * swell) * (spray - foam));
                }
                // A final low pass softens the upper hiss on small laptop speakers.
                smooth += 0.60 * (output - smooth);
                return smooth;
            }
        }

        readonly Random rng = new Random();
        readonly Channel left = new Channel(), right = new Channel();
        readonly double[] gains = new double[3], increments = new double[3];
        int previous = -1, level, ramp, duration, sample;
        double crest, rise, baseLevel, nextLevel;

        // Vary period, peak, and break time from wave to wave.
        double Wave()
        {
            if (sample >= duration)
            {
                sample = 0;
                duration = (int)(Rate * (5.7 + 4.3 * rng.NextDouble()));
                crest = 0.62 + 0.38 * rng.NextDouble();
                rise = 0.18 + 0.20 * rng.NextDouble();
                baseLevel = nextLevel;
                nextLevel = 0.03 + 0.13 * rng.NextDouble();
            }
            double phase = sample++ / (double)duration;
            double x = phase < rise ? phase / rise : (1 - phase) / (1 - rise);
            double floor = phase < rise ? baseLevel : nextLevel;
            return floor + (crest - floor) * (x * x * (3 - 2 * x));
        }

        public bool Silent { get { return ramp == 0 && (previous == 0 || level == 0); } }
        static short Encode(double x)
        {
            double y = x / (1 + 0.25 * x * x);
            return (short)(32760.0 * y);
        }
        public void Fill(short[] pcm, int track, int volume)
        {
            if (track != previous || volume != level)
            {
                ramp = (track != previous && previous > 0 && track > 0 ? Rate / 3 : Rate / 10);
                previous = track;
                level = volume;
                for (int j = 0; j < 3; j++)
                    increments[j] = ((track == j + 1 ? volume * 0.01 : 0.0) - gains[j]) / ramp;
            }
            for (int i = 0; i < pcm.Length; i += 2)
            {
                if (ramp > 0)
                {
                    ramp--;
                    for (int j = 0; j < 3; j++)
                        gains[j] = ramp > 0 ? gains[j] + increments[j] : (track == j + 1 ? level * 0.01 : 0.0);
                }
                if (Silent)
                {
                    Array.Clear(pcm, i, pcm.Length - i);
                    break;
                }
                double common = 1.2 * rng.NextDouble() - 0.6;
                double w1 = common + 1.6 * rng.NextDouble() - 0.8;
                double w2 = common + 1.6 * rng.NextDouble() - 0.8;
                double wave = gains[1] > 0 ? Wave() : 0;
                pcm[i] = Encode(left.Process(rng, w1, gains[0], gains[1], gains[2], wave));
                pcm[i + 1] = Encode(right.Process(rng, w2, gains[0], gains[1], gains[2], wave));
            }
        }
    }
}
