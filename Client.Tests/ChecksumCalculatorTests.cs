using System;
using System.IO;
using System.Text;
using Client.DTC.Services;
using Client.Domain.Models.ECU;
using Xunit;

namespace Client.Tests
{
    public class ChecksumCalculatorTests
    {
        private static readonly byte[] Vector = Encoding.ASCII.GetBytes("123456789");

        [Fact]
        public void Crc32_Ieee_MatchesStandardVector_ForBothEndiannesses()
        {
            var calculator = new ChecksumCalculator();
            var data = new byte[13];
            Buffer.BlockCopy(Vector, 0, data, 0, Vector.Length);
            var region = new EcuChecksumRegion
            {
                RegionId = "crc32",
                StartOffset = 0,
                Length = 9,
                ChecksumOffset = 9,
                WidthBytes = 4,
                Algorithm = ChecksumAlgorithm.Crc32,
                Endianness = EcuEndianness.BigEndian,
                InitialValue = 0xFFFFFFFFUL,
                Polynomial = 0x04C11DB7UL,
                FinalXor = 0xFFFFFFFFUL,
                ReflectInput = true,
                ReflectOutput = true,
                ExcludeChecksumField = false
            };

            Assert.Equal(new byte[] { 0xCB, 0xF4, 0x39, 0x26 }, calculator.Compute(data, region));
            region.Endianness = EcuEndianness.LittleEndian;
            Assert.Equal(new byte[] { 0x26, 0x39, 0xF4, 0xCB }, calculator.Compute(data, region));
        }

        [Fact]
        public void Crc16_CcittFalseAndModbus_MatchStandardVectors()
        {
            var calculator = new ChecksumCalculator();
            var data = new byte[11];
            Buffer.BlockCopy(Vector, 0, data, 0, Vector.Length);

            var ccitt = new EcuChecksumRegion
            {
                RegionId = "ccitt",
                StartOffset = 0,
                Length = 9,
                ChecksumOffset = 9,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Crc16,
                Endianness = EcuEndianness.BigEndian,
                InitialValue = 0xFFFFUL,
                Polynomial = 0x1021UL,
                ReflectInput = false,
                ReflectOutput = false
            };
            Assert.Equal(new byte[] { 0x29, 0xB1 }, calculator.Compute(data, ccitt));

            var modbus = new EcuChecksumRegion
            {
                RegionId = "modbus",
                StartOffset = 0,
                Length = 9,
                ChecksumOffset = 9,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Crc16,
                Endianness = EcuEndianness.BigEndian,
                InitialValue = 0xFFFFUL,
                Polynomial = 0x8005UL,
                ReflectInput = true,
                ReflectOutput = true
            };
            Assert.Equal(new byte[] { 0x4B, 0x37 }, calculator.Compute(data, modbus));
        }

        [Fact]
        public void Sum8_AppliesTransformsAndSeed()
        {
            var calculator = new ChecksumCalculator();
            var data = new byte[] { 1, 2, 3, 4, 0, 0 };
            var region = new EcuChecksumRegion
            {
                RegionId = "sum8",
                StartOffset = 0,
                Length = 4,
                ChecksumOffset = 4,
                WidthBytes = 1,
                Algorithm = ChecksumAlgorithm.Sum8,
                ExcludeChecksumField = false
            };

            Assert.Equal(new byte[] { 0x0A }, calculator.Compute(data, region));

            region.InitialValue = 1;
            Assert.Equal(new byte[] { 0x0B }, calculator.Compute(data, region));

            region.InitialValue = 0;
            region.FinalTransform = ChecksumFinalTransform.OnesComplement;
            Assert.Equal(new byte[] { 0xF5 }, calculator.Compute(data, region));

            region.FinalTransform = ChecksumFinalTransform.TwosComplement;
            Assert.Equal(new byte[] { 0xF6 }, calculator.Compute(data, region));
        }

        [Fact]
        public void Sum16_ByteAndWordMode_DifferDeterministically()
        {
            var calculator = new ChecksumCalculator();
            var data = new byte[] { 0x02, 0x01, 0x04, 0x03, 0, 0 };

            var wordRegion = new EcuChecksumRegion
            {
                RegionId = "sum16-word",
                StartOffset = 0,
                Length = 4,
                ChecksumOffset = 4,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Sum16,
                Endianness = EcuEndianness.LittleEndian,
                WordMode = ChecksumWordMode.Word,
                ExcludeChecksumField = false
            };
            Assert.Equal(new byte[] { 0x06, 0x04 }, calculator.Compute(data, wordRegion));

            var byteRegion = new EcuChecksumRegion
            {
                RegionId = "sum16-byte",
                StartOffset = 0,
                Length = 4,
                ChecksumOffset = 4,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Sum16,
                Endianness = EcuEndianness.BigEndian,
                WordMode = ChecksumWordMode.Byte,
                ExcludeChecksumField = false
            };
            Assert.Equal(new byte[] { 0x00, 0x0A }, calculator.Compute(data, byteRegion));
        }

        [Fact]
        public void Sum32_AndXor_DecodeExpectedValues()
        {
            var calculator = new ChecksumCalculator();
            var sumData = new byte[] { 0xFF, 0x02, 0, 0, 0, 0 };
            var sumRegion = new EcuChecksumRegion
            {
                RegionId = "sum32",
                StartOffset = 0,
                Length = 2,
                ChecksumOffset = 2,
                WidthBytes = 4,
                Algorithm = ChecksumAlgorithm.Sum32,
                Endianness = EcuEndianness.BigEndian,
                ExcludeChecksumField = false
            };
            Assert.Equal(new byte[] { 0x00, 0x00, 0x01, 0x01 }, calculator.Compute(sumData, sumRegion));

            var xor8Data = new byte[] { 0x0F, 0xF0, 0 };
            var xor8 = new EcuChecksumRegion
            {
                RegionId = "xor8",
                StartOffset = 0,
                Length = 2,
                ChecksumOffset = 2,
                WidthBytes = 1,
                Algorithm = ChecksumAlgorithm.Xor8,
                ExcludeChecksumField = false
            };
            Assert.Equal(new byte[] { 0xFF }, calculator.Compute(xor8Data, xor8));

            var xor16Data = new byte[] { 0x02, 0x01, 0x04, 0x03, 0, 0 };
            var xor16 = new EcuChecksumRegion
            {
                RegionId = "xor16",
                StartOffset = 0,
                Length = 4,
                ChecksumOffset = 4,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Xor16,
                Endianness = EcuEndianness.LittleEndian,
                WordMode = ChecksumWordMode.Word,
                ExcludeChecksumField = false
            };
            Assert.Equal(new byte[] { 0x06, 0x02 }, calculator.Compute(xor16Data, xor16));
        }

        [Fact]
        public void ExcludeChecksumField_SkipsItsOwnBytes()
        {
            var calculator = new ChecksumCalculator();
            var data = new byte[] { 1, 2, 3, 0xAA, 0xBB, 4 };
            var region = new EcuChecksumRegion
            {
                RegionId = "self",
                StartOffset = 0,
                Length = 6,
                ChecksumOffset = 3,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Sum16,
                Endianness = EcuEndianness.BigEndian,
                ExcludeChecksumField = true
            };

            var computed = calculator.Compute(data, region);
            Assert.Equal(new byte[] { 0x00, 0x0A }, computed);
            data[3] = computed[0];
            data[4] = computed[1];
            Assert.True(calculator.Verify(data, region).IsValid);
        }

        [Fact]
        public void VerifyAll_OrdersChainedRegions_AndValidatesNestedChecksums()
        {
            var calculator = new ChecksumCalculator();
            var data = new byte[16];
            data[0] = 1;
            data[1] = 2;
            data[2] = 3;

            var inner = new EcuChecksumRegion
            {
                RegionId = "inner",
                StartOffset = 0,
                Length = 8,
                ChecksumOffset = 8,
                WidthBytes = 1,
                Algorithm = ChecksumAlgorithm.Sum8,
                Order = 0,
                ExcludeChecksumField = true
            };
            var outer = new EcuChecksumRegion
            {
                RegionId = "outer",
                StartOffset = 0,
                Length = 12,
                ChecksumOffset = 12,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Sum16,
                Endianness = EcuEndianness.BigEndian,
                Order = 1,
                ExcludeChecksumField = true
            };

            data[8] = calculator.Compute(data, inner)[0];
            var outerBytes = calculator.Compute(data, outer);
            data[12] = outerBytes[0];
            data[13] = outerBytes[1];

            var results = calculator.VerifyAll(data, new[] { outer, inner });
            Assert.Equal(2, results.Count);
            Assert.Equal("inner", results[0].RegionId);
            Assert.Equal("outer", results[1].RegionId);
            Assert.All(results, result => Assert.True(result.IsValid));
        }

        [Fact]
        public void InvalidRegionOrData_Throws()
        {
            var calculator = new ChecksumCalculator();
            var badWidth = new EcuChecksumRegion
            {
                RegionId = "bad",
                StartOffset = 0,
                Length = 4,
                ChecksumOffset = 4,
                WidthBytes = 2,
                Algorithm = ChecksumAlgorithm.Sum8
            };
            Assert.Throws<ArgumentException>(() => calculator.Compute(new byte[8], badWidth));

            var tooShort = new EcuChecksumRegion
            {
                RegionId = "short",
                StartOffset = 0,
                Length = 4,
                ChecksumOffset = 4,
                WidthBytes = 1,
                Algorithm = ChecksumAlgorithm.Sum8,
                ExcludeChecksumField = false
            };
            Assert.Throws<InvalidDataException>(() => calculator.Compute(new byte[3], tooShort));
        }
    }
}
