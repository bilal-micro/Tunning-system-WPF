using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.DTC.Services;
using Client.Domain.Models;
using Client.Domain.Models.ECU;
using Xunit;
using static Client.Tests.VendorProfileTestData;

namespace Client.Tests
{
    public class DtcTableParsingTests
    {
        [Fact]
        public async Task DtcTableParser_ReadsFixedCountTable_WithSwitchAndMaskTables()
        {
            var data = new byte[64];
            data[8] = 0xAA;
            data[9] = 0xBB;
            WriteIsoCode(data, 10, 0x0300); // P0300
            data[12] = 0xCC;
            data[13] = 0xDD;
            WriteIsoCode(data, 14, 0x4035); // C0035
            WriteIsoCode(data, 18, 0xC100); // U0100

            data[32] = 0x01;
            data[34] = 0x00;
            data[36] = 0x01;

            data[40] = 0x01;
            data[41] = 0x00;
            data[42] = 0x01;

            var layout = new DtcTableLayout
            {
                CodeTableOffset = 8,
                EntryCount = 3,
                EntryStrideBytes = 4,
                CodeFieldOffsetBytes = 2,
                CodeWidthBytes = 2,
                Endianness = EcuEndianness.LittleEndian,
                Encoding = DtcEncoding.UInt16Iso15031,
                SwitchTableOffset = 32,
                SwitchEntryStrideBytes = 2,
                EnabledValue = 0x01,
                MaskTableOffset = 40,
                MaskEntryStrideBytes = 1,
                MaskedValue = 0x01
            };
            var profile = new EcuVendorProfile { ProfileId = "synthetic-table", DtcTable = layout };

            using (var stream = new MemoryStream(data))
            {
                var table = await new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile);

                Assert.Equal(3, table.Items.Count);

                Assert.Equal("P0300", table.Items[0].Code);
                Assert.Equal(10L, table.Items[0].Offset);
                Assert.Equal(new byte[] { 0x00, 0x03 }, table.Items[0].RawValue);
                Assert.True(table.Items[0].Enabled);
                Assert.True(table.Items[0].Masked);

                Assert.Equal("C0035", table.Items[1].Code);
                Assert.Equal(14L, table.Items[1].Offset);
                Assert.Equal(new byte[] { 0x35, 0x40 }, table.Items[1].RawValue);
                Assert.False(table.Items[1].Enabled);
                Assert.False(table.Items[1].Masked);

                Assert.Equal("U0100", table.Items[2].Code);
                Assert.Equal(18L, table.Items[2].Offset);
                Assert.True(table.Items[2].Enabled);
                Assert.True(table.Items[2].Masked);
            }
        }

        [Fact]
        public async Task DtcTableParser_SentinelTerminatedTable_StopsAtSentinel()
        {
            var data = new byte[16];
            WriteIsoCode(data, 0, 0x0300); // P0300
            WriteIsoCode(data, 2, 0x0301); // P0301
            WriteIsoCode(data, 4, 0x0000); // sentinel
            WriteIsoCode(data, 6, 0x0302); // P0302 after sentinel

            var layout = new DtcTableLayout
            {
                CodeTableOffset = 0,
                EntryCount = null,
                EntryStrideBytes = 2,
                CodeFieldOffsetBytes = 0,
                CodeWidthBytes = 2,
                SentinelValues = new ushort[] { 0x0000, 0xFFFF },
                MaxEntries = 16
            };
            var profile = new EcuVendorProfile { ProfileId = "sentinel", DtcTable = layout };

            using (var stream = new MemoryStream(data))
            {
                var table = await new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile);

                Assert.Equal(2, table.Items.Count);
                Assert.Equal("P0300", table.Items[0].Code);
                Assert.Equal("P0301", table.Items[1].Code);
                Assert.Equal(2L, table.Items[1].Offset);
            }
        }

        [Fact]
        public async Task DtcTableParser_RespectsMaxEntries_WhenNoSentinel()
        {
            var data = new byte[40];
            for (var i = 0; i < 5; i++)
            {
                WriteIsoCode(data, i * 2, (ushort)(0x0301 + i));
            }

            var layout = new DtcTableLayout
            {
                CodeTableOffset = 0,
                EntryCount = null,
                EntryStrideBytes = 2,
                CodeFieldOffsetBytes = 0,
                CodeWidthBytes = 2,
                SentinelValues = new ushort[] { 0x0000 },
                MaxEntries = 3
            };
            var profile = new EcuVendorProfile { ProfileId = "cap", DtcTable = layout };

            using (var stream = new MemoryStream(data))
            {
                var table = await new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile);
                Assert.Equal(3, table.Items.Count);
            }
        }

        [Fact]
        public async Task DtcTableParser_OffsetPastEndOfStream_ThrowsInvalidData()
        {
            var profile = new EcuVendorProfile
            {
                ProfileId = "eof",
                DtcTable = FixedDtcLayout(128, 1)
            };

            using (var stream = new MemoryStream(new byte[8]))
            {
                await Assert.ThrowsAsync<InvalidDataException>(
                    () => new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile));
            }
        }

        [Fact]
        public async Task DtcTableParser_TruncatedSwitchTable_ThrowsInvalidData()
        {
            var data = new byte[5];
            WriteIsoCode(data, 0, 0x0300);
            WriteIsoCode(data, 2, 0x0301);
            data[4] = 0x01;

            var layout = FixedDtcLayout(0, 2);
            layout.SwitchTableOffset = 4;
            layout.SwitchEntryStrideBytes = 1;
            var profile = new EcuVendorProfile { ProfileId = "short-switch", DtcTable = layout };

            using (var stream = new MemoryStream(data))
            {
                await Assert.ThrowsAsync<InvalidDataException>(
                    () => new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile));
            }
        }

        [Fact]
        public async Task DtcTableParser_OffsetOverflow_ThrowsInvalidData()
        {
            var layout = new DtcTableLayout
            {
                CodeTableOffset = long.MaxValue - 1,
                EntryCount = 2,
                EntryStrideBytes = int.MaxValue,
                CodeWidthBytes = 2,
                MaxEntries = 4
            };
            var profile = new EcuVendorProfile { ProfileId = "overflow", DtcTable = layout };

            using (var stream = new MemoryStream(new byte[16]))
            {
                await Assert.ThrowsAsync<InvalidDataException>(
                    () => new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile));
            }
        }

        [Fact]
        public async Task DtcTableParser_InvalidLayout_ThrowsArgumentException()
        {
            var layout = new DtcTableLayout
            {
                CodeTableOffset = 0,
                EntryStrideBytes = 0,
                CodeWidthBytes = 2
            };
            var profile = new EcuVendorProfile { ProfileId = "bad-layout", DtcTable = layout };

            using (var stream = new MemoryStream(new byte[16]))
            {
                await Assert.ThrowsAsync<ArgumentException>(
                    () => new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile));
            }
        }

        [Fact]
        public async Task DtcTableParser_PreCancelledToken_ThrowsOperationCanceled()
        {
            var profile = new EcuVendorProfile
            {
                ProfileId = "cancel",
                DtcTable = FixedDtcLayout(0, 1)
            };

            using (var cts = new CancellationTokenSource())
            using (var stream = new MemoryStream(new byte[16]))
            {
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => new DtcTableBinaryParser().ParseAsync(stream, new EcuFileInfo(), profile, cts.Token));
            }
        }

        [Fact]
        public async Task Tool_ParseAsyncStream_WithMatchingProfile_ReturnsParsedTable()
        {
            var data = CreateSyntheticBinary(128);
            WriteIsoCode(data, 64, 0x0300);
            WriteIsoCode(data, 66, 0xC100);
            var layout = FixedDtcLayout(64, 2);
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile(layout) });
            var tool = new Tool(provider, null);
            var info = new EcuFileInfo { FileName = "synthetic.bin" };

            using (var stream = new MemoryStream(data))
            {
                var table = await tool.ParseAsync(stream, info);

                Assert.Equal(2, table.Items.Count);
                Assert.Equal("P0300", table.Items[0].Code);
                Assert.Equal(64L, table.Items[0].Offset);
                Assert.Equal(new byte[] { 0x00, 0x03 }, table.Items[0].RawValue);
                Assert.Equal("U0100", table.Items[1].Code);
                Assert.Equal(66L, table.Items[1].Offset);
            }
        }

        [Fact]
        public async Task Tool_ParseAsyncStream_WithoutMatchingProfile_FallsBackToStubTable()
        {
            var tool = new Tool(new InMemoryVendorProfileProvider(), null);
            var info = new EcuFileInfo { FileName = "unknown.bin" };

            using (var stream = new MemoryStream(new byte[32]))
            {
                var table = await tool.ParseAsync(stream, info);

                Assert.Equal(3, table.Items.Count);
                Assert.Equal("P0001", table.Items[0].Code);
                Assert.Null(table.Items[0].Offset);
            }
        }

        [Fact]
        public async Task Tool_ParseAsyncFileInfo_EmptyFilePath_FallsBackToStubTable()
        {
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile() });
            var tool = new Tool(provider, null);

            var table = await tool.ParseAsync(new EcuFileInfo { FilePath = string.Empty });

            Assert.Equal(3, table.Items.Count);
        }

        [Fact]
        public async Task Tool_ParseAsyncFileInfo_ExistingFileWithProfile_UsesBinaryTable()
        {
            var data = CreateSyntheticBinary(128);
            WriteIsoCode(data, 64, 0x0300);
            WriteIsoCode(data, 66, 0x0301);
            var layout = FixedDtcLayout(64, 2);
            var provider = new InMemoryVendorProfileProvider(new[] { CreateProfile(layout) });
            var tool = new Tool(provider, null);
            var path = Path.Combine(Path.GetTempPath(), "synthetic-" + Guid.NewGuid().ToString("N") + ".bin");

            try
            {
                File.WriteAllBytes(path, data);
                var info = new EcuFileInfo { FilePath = path, FileName = Path.GetFileName(path) };
                var table = await tool.ParseAsync(info);

                Assert.Equal(2, table.Items.Count);
                Assert.Equal("P0300", table.Items[0].Code);
                Assert.Equal("P0301", table.Items[1].Code);
            }
            finally
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
        }
    }
}
