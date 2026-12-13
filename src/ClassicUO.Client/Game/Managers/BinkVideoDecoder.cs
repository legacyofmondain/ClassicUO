// SPDX-License-Identifier: BSD-2-Clause

using System;
using System.IO;
using System.Runtime.InteropServices;

namespace ClassicUO.Game.Managers
{
    public struct BinkVideoFrame
    {
        public byte[] Y, U, V;
        public uint Pitch, Width, Height;
    }

    /// <summary>
    ///     P/Invoke wrapper for libbinkdec (StrataSource fork, LGPL 2.1): decodes
    ///     the original game .bik intro files (video as Y/U/V planes, audio as
    ///     interleaved s16 PCM). The native library (binkdec.dll) is built once
    ///     from the repository sources and shipped next to the client executable;
    ///     when it is missing, callers skip intros gracefully.
    /// </summary>
    internal sealed class BinkVideoDecoder : IDisposable
    {
        private const string LIB = "binkdec";

        // keep the delegates alive for the lifetime of the decoder
        private static readonly BinkReadDelegate _readDelegate = ReadCallback;
        private static readonly BinkSeekDelegate _seekDelegate = SeekCallback;
        private static readonly BinkCheckDelegate _checkDelegate = CheckCallback;

        private static BinkVideoDecoder _activeInstance;

        private FileStream _file;
        private byte[] _readScratch = new byte[64 * 1024];
        private IntPtr _decoder;
        private bool _disposed;

        public uint Width { get; private set; }
        public uint Height { get; private set; }
        public uint FrameCount { get; private set; }

        /// <summary>Jumps ahead without decoding: used to trim lead-in.</summary>
        public void SkipFrames(uint frames)
        {
            if (_disposed || _decoder == IntPtr.Zero)
            {
                return;
            }

            bdec_goto_frame(_decoder, Math.Min(frames, Math.Max(0, FrameCount - 1)));
        }
        public float FrameRate { get; private set; }

        /// <summary>Index of the frame that was decoded last (or 0 before decoding).</summary>
        public uint FrameNumber
        {
            get
            {
                if (_disposed || _decoder == IntPtr.Zero)
                {
                    return 0;
                }

                uint next = bdec_get_current_frame_num(_decoder);

                return next > 0 ? next - 1 : 0;
            }
        }

        public uint AudioTrackCount { get; private set; }
        public uint AudioSampleRate { get; private set; }
        public uint AudioChannels { get; private set; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BinkPlane
        {
            public uint Width;
            public uint Height;
            public uint Pitch;
            public IntPtr Data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BinkAudioInfo
        {
            public uint SampleRate;
            public uint ChannelCount;
            public uint IdealBufferSize;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BinkAudioData
        {
            public uint ChannelCount;
            public uint DataSize;
            public IntPtr Data;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct BinkFileIO
        {
            public IntPtr CheckFn;
            public IntPtr SeekFn;
            public IntPtr ReadFn;
        }

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate bool BinkCheckDelegate(IntPtr userData);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate void BinkSeekDelegate(int offset, byte seekDir, IntPtr userData);

        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        private delegate uint BinkReadDelegate(IntPtr dest, uint destSize, IntPtr userData);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern IntPtr bdec_decoder_new();

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern void bdec_decoder_free(IntPtr decoder);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        [return: MarshalAs(UnmanagedType.I1)]
        private static extern bool bdec_open_file(IntPtr decoder, ref BinkFileIO io, IntPtr userData);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern void bdec_get_info(IntPtr decoder, out uint width, out uint height, [MarshalAs(UnmanagedType.I1)] out bool transparent);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint bdec_get_frame_count(IntPtr decoder);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint bdec_get_current_frame_num(IntPtr decoder);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern float bdec_get_frame_rate(IntPtr decoder);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern void bdec_goto_frame(IntPtr decoder, uint frame);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern void bdec_get_next_frame(IntPtr decoder, [In, Out] BinkPlane[] planes);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern uint bdec_get_audio_track_count(IntPtr decoder);

        // returns bdec_audio_info_t BY VALUE on win-x64: the marshaller places
        // the hidden return buffer as the first argument automatically only
        // when the struct is the declared return type
        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern BinkAudioInfo bdec_get_audio_track_info(IntPtr decoder, uint track);

        [DllImport(LIB, CallingConvention = CallingConvention.Cdecl)]
        private static extern BinkAudioData bdec_get_audio_data(IntPtr decoder, uint track);

        /// <summary>
        ///     Opens a .bik file. Returns false when the native library is missing
        ///     or the file could not be opened (invalid / not a Bink stream).
        /// </summary>
        public bool Open(string path)
        {
            try
            {
                _file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            }
            catch (Exception)
            {
                return false;
            }

            _decoder = bdec_decoder_new();

            if (_decoder == IntPtr.Zero)
            {
                _file?.Dispose();
                _file = null;
                return false;
            }

            // the io callbacks are static: point them at this instance while open
            _activeInstance = this;

            BinkFileIO io = new BinkFileIO
            {
                CheckFn = Marshal.GetFunctionPointerForDelegate(_checkDelegate),
                SeekFn = Marshal.GetFunctionPointerForDelegate(_seekDelegate),
                ReadFn = Marshal.GetFunctionPointerForDelegate(_readDelegate)
            };

            if (!bdec_open_file(_decoder, ref io, IntPtr.Zero))
            {
                Dispose();
                return false;
            }

            bdec_get_info(_decoder, out uint width, out uint height, out _);

            if (width == 0 || height == 0)
            {
                Dispose();
                return false;
            }

            Width = width;
            Height = height;
            FrameCount = bdec_get_frame_count(_decoder);
            FrameRate = bdec_get_frame_rate(_decoder);
            AudioTrackCount = bdec_get_audio_track_count(_decoder);

            if (AudioTrackCount > 0)
            {
                BinkAudioInfo info = bdec_get_audio_track_info(_decoder, 0);
                AudioSampleRate = info.SampleRate;
                AudioChannels = info.ChannelCount;
            }

            return FrameCount > 0 && Width > 0 && Height > 0;
        }

        /// <summary>
        ///     Decodes and returns the next video frame: Y, U, V (+A) planes.
        ///     Audio for the same frame is available through
        ///     <see cref="GetAudioData" /> right after this call.
        /// </summary>
        public bool GetNextFrame(out BinkVideoFrame frame)
        {
            frame = default;

            if (_disposed || _decoder == IntPtr.Zero)
            {
                return false;
            }

            // one past the end would read out of the frame table
            if (bdec_get_current_frame_num(_decoder) >= FrameCount)
            {
                return false;
            }

            BinkPlane[] planes = new BinkPlane[4];

            // decodes the current frame and advances the internal counter
            bdec_get_next_frame(_decoder, planes);

            frame = new BinkVideoFrame
            {
                Y = CopyPlane(planes[0]),
                U = CopyPlane(planes[1]),
                V = CopyPlane(planes[2]),
                Pitch = planes[0].Pitch,
                Width = planes[0].Width,
                Height = planes[0].Height
            };

            return frame.Y != null;
        }

        /// <summary>
        ///     Audio for the frame that was just decoded: interleaved s16 PCM.
        ///     Returns null when the file has no audio / no audio for this frame.
        /// </summary>
        public byte[] GetAudioData()
        {
            if (_disposed || _decoder == IntPtr.Zero || AudioTrackCount == 0)
            {
                return null;
            }

            BinkAudioData data = bdec_get_audio_data(_decoder, 0);

            if (data.DataSize == 0 || data.Data == IntPtr.Zero)
            {
                return null;
            }

            byte[] pcm = new byte[data.DataSize];
            Marshal.Copy(data.Data, pcm, 0, (int) data.DataSize);

            return pcm;
        }

        private static byte[] CopyPlane(BinkPlane plane)
        {
            if (plane.Data == IntPtr.Zero || plane.Width == 0 || plane.Height == 0)
            {
                return null;
            }

            byte[] data = new byte[plane.Pitch * plane.Height];

            unsafe
            {
                byte* src = (byte*) plane.Data;
                long toCopy = Math.Min((long) plane.Width, (long) plane.Pitch);

                for (uint row = 0; row < plane.Height; row++)
                {
                    System.Runtime.CompilerServices.Unsafe.CopyBlock(
                        ref data[row * plane.Pitch],
                        ref src[row * plane.Pitch],
                        (uint) toCopy
                    );
                }
            }

            return data;
        }

        private static bool CheckCallback(IntPtr userData)
        {
            // eof / error check: false = no error
            return false;
        }

        private static void SeekCallback(int offset, byte seekDir, IntPtr userData)
        {
            // 0 = from start, 1 = current, 2 = end (BinkCommon::SeekDirection)
            SeekOrigin origin = seekDir switch
            {
                0 => SeekOrigin.Begin,
                2 => SeekOrigin.End,
                _ => SeekOrigin.Current
            };

            _activeInstance?._file?.Seek(offset, origin);
        }

        private static uint ReadCallback(IntPtr dest, uint destSize, IntPtr userData)
        {
            BinkVideoDecoder instance = _activeInstance;

            if (instance?._file == null || dest == IntPtr.Zero)
            {
                return 0;
            }

            int toRead = (int) Math.Min(destSize, instance._readScratch.Length);

            if (instance._readScratch.Length < toRead)
            {
                instance._readScratch = new byte[toRead];
            }

            int read = 0;

            while (read < toRead)
            {
                int n = instance._file.Read(instance._readScratch, read, toRead - read);

                if (n <= 0)
                {
                    break;
                }

                read += n;
            }

            if (read > 0)
            {
                Marshal.Copy(instance._readScratch, 0, dest, read);
            }

            return (uint) read;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            if (_decoder != IntPtr.Zero)
            {
                bdec_decoder_free(_decoder);
                _decoder = IntPtr.Zero;
            }

            _file?.Dispose();
            _file = null;

            if (_activeInstance == this)
            {
                _activeInstance = null;
            }
        }
    }
}
