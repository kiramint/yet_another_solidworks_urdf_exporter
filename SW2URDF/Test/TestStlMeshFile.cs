using MathNet.Numerics.LinearAlgebra;
using MathNet.Numerics.LinearAlgebra.Double;
using SW2URDF.URDFExport;
using System;
using System.IO;
using System.Threading;
using Xunit;

namespace SW2URDF.Test
{
    public class TestStlMeshFile
    {
        [Fact]
        public void TestFinalizeClearsHeaderAndKeepsTriangles()
        {
            string path = WriteStl(OneTriangle());
            try
            {
                string failure;
                Assert.True(StlMeshFile.TryFinalize(path, null, out failure));
                Assert.Null(failure);
                byte[] result = File.ReadAllBytes(path);
                for (int i = 0; i < StlMeshFile.HeaderLength; i++)
                {
                    Assert.Equal(0, result[i]);
                }
                Assert.Equal(1u, BitConverter.ToUInt32(result, StlMeshFile.HeaderLength));
                Assert.Equal(1f, ReadSingle(result, StlMeshFile.HeaderLength + 4 + 12));
                Assert.Equal(0f, ReadSingle(result, StlMeshFile.HeaderLength + 4 + 16));
                Assert.Equal(0f, ReadSingle(result, StlMeshFile.HeaderLength + 4 + 20));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TestFinalizeRejectsHeaderOnlyFile()
        {
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, new byte[80]);
                string failure;
                Assert.False(StlMeshFile.TryFinalize(path, null, out failure));
                Assert.False(string.IsNullOrEmpty(failure));
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TestFinalizeRejectsTruncatedTriangles()
        {
            byte[] data = new byte[StlMeshFile.HeaderLength + 4 + 10];
            WriteUint(data, StlMeshFile.HeaderLength, 1);
            string path = Path.GetTempFileName();
            try
            {
                File.WriteAllBytes(path, data);
                string failure;
                Assert.False(StlMeshFile.TryFinalize(path, null, out failure));
                Assert.Contains("triangles", failure);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TestFinalizeWaitsForExclusiveAccess()
        {
            string path = WriteStl(OneTriangle());
            try
            {
                bool finished = false;
                string failure = null;
                Thread worker = new Thread(() =>
                {
                    finished = StlMeshFile.TryFinalize(path, null, out failure);
                });
                FileStream locker = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
                worker.Start();
                Thread.Sleep(250);
                locker.Dispose();
                Assert.True(worker.Join(TimeSpan.FromSeconds(5)));
                Assert.True(finished);
                Assert.Null(failure);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TestFinalizeTransformsVerticesIntoLinkFrame()
        {
            string path = WriteStl(OneTriangle());
            try
            {
                Matrix<double> linkFromAssembly = DenseMatrix.CreateIdentity(4);
                linkFromAssembly[0, 0] = 0;
                linkFromAssembly[0, 1] = -1;
                linkFromAssembly[1, 0] = 1;
                linkFromAssembly[1, 1] = 0;
                linkFromAssembly[0, 3] = 1;
                linkFromAssembly[1, 3] = 2;
                linkFromAssembly[2, 3] = 3;

                string failure;
                Assert.True(StlMeshFile.TryFinalize(path, linkFromAssembly, out failure));
                byte[] result = File.ReadAllBytes(path);
                int vertex = StlMeshFile.HeaderLength + 4 + 12;
                // (1, 0, 0) rotated 90 degrees about Z and translated by (1, 2, 3) is (1, 3, 3).
                Assert.Equal(1f, ReadSingle(result, vertex));
                Assert.Equal(3f, ReadSingle(result, vertex + 4));
                Assert.Equal(3f, ReadSingle(result, vertex + 8));
                // Normal (0, 0, 1) is unchanged by a Z rotation.
                Assert.Equal(0f, ReadSingle(result, StlMeshFile.HeaderLength + 4));
                Assert.Equal(0f, ReadSingle(result, StlMeshFile.HeaderLength + 8));
                Assert.Equal(1f, ReadSingle(result, StlMeshFile.HeaderLength + 12));
            }
            finally
            {
                File.Delete(path);
            }
        }

        private static string WriteStl(byte[] data)
        {
            string path = Path.GetTempFileName();
            File.WriteAllBytes(path, data);
            return path;
        }

        private static byte[] OneTriangle()
        {
            byte[] data = new byte[StlMeshFile.HeaderLength + 4 + StlMeshFile.TriangleStride];
            for (int i = 0; i < 5; i++)
            {
                data[i] = (byte)"solid"[i];
            }
            WriteUint(data, StlMeshFile.HeaderLength, 1);
            int triangle = StlMeshFile.HeaderLength + 4;
            WriteSingle(data, triangle + 8, 1f);
            WriteSingle(data, triangle + 12, 1f);
            WriteSingle(data, triangle + 28, 1f);
            WriteSingle(data, triangle + 44, 1f);
            return data;
        }

        private static void WriteUint(byte[] data, int offset, uint value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, data, offset, 4);
        }

        private static void WriteSingle(byte[] data, int offset, float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, data, offset, 4);
        }

        private static float ReadSingle(byte[] data, int offset)
        {
            return BitConverter.ToSingle(data, offset);
        }
    }
}
