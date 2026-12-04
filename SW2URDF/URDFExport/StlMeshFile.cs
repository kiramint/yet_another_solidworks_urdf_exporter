/*
Copyright (c) 2015 Stephen Brawner

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in
all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT.  IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN
THE SOFTWARE.
*/

using MathNet.Numerics.LinearAlgebra;
using System;
using System.IO;
using System.Threading;

namespace SW2URDF.URDFExport
{
    // Binary STL: 80-byte header, uint32 triangle count, then 50 bytes per triangle.
    public static class StlMeshFile
    {
        public const int HeaderLength = 80;
        public const int CountLength = 4;
        public const int TriangleStride = 50;
        private const int RetryCount = 50;
        private const int RetryDelayMilliseconds = 100;

        // Opens the file exclusively, checks that the triangle records are complete,
        // optionally maps vertices from the assembly frame into the link frame, then clears the SolidWorks header.
        public static bool TryFinalize(string filename, Matrix<double> linkFromAssembly, out string failure)
        {
            failure = null;
            for (int attempt = 0; attempt < RetryCount; attempt++)
            {
                try
                {
                    using (FileStream stream = new FileStream(
                        filename, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                    {
                        uint triangleCount;
                        if (!TryReadCompleteMesh(stream, out triangleCount, out failure))
                        {
                            return false;
                        }

                        byte[] data = new byte[stream.Length];
                        stream.Position = 0;
                        ReadExactly(stream, data, data.Length);
                        if (linkFromAssembly != null)
                        {
                            TransformTriangles(data, triangleCount, linkFromAssembly);
                        }
                        Array.Clear(data, 0, HeaderLength);
                        stream.Position = 0;
                        stream.Write(data, 0, data.Length);
                        return true;
                    }
                }
                catch (IOException)
                {
                    Thread.Sleep(RetryDelayMilliseconds);
                }
                catch (UnauthorizedAccessException)
                {
                    Thread.Sleep(RetryDelayMilliseconds);
                }
            }

            failure = "The STL file stayed locked.";
            return false;
        }

        private static bool TryReadCompleteMesh(FileStream stream, out uint triangleCount, out string failure)
        {
            triangleCount = 0;
            if (stream.Length < HeaderLength + CountLength)
            {
                failure = "The STL is shorter than a binary header.";
                return false;
            }

            stream.Position = HeaderLength;
            byte[] countBytes = new byte[CountLength];
            ReadExactly(stream, countBytes, CountLength);
            triangleCount = BitConverter.ToUInt32(countBytes, 0);
            long expectedLength = HeaderLength + CountLength + (long)TriangleStride * triangleCount;
            if (triangleCount == 0 || stream.Length != expectedLength)
            {
                failure = "The STL has " + triangleCount +
                    " triangles and length " + stream.Length +
                    "; a complete file of that count is " + expectedLength + " bytes.";
                return false;
            }

            failure = null;
            return true;
        }

        private static void ReadExactly(Stream stream, byte[] buffer, int count)
        {
            int offset = 0;
            while (offset < count)
            {
                int read = stream.Read(buffer, offset, count - offset);
                if (read == 0)
                {
                    throw new EndOfStreamException("The STL ended before the expected bytes were read.");
                }
                offset += read;
            }
        }

        // linkFromAssembly maps an assembly-frame column vector into the link frame.
        private static void TransformTriangles(byte[] data, uint triangleCount, Matrix<double> linkFromAssembly)
        {
            for (uint i = 0; i < triangleCount; i++)
            {
                int offset = HeaderLength + CountLength + (int)(i * TriangleStride);
                TransformVector(data, offset, linkFromAssembly, true);
                Normalize(data, offset);
                TransformVector(data, offset + 12, linkFromAssembly, false);
                TransformVector(data, offset + 24, linkFromAssembly, false);
                TransformVector(data, offset + 36, linkFromAssembly, false);
            }
        }

        private static void TransformVector(byte[] data, int offset, Matrix<double> transform, bool rotationOnly)
        {
            double x = BitConverter.ToSingle(data, offset);
            double y = BitConverter.ToSingle(data, offset + 4);
            double z = BitConverter.ToSingle(data, offset + 8);
            double transformedX = transform[0, 0] * x + transform[0, 1] * y + transform[0, 2] * z;
            double transformedY = transform[1, 0] * x + transform[1, 1] * y + transform[1, 2] * z;
            double transformedZ = transform[2, 0] * x + transform[2, 1] * y + transform[2, 2] * z;
            if (!rotationOnly)
            {
                transformedX += transform[0, 3];
                transformedY += transform[1, 3];
                transformedZ += transform[2, 3];
            }
            WriteSingle(data, offset, (float)transformedX);
            WriteSingle(data, offset + 4, (float)transformedY);
            WriteSingle(data, offset + 8, (float)transformedZ);
        }

        private static void Normalize(byte[] data, int offset)
        {
            double x = BitConverter.ToSingle(data, offset);
            double y = BitConverter.ToSingle(data, offset + 4);
            double z = BitConverter.ToSingle(data, offset + 8);
            double length = Math.Sqrt(x * x + y * y + z * z);
            if (length == 0)
            {
                return;
            }
            WriteSingle(data, offset, (float)(x / length));
            WriteSingle(data, offset + 4, (float)(y / length));
            WriteSingle(data, offset + 8, (float)(z / length));
        }

        private static void WriteSingle(byte[] data, int offset, float value)
        {
            byte[] bytes = BitConverter.GetBytes(value);
            Buffer.BlockCopy(bytes, 0, data, offset, 4);
        }
    }
}
