using System;
using System.IO;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;

namespace EmberCrpg.Simulation.Forge
{
    /// <summary>
    /// A figure in the round that was made out of its picture. It is one high and stands on the ground at nought, with X to its
    /// right, Y up and Z to the front, and it has the bones to walk with.
    /// </summary>
    public sealed class Sculpture
    {
        /// <summary>Dots along each side of its cloth.</summary>
        public const int Size = 1024;
        public const int Trunk = 0, Head = 1, FirstLeg = 2; // each leg has two: hip and knee
        private const int Made = 0x31465245; // another one whenever they are made in another way, so that the old ones are made anew

        public Vector3[] Points, Normals;
        /// <summary>Where each corner lies on the cloth, from nought to one and from below.</summary>
        public Vector2[] Flat;
        /// <summary>Which bones carry a corner, as numbers, and what share each of them has.</summary>
        public Vector4[] Bones, Shares;
        public int[] Faces;
        /// <summary>Where each bone turns, and the soles of the left and the right foot.</summary>
        public Vector3[] Joints, Soles;
        /// <summary>Whether its legs can be seen. Under a robe only the hem sways.</summary>
        public bool Strides;
        /// <summary>Red, green and blue, row by row from below.</summary>
        public byte[] Cloth;

        public void Write(Stream into)
        {
            using var small = new DeflateStream(into, CompressionLevel.Fastest, leaveOpen: true);
            using var file = new BinaryWriter(small);
            file.Write(Made);
            Put(file, Points);
            Put(file, Normals);
            Put(file, Flat);
            Put(file, Bones);
            Put(file, Shares);
            Put(file, Faces);
            Put(file, Joints);
            Put(file, Soles);
            Put(file, Cloth);
            file.Write(Strides);
        }

        /// <returns>Null for one that was made in an older way.</returns>
        public static Sculpture Read(Stream from)
        {
            using var large = new DeflateStream(from, CompressionMode.Decompress, leaveOpen: true);
            using var file = new BinaryReader(large);
            if (file.ReadInt32() != Made) return null;
            return new Sculpture
            {
                Points = Take<Vector3>(file), Normals = Take<Vector3>(file), Flat = Take<Vector2>(file), Bones = Take<Vector4>(file), Shares = Take<Vector4>(file),
                Faces = Take<int>(file), Joints = Take<Vector3>(file), Soles = Take<Vector3>(file), Cloth = Take<byte>(file), Strides = file.ReadBoolean(),
            };
        }

        private static void Put<T>(BinaryWriter file, T[] row) where T : struct
        {
            file.Write(row.Length);
            file.Write(MemoryMarshal.AsBytes(row.AsSpan()).ToArray());
        }

        private static T[] Take<T>(BinaryReader file) where T : struct
        {
            int count = file.ReadInt32(), bytes = count * Marshal.SizeOf<T>();
            var read = file.ReadBytes(bytes);
            if (read.Length != bytes) throw new EndOfStreamException();
            return MemoryMarshal.Cast<byte, T>(read).ToArray();
        }
    }
}
