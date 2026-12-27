using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Client.DTC.Services;
using Client.Domain.Models;
using Client.Domain.Models.ECU;
using Xunit;
using static Client.Tests.VendorProfileTestData;

namespace Client.Tests
{
    public class VendorProfileParsingTests
    {
        [Fact]
        public void DtcDecoder_DecodesIso15031_LittleAndBigEndian()
        {
            var decoder = new DtcBinaryDecoder();
            string code;

            Assert.True(decoder.TryDecode(new byte[] { 0x00, 0x03 }, 0, 2, DtcEncoding.UInt16Iso15031, EcuEndianness.LittleEndian, out code));
            Assert.Equal("P0300", code);

            Assert.True(decoder.TryDecode(new byte[] { 0x03, 0x00 }, 0, 2, DtcEncoding.UInt16Iso15031, EcuEndianness.BigEndian, out code));
            Assert.Equal("P0300", code);

            Assert.True(decoder.TryDecode(new byte[] { 0x40, 0x35 }, 0, 2, DtcEncoding.UInt16Iso15031, EcuEndianness.BigEndian, out code));
            Assert.Equal("C0035", code);

            Assert.True(decoder.TryDecode(new byte[] { 0x00, 0xC1 }, 0, 2, DtcEncoding.UInt16Iso15031, EcuEndianness.LittleEndian, out code));
            Assert.Equal("U0100", code);

            Assert.True(decoder.TryDecode(new byte[] { 0x01, 0x80 }, 0, 2, DtcEncoding.UInt16Iso15031, EcuEndianness.LittleEndian, out code));
            Assert.Equal("B0001", code);
        }

        [Fact]
        public void DtcDecoder_DecodesRawHexAndAscii()
        {
            var decoder = new DtcBinaryDecoder();
            string code;

            Assert.True(decoder.TryDecode(new byte[] { 0x12, 0x34 }, 0, 2, DtcEncoding.UInt16RawHex, EcuEndianness.LittleEndian, out code));
            Assert.Equal("3412", code);
            Assert.True(decoder.TryDecode(new byte[] { 0x12, 0x34 }, 0, 2, DtcEncoding.UInt16RawHex, EcuEndianness.BigEndian, out code));
            Assert.Equal("1234", code);

            Assert.True(decoder.TryDecode(Encoding.ASCII.GetBytes("P0300"), 0, 5, DtcEncoding.Ascii5Char, EcuEndianness.LittleEndian, out code));
            Assert.Equal("P0300", code);

            Assert.False(decoder.TryDecode(Encoding.ASCII.GetBytes("X1234"), 0, 5, DtcEncoding.Ascii5Char, EcuEndianness.LittleEndian, out code));
            Assert.False(decoder.TryDecode(Encoding.ASCII.GetBytes("P030"), 0, 4, DtcEncoding.Ascii5Char, EcuEndianness.LittleEndian, out code));
            Assert.False(decoder.TryDecode(new byte[] { 0x00, 0x03 }, 0, 1, DtcEncoding.UInt16Iso15031, EcuEndianness.LittleEndian, out code));
        }

        [Fact]
        public async Task Matcher_MatchesExactSizeAndMaskedSignature()
        {
            var data = new byte[64];
            data[10] = 0xAB;
            data[11] = 0x99;
            var profile = new EcuVendorProfile
            {
                ProfileId = "masked-profile",
                Vendor = "Example Motors",
                Family = "Masked",
                ExpectedSizeBytes = 64,
                SignatureRules = new List<EcuSignatureRule>
                {
                    new EcuSignatureRule
                    {
                        Pattern = new byte[] { 0xAB, 0xCD },
                        Mask = new byte[] { 0xFF, 0x00 },
                        ScanStart = 0,
                        ScanLength = 32
                    }
                }
            };
            var provider = new InMemoryVendorProfileProvider(new[] { profile });

            using (var stream = new MemoryStream(data))
            {
                var match = await new VendorProfileMatcher().MatchAsync(stream, provider);

                Assert.NotNull(match);
                Assert.Equal("masked-profile", match.Profile.ProfileId);
                Assert.Equal(EcuMatchConfidence.SizeAndSignature, match.Confidence);
                Assert.Equal(0L, stream.Position);
            }
        }

        [Fact]
        public async Task Matcher_RequiresExpectedSize_AndPrefersSignatureOnlyFallback()
        {
            var data = CreateSyntheticBinary(128);
            var wrongSize = CreateProfile();
            wrongSize.ProfileId = "wrong-size";
            wrongSize.ExpectedSizeBytes = 64;
            var signatureOnly = CreateProfile();
            signatureOnly.ProfileId = "signature-only";
            signatureOnly.ExpectedSizeBytes = null;
            var provider = new InMemoryVendorProfileProvider(new[] { wrongSize, signatureOnly });

            using (var stream = new MemoryStream(data))
            {
                var match = await new VendorProfileMatcher().MatchAsync(stream, provider);

                Assert.NotNull(match);
                Assert.Equal("signature-only", match.Profile.ProfileId);
                Assert.Equal(EcuMatchConfidence.SignatureOnly, match.Confidence);
            }
        }

        [Fact]
        public async Task Matcher_ReturnsNull_WhenNothingMatches()
        {
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile() });

            using (var stream = new MemoryStream(new byte[128]))
            {
                var match = await new VendorProfileMatcher().MatchAsync(stream, provider);
                Assert.Null(match);
            }

            using (var stream = new MemoryStream(new byte[16]))
            {
                var match = await new VendorProfileMatcher()
                    .MatchAsync(stream, new InMemoryVendorProfileProvider());
                Assert.Null(match);
            }
        }

        [Fact]
        public async Task Matcher_ExplicitProfileId_OverridesSignatureScan()
        {
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile() });

            using (var stream = new MemoryStream(new byte[16]))
            {
                var match = await new VendorProfileMatcher().MatchAsync(stream, provider, "SYNTHETIC-EM1000");

                Assert.NotNull(match);
                Assert.Equal(EcuMatchConfidence.ExplicitOverride, match.Confidence);
                Assert.Equal("synthetic-em1000", match.Profile.ProfileId);
            }

            using (var stream = new MemoryStream(new byte[16]))
            {
                await Assert.ThrowsAsync<ArgumentException>(
                    () => new VendorProfileMatcher().MatchAsync(stream, provider, "missing-profile"));
            }
        }

        [Fact]
        public async Task Matcher_NonSeekableStream_ThrowsArgumentException()
        {
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile() });

            using (var stream = new NonSeekableReadStream(new byte[128]))
            {
                await Assert.ThrowsAsync<ArgumentException>(
                    () => new VendorProfileMatcher().MatchAsync(stream, provider));
            }
        }

        [Fact]
        public void InMemoryProvider_RejectsMissingAndDuplicateIds()
        {
            Assert.Throws<ArgumentException>(
                () => new InMemoryVendorProfileProvider(new[] { new EcuVendorProfile() }));

            var duplicateA = new EcuVendorProfile { ProfileId = "dup" };
            var duplicateB = new EcuVendorProfile { ProfileId = "DUP" };
            Assert.Throws<ArgumentException>(
                () => new InMemoryVendorProfileProvider(new[] { duplicateA, duplicateB }));
        }

        [Fact]
        public async Task EcuBinaryParser_WithMatchingProfile_ExtractsMetadataOffsets()
        {
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile() });
            var parser = new EcuBinaryParser(provider);
            var bytes = CreateSyntheticBinary();

            using (var stream = new MemoryStream(bytes))
            {
                var info = await parser.ParseAsync(stream, "synthetic.bin");

                Assert.Equal(128L, info.SizeBytes);
                Assert.Equal("Example Motors", info.Vendor);
                Assert.Equal("EM-1000", info.Family);
                Assert.Equal("synthetic-em1000", info.MatchedProfileId);
                Assert.Equal("Synthetic EM-1000", info.Format);
                Assert.Equal("HW-SYNTH-1", info.HardwareId);
                Assert.Equal("SW-SYNTH-2", info.SoftwareId);
            }
        }

        [Fact]
        public async Task EcuBinaryParser_WithoutProfileMatch_KeepsPrefixScanningFallback()
        {
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile() });
            var parser = new EcuBinaryParser(provider);
            var bytes = CreateSyntheticBinary();
            bytes[0] = 0x00;

            using (var stream = new MemoryStream(bytes))
            {
                var info = await parser.ParseAsync(stream, "unknown.bin");

                Assert.Equal(string.Empty, info.Vendor);
                Assert.Equal(string.Empty, info.Family);
                Assert.Equal(string.Empty, info.MatchedProfileId);
                Assert.Equal("Unknown", info.Format);
                Assert.Contains("SYNTH-1", info.HardwareId);
                Assert.Contains("SYNTH-2", info.SoftwareId);
            }
        }

        private sealed class NonSeekableReadStream : Stream
        {
            private readonly byte[] _data;
            private int _position;

            public NonSeekableReadStream(byte[] data)
            {
                _data = data;
            }

            public override bool CanRead => true;

            public override bool CanSeek => false;

            public override bool CanWrite => false;

            public override long Length => _data.Length;

            public override long Position
            {
                get => _position;
                set => throw new NotSupportedException();
            }

            public override void Flush()
            {
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                var remaining = _data.Length - _position;
                if (remaining <= 0)
                {
                    return 0;
                }

                var length = Math.Min(remaining, count);
                Buffer.BlockCopy(_data, _position, buffer, offset, length);
                _position += length;
                return length;
            }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                cancellationToken.ThrowIfCancellationRequested();
                return Task.FromResult(Read(buffer, offset, count));
            }

            public override long Seek(long offset, SeekOrigin origin)
            {
                throw new NotSupportedException();
            }

            public override void SetLength(long value)
            {
                throw new NotSupportedException();
            }

            public override void Write(byte[] buffer, int offset, int count)
            {
                throw new NotSupportedException();
            }
        }
    }
}
