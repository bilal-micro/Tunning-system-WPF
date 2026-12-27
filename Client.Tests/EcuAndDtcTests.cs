using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Client.DTC.Services;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Xunit;

namespace Client.Tests
{
    public class EcuAndDtcTests
    {
        [Fact]
        public async Task Parser_ComputesSizeAndSha256_ForSyntheticBytes()
        {
            var bytes = Encoding.ASCII.GetBytes("EDC17 TXT HW=HW1234 SW=SW5678");
            using (var stream = new MemoryStream(bytes))
            {
                var parser = new EcuBinaryParser();
                var info = await parser.ParseAsync(stream, "synthetic.bin");

                Assert.Equal(bytes.LongLength, info.SizeBytes);
                Assert.Equal("synthetic.bin", info.FileName);
                Assert.Equal(64, info.Sha256.Length);
                Assert.Equal("Bosch EDC17", info.Format);
                Assert.Contains("HW1234", info.HardwareId);
                Assert.Contains("SW5678", info.SoftwareId);
            }
        }

        [Fact]
        public async Task Parser_EmptyStream_UsesEmptySha256()
        {
            using (var stream = new MemoryStream())
            {
                var parser = new EcuBinaryParser();
                var info = await parser.ParseAsync(stream, "empty.bin");

                Assert.Equal(0L, info.SizeBytes);
                Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", info.Sha256);
                Assert.Equal("Unknown", info.Format);
                Assert.Equal(string.Empty, info.HardwareId);
                Assert.Equal(string.Empty, info.SoftwareId);
            }
        }

        [Fact]
        public async Task Parser_MissingPath_Throws()
        {
            var parser = new EcuBinaryParser();
            await Assert.ThrowsAsync<FileNotFoundException>(
                () => parser.ParseAsync(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".bin")));
        }

        [Fact]
        public void DtcTool_NormalizesValidCodes_AndRejectsInvalid()
        {
            var tool = new Tool();
            DTCName normalized;

            Assert.True(tool.TryNormalizeCode("p0001", out normalized));
            Assert.Equal("P0001", normalized.Code);
            Assert.False(tool.TryNormalizeCode("X1234", out normalized));
            Assert.False(tool.TryNormalizeCode("P4000", out normalized));
        }

        [Fact]
        public void DtcTool_SetEnabled_ReturnsModifiedCopy()
        {
            var tool = new Tool();
            var info = new EcuFileInfo { FileName = "unit.bin" };
            var table = tool.BuildStubTable(info);

            Assert.NotEmpty(table.Items);
            Assert.True(table.FindByCode("P0001").Enabled);

            var updated = tool.SetEnabled(table, "p0001", false);

            Assert.False(updated.FindByCode("P0001").Enabled);
            Assert.True(table.FindByCode("P0001").Enabled);
        }

        [Fact]
        public async Task DtcTool_ParseAsync_HonorsCancellation()
        {
            var tool = new Tool();
            var info = new EcuFileInfo();
            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => tool.ParseAsync(info, cts.Token));
            }
        }
    }
}
