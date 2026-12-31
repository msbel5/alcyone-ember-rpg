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
        /// <summary>Dots of its cloth from left to right, and from below to above.</summary>
        public const int Wide = 2048, High = 1024;
        public const int Trunk = 0, Head = 1, FirstLeg = 2, FirstArm = 6, Chest = 10; // hip and knee of each leg, shoulder and elbow of each arm
        private const int Made = 0x33465245; // changes whenever they are made in another way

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
        /// <summary>Where each hand grasps, the left and the right one, and whether that arm hangs free. One in a pocket or a wide sleeve goes with the trunk.</summary>
        public Vector3[] Hands;
        public bool[] Swings;
        /// <summary>Its colours as <see cref="BlockPicture"/> packs them, from below.</summary>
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
            Put(file, Hands);
            foreach (bool swings in Swings) file.Write(swings);
        }

        /// <returns>Null for one that was made in an older way.</returns>
        public static Sculpture Read(Stream from)
        {
            using var large = new DeflateStream(from, CompressionMode.Decompress, leaveOpen: true);
            using var file = new BinaryReader(large);
            if (file.ReadInt32() != Made) return null;
            var result = new Sculpture
            {
                Points = Take<Vector3>(file), Normals = Take<Vector3>(file), Flat = Take<Vector2>(file), Bones = Take<Vector4>(file), Shares = Take<Vector4>(file),
                Faces = Take<int>(file), Joints = Take<Vector3>(file), Soles = Take<Vector3>(file), Cloth = Take<byte>(file), Strides = file.ReadBoolean(),
                Hands = Take<Vector3>(file), Swings = new[] { file.ReadBoolean(), file.ReadBoolean() },
            };
            int n = result.Points.Length;
            if (n == 0 || n != result.Normals.Length || n != result.Flat.Length ||
                n != result.Bones.Length || n != result.Shares.Length ||
                result.Joints.Length != Chest + 1 || result.Soles.Length != 2 || result.Hands.Length != 2 ||
                result.Cloth.Length != BlockPicture.Length(Wide, High) || result.Faces.Length % 3 != 0 ||
                System.Array.Exists(result.Faces, i => i < 0 || i >= n))
                throw new InvalidDataException("Inconsistent figure cache.");
            return result;
        }

        private static void Put<T>(BinaryWriter file, T[] row) where T : struct
        {
            file.Write(row.Length);
            file.Write(MemoryMarshal.AsBytes(row.AsSpan()).ToArray());
        }

        private static T[] Take<T>(BinaryReader file) where T : struct
        {
            int count = file.ReadInt32();
            int stride = Marshal.SizeOf<T>();
            if (count < 0 || count > 32 * 1024 * 1024 / stride) throw new InvalidDataException("Invalid figure data length.");
            int bytes = count * stride;
            var read = file.ReadBytes(bytes);
            if (read.Length != bytes) throw new EndOfStreamException();
            return MemoryMarshal.Cast<byte, T>(read).ToArray();
        }
    }
}
