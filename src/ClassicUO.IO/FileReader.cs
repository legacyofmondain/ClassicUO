using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ClassicUO.IO
{
    public abstract class FileReader : IDisposable
    {
        private long _position;
        private readonly FileStream _stream;

        protected FileReader(FileStream stream)
        {
            _stream = stream;
        }

        public string FilePath => _stream.Name;
        public long Length => _stream.Length;
        public long Position => _position;

        /// <summary>
        ///     Synchronization object: file readers are shared between the render thread
        ///     and background tasks (world map / minimap rendering), so every seek+read
        ///     sequence must happen under this lock. Prefer the <see cref="ReadAt{T}(long)" />
        ///     helpers, which acquire it for you.
        /// </summary>
        public object SyncRoot { get; } = new object();

        public abstract BinaryReader Reader { get; }

        public virtual void Dispose()
        {
            Reader?.Dispose();
            _stream?.Dispose();
        }

        public void Seek(long index, SeekOrigin origin) => _position = Reader.BaseStream.Seek(index, origin);
        public sbyte ReadInt8() { _position += sizeof(sbyte); return Reader.ReadSByte(); }
        public byte ReadUInt8() { _position += sizeof(byte); return Reader.ReadByte(); }
        public short ReadInt16() { _position += sizeof(short); return Reader.ReadInt16(); }
        public ushort ReadUInt16() { _position += sizeof(ushort); return Reader.ReadUInt16(); }
        public int ReadInt32() { _position += sizeof(int); return Reader.ReadInt32(); }
        public uint ReadUInt32() { _position += sizeof(uint); return Reader.ReadUInt32(); }
        public long ReadInt64() { _position += sizeof(long); return Reader.ReadInt64(); }
        public ulong ReadUInt64() { _position += sizeof(ulong); return Reader.ReadUInt64(); }
        public int Read(Span<byte> buffer) { _position += buffer.Length; return Reader.Read(buffer); }
        public unsafe T Read<T>() where T : unmanaged
        {
            Unsafe.SkipInit<T>(out var v);
            var p = new Span<byte>(&v, sizeof(T));
            Read(p);
            return v;
        }

        /// <summary>
        ///     Seek to a fixed address and read one unmanaged struct as a single
        ///     lock-protected sequence. This is the only safe way to read from these
        ///     readers concurrently (render thread vs background tasks): wrap the
        ///     whole seek+read in <see cref="SyncRoot" />.
        /// </summary>
        public T ReadAt<T>(long address) where T : unmanaged
        {
            lock (SyncRoot)
            {
                Seek(address, SeekOrigin.Begin);

                return Read<T>();
            }
        }

        /// <summary>
        ///     Seek to a fixed address and bulk-read a span of unmanaged structs as a
        ///     single lock-protected sequence. Decode the data OUTSIDE the returned
        ///     span: the lock only protects the file access, not the caller's work.
        /// </summary>
        public void ReadAt<T>(long address, Span<T> destination) where T : unmanaged
        {
            lock (SyncRoot)
            {
                Seek(address, SeekOrigin.Begin);

                Read(MemoryMarshal.AsBytes(destination));
            }
        }
    }
}
