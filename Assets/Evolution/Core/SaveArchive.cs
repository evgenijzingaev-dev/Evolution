using System;
using System.IO;
namespace Evolution.Core
{
    // One description of the data serves both directions, so reading can never drift from writing.
    internal sealed class SaveArchive
    {
        readonly BinaryWriter writer;
        readonly BinaryReader reader;
        // The format of the file being read. New fields must check it: old worlds stay readable.
        public int Version { get; }
        public bool Loading => reader != null;
        public SaveArchive(BinaryWriter writer, int version) { this.writer = writer; Version = version; }
        public SaveArchive(BinaryReader reader, int version) { this.reader = reader; Version = version; }
        public void Value(ref float v) { if (Loading) v = reader.ReadSingle(); else writer.Write(v); }
        public void Value(ref double v) { if (Loading) v = reader.ReadDouble(); else writer.Write(v); }
        public void Value(ref int v) { if (Loading) v = reader.ReadInt32(); else writer.Write(v); }
        public void Value(ref uint v) { if (Loading) v = reader.ReadUInt32(); else writer.Write(v); }
        public void Value(ref long v) { if (Loading) v = reader.ReadInt64(); else writer.Write(v); }
        public void Value(ref bool v) { if (Loading) v = reader.ReadBoolean(); else writer.Write(v); }
        public float Value(float v) { Value(ref v); return v; }
        public double Value(double v) { Value(ref v); return v; }
        public int Value(int v) { Value(ref v); return v; }
        public long Value(long v) { Value(ref v); return v; }
        public int Length(int v, int limit)
        {
            Value(ref v);
            if (v < 0 || v > limit) throw new InvalidDataException("Invalid length in a saved world");
            return v;
        }
        public void Values(float[] array) { for (int i = 0; i < array.Length; i++) Value(ref array[i]); }
        public void Values(int[] array, int count) { for (int i = 0; i < count; i++) Value(ref array[i]); }
    }
}
