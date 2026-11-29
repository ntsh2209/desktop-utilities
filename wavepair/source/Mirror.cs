using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace WavePair
{
    internal sealed class AudioQueue
    {
        private readonly byte[] buffer;
        private readonly int frameBytes;
        private readonly int delayBytes;
        private int head;
        private int count;

        internal AudioQueue(int frameBytes, int delayFrames, int toleranceFrames)
        {
            this.frameBytes = frameBytes;
            delayBytes = delayFrames * frameBytes;
            buffer = new byte[delayBytes + toleranceFrames * frameBytes];
        }

        internal void Push(IntPtr source, int frames, bool silent)
        {
            bool wasEmpty = count == 0;
            int bytes = frames * frameBytes;
            if (bytes > buffer.Length)
            {
                if (!silent)
                    source = IntPtr.Add(source, bytes - buffer.Length);
                bytes = buffer.Length;
            }
            if (wasEmpty)
                Write(IntPtr.Zero, Math.Min(delayBytes, buffer.Length - bytes), true);

            int overflow = count + bytes - buffer.Length;
            if (overflow > 0)
                Consume(overflow);

            Write(source, bytes, silent);
        }

        private void Write(IntPtr source, int bytes, bool silent)
        {
            int tail = (head + count) % buffer.Length;
            int first = Math.Min(bytes, buffer.Length - tail);
            if (silent)
            {
                Array.Clear(buffer, tail, first);
                Array.Clear(buffer, 0, bytes - first);
            }
            else if (first > 0)
            {
                Marshal.Copy(source, buffer, tail, first);
                if (bytes > first)
                    Marshal.Copy(IntPtr.Add(source, first), buffer, 0, bytes - first);
            }
            count += bytes;
        }

        internal bool Read(IntPtr destination, int frames, byte[] silence)
        {
            if (count == 0)
                return false;
            int requested = frames * frameBytes;
            int bytes = Math.Min(count, requested);
            int first = Math.Min(bytes, buffer.Length - head);
            Marshal.Copy(buffer, head, destination, first);
            if (bytes > first)
                Marshal.Copy(buffer, 0, IntPtr.Add(destination, first), bytes - first);
            if (requested > bytes)
                Marshal.Copy(silence, 0, IntPtr.Add(destination, bytes), requested - bytes);
            Consume(bytes);
            return true;
        }

        private void Consume(int bytes)
        {
            head = (head + bytes) % buffer.Length;
            count -= bytes;
        }
    }

    internal static class Mirror
    {
        internal static void Run(string sourceId, string mirrorId, int delayMs,
            CancellationToken cancellation, Action ready, Action<int> signal, bool followDefault)
        {
            IDeviceEnumerator enumerator = null;
            IAudioClient input = null;
            IAudioClient output = null;
            ICaptureClient capture = null;
            IRenderClient render = null;
            IntPtr format = IntPtr.Zero;
            IntPtr scheduler = IntPtr.Zero;
            bool timerChanged = false;
            bool inputStarted = false;
            bool outputStarted = false;
            string stage = "Checking Windows audio outputs";
            try
            {
                enumerator = WindowsAudio.OpenEnumerator();
                if (sourceId == mirrorId)
                    throw new InvalidOperationException("Choose two different audio outputs.");
                if (followDefault && WindowsAudio.GetDefaultOutputId(enumerator) != sourceId)
                    throw new InvalidOperationException("Set your primary speaker as the Windows sound output, then try again.");

                stage = "Opening the primary speaker for audio capture";
                input = WindowsAudio.OpenClient(enumerator, sourceId);
                input.GetMixFormat(out format);
                int sampleRate = Marshal.ReadInt32(format, 4);
                int frameBytes = Marshal.ReadInt16(format, 12);
                // Use a byte FIFO with zero-valued silence. Shared-mode engine mixes are normally float.
                if (sampleRate < 8000 || frameBytes < 1)
                    throw new InvalidOperationException("The primary speaker reported an invalid audio format.");
                input.Initialize(0, WindowsAudio.Loopback, 600000, 0, format, IntPtr.Zero);
                capture = WindowsAudio.GetService<ICaptureClient>(input);

                stage = "Opening the second speaker for playback";
                output = WindowsAudio.OpenClient(enumerator, mirrorId);
                output.Initialize(0, WindowsAudio.ConvertPcm, 450000, 0, format, IntPtr.Zero);
                render = WindowsAudio.GetService<IRenderClient>(output);
                uint capacity;
                long devicePeriod, minimumPeriod;
                output.GetBufferSize(out capacity);
                output.GetDevicePeriod(out devicePeriod, out minimumPeriod);
                int paddingTargetMs = Math.Max(25, (int)(devicePeriod / 10000) * 2 + 5);
                uint target = Math.Min(capacity, (uint)(sampleRate * (long)paddingTargetMs / 1000));
                int delayFrames = (int)(sampleRate * (long)delayMs / 1000);
                var queue = new AudioQueue(frameBytes, delayFrames, sampleRate / 12);
                var silence = new byte[checked((int)target * frameBytes)];

                stage = "Starting mirrored playback";
                uint taskIndex;
                scheduler = WindowsAudio.AvSetMmThreadCharacteristics("Audio", out taskIndex);
                timerChanged = WindowsAudio.timeBeginPeriod(1) == 0;
                IntPtr data;
                render.GetBuffer(target, out data);
                render.ReleaseBuffer(target, WindowsAudio.Silent);
                input.Start();
                inputStarted = true;
                output.Start();
                outputStarted = true;
                ready();

                stage = "Mirroring audio";
                var clock = Stopwatch.StartNew();
                long nextCheck = 1000;
                long lastSignal = -1;
                bool reportedSignal = false;
                while (!cancellation.IsCancellationRequested)
                {
                    uint frames;
                    capture.GetNextPacketSize(out frames);
                    while (frames > 0 && !cancellation.IsCancellationRequested)
                    {
                        uint flags;
                        ulong position, timestamp;
                        capture.GetBuffer(out data, out frames, out flags, out position, out timestamp);
                        if (frames == 0)
                            break;
                        bool silent = (flags & WindowsAudio.Silent) != 0;
                        try { queue.Push(data, (int)frames, silent); }
                        finally { capture.ReleaseBuffer(frames); }
                        if (!silent)
                            lastSignal = clock.ElapsedMilliseconds;
                        capture.GetNextPacketSize(out frames);
                    }

                    uint padding;
                    output.GetCurrentPadding(out padding);
                    if (padding < target)
                    {
                        uint requested = target - padding;
                        render.GetBuffer(requested, out data);
                        uint flags = WindowsAudio.Silent;
                        try
                        {
                            if (queue.Read(data, (int)requested, silence))
                                flags = 0;
                        }
                        finally { render.ReleaseBuffer(requested, flags); }
                    }

                    long now = clock.ElapsedMilliseconds;
                    bool hasSignal = lastSignal >= 0 && now - lastSignal < 500;
                    if (reportedSignal != hasSignal)
                    {
                        reportedSignal = hasSignal;
                        signal(hasSignal ? 1 : 0);
                    }
                    if (followDefault && now >= nextCheck)
                    {
                        if (WindowsAudio.GetDefaultOutputId(enumerator) != sourceId)
                            throw new InvalidOperationException("The Windows output changed. Select your primary speaker in Sound settings and start again.");
                        nextCheck = now + 1000;
                    }
                    cancellation.WaitHandle.WaitOne(5);
                }
            }
            catch (COMException error)
            {
                string hint = error.ErrorCode == unchecked((int)0x88890004)
                    ? "An audio device disconnected. Reconnect both speakers and refresh the list."
                    : "Check that both speakers can play individually in Windows Sound settings.";
                throw new InvalidOperationException(stage + " failed (0x" + error.ErrorCode.ToString("X8") + "). " + hint, error);
            }
            finally
            {
                if (outputStarted) Stop(output);
                if (inputStarted) Stop(input);
                if (timerChanged) WindowsAudio.timeEndPeriod(1);
                if (scheduler != IntPtr.Zero) WindowsAudio.AvRevertMmThreadCharacteristics(scheduler);
                if (format != IntPtr.Zero) Marshal.FreeCoTaskMem(format);
                WindowsAudio.Release(render);
                WindowsAudio.Release(capture);
                WindowsAudio.Release(output);
                WindowsAudio.Release(input);
                WindowsAudio.Release(enumerator);
            }
        }

        private static void Stop(IAudioClient client)
        {
            try { client.Stop(); }
            catch (COMException) { }
        }
    }
}
