using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Client.DTC.Services;
using Client.Domain.Models.ECU;
using Xunit;
using static Client.Tests.VendorProfileTestData;

namespace Client.Tests
{
    public class BinaryDtcPatcherTests
    {
        [Fact]
        public async Task PatchAsync_DisablesAndUnmasks_RecalculatesChecksum_AndAuditsPatches()
        {
            var data = BuildBinary();
            var profile = CreatePatchProfile();
            var edits = new[]
            {
                new DtcEditRequest { Code = "P0300", Enabled = false },
                new DtcEditRequest { Code = "U0100", Masked = false }
            };

            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                var result = await new BinaryDtcPatcher().PatchAsync(input, output, profile, edits);

                Assert.True(result.Success);
                Assert.Equal(2, result.EditsApplied);
                Assert.Equal(2, result.Patches.Count(p =>
                    p.Reason.StartsWith("Disable DTC", StringComparison.Ordinal) ||
                    p.Reason.StartsWith("Unmask DTC", StringComparison.Ordinal)));
                Assert.Contains(result.Patches, p => p.Offset == 80 && p.OldBytes[0] == 0x01 && p.NewBytes[0] == 0x00);
                Assert.Contains(result.Patches, p => p.Offset == 85 && p.OldBytes[0] == 0x01 && p.NewBytes[0] == 0x00);
                Assert.Contains(result.Patches, p => p.Reason == "Checksum: crc32");
                Assert.Single(result.ChecksumsUpdated);
                Assert.All(result.ChecksumsVerified, check => Assert.True(check.IsValid));
                Assert.NotEqual(result.InputSha256, result.OutputSha256);

                var patched = output.ToArray();
                Assert.Equal(128, patched.Length);
                Assert.Equal((byte)0x00, patched[80]);
                Assert.Equal((byte)0x00, patched[85]);
                Assert.True(new ChecksumCalculator().Verify(patched, profile.ChecksumRegions[0]).IsValid);
            }
        }

        [Fact]
        public async Task PatchAsync_RejectsAmbiguousDuplicateCode_AndResolvesByEntryIndex()
        {
            var data = BuildBinary(duplicateCode: true);
            var profile = CreatePatchProfile();
            var patcher = new BinaryDtcPatcher();

            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                var ambiguous = await patcher.PatchAsync(
                    input,
                    output,
                    profile,
                    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } });
                Assert.False(ambiguous.Success);
                Assert.Contains(ambiguous.Errors, e => e.Contains("disambiguate"));
                Assert.Equal(0, output.Length);
            }

            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                var resolved = await patcher.PatchAsync(
                    input,
                    output,
                    profile,
                    new[] { new DtcEditRequest { EntryIndex = 1, Enabled = true } });
                Assert.True(resolved.Success);
                Assert.Equal((byte)0x01, output.ToArray()[81]);
            }
        }

        [Fact]
        public async Task PatchAsync_AbortsSafely_OnChecksumHashOriginalAndKnownValueGuards()
        {
            var profile = CreatePatchProfile();
            var patcher = new BinaryDtcPatcher();

            var corrupt = BuildBinary();
            corrupt[100] ^= 0xFF;
            using (var input = new MemoryStream(corrupt))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    profile,
                    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } });
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("checksum mismatch"));
                Assert.False(Assert.Single(result.ChecksumsVerified).IsValid);
                Assert.Equal(0, output.Length);
            }

            using (var input = new MemoryStream(BuildBinary()))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    profile,
                    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } },
                    new DtcPatchOptions { ExpectedInputSha256 = new string('0', 64) });
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("SHA-256 mismatch"));
                Assert.Equal(0, output.Length);
            }

            using (var input = new MemoryStream(BuildBinary()))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    profile,
                    new[]
                    {
                        new DtcEditRequest
                        {
                            Code = "P0300",
                            Enabled = false,
                            ExpectedOriginalRawValue = new byte[] { 0x01, 0x02 }
                        }
                    });
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("ExpectedOriginalRawValue"));
                Assert.Equal(0, output.Length);
            }

            var unknownSwitch = BuildBinary(mutate: d => d[80] = 0x55);
            using (var input = new MemoryStream(unknownSwitch))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    profile,
                    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } });
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("not a known value"));
                Assert.Equal(0, output.Length);
            }
        }

        [Fact]
        public async Task PatchAsync_AppliesChecksumPolicy_RequireRegionsVsAllowUnchecksummed()
        {
            var patcher = new BinaryDtcPatcher();
            var edits = new[] { new DtcEditRequest { Code = "P0300", Enabled = false } };

            using (var input = new MemoryStream(BuildBinary()))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(input, output, CreatePatchProfile(withChecksum: false), edits);
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("RequireRegions"));
                Assert.Equal(0, output.Length);
            }

            using (var input = new MemoryStream(BuildBinary()))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    CreatePatchProfile(withChecksum: false),
                    edits,
                    new DtcPatchOptions { ChecksumPolicy = ChecksumPolicy.AllowUnchecksummed });
                Assert.True(result.Success);
                Assert.NotEmpty(result.Warnings);
                Assert.Empty(result.ChecksumsUpdated);
                Assert.Equal((byte)0x00, output.ToArray()[80]);
            }
        }

        [Fact]
        public async Task PatchAsync_DryRun_ReturnsPlanWithoutWritingToOutput()
        {
            using (var input = new MemoryStream(BuildBinary()))
            using (var output = new MemoryStream())
            {
                var result = await new BinaryDtcPatcher().PatchAsync(
                    input,
                    output,
                    CreatePatchProfile(),
                    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } },
                    new DtcPatchOptions { DryRun = true });

                Assert.True(result.Success);
                Assert.NotEmpty(result.Patches);
                Assert.Single(result.ChecksumsUpdated);
                Assert.Equal(64, result.OutputSha256.Length);
                Assert.Equal(0, output.Length);
            }
        }

        [Fact]
        public async Task PatchAsync_RejectsMissingSwitchOrMaskTable()
        {
            var patcher = new BinaryDtcPatcher();
            var data = BuildBinary();

            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    CreatePatchProfile(withMask: false),
                    new[] { new DtcEditRequest { Code = "P0300", Masked = true } });
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("MaskTableOffset"));
            }

            using (var input = new MemoryStream(data))
            using (var output = new MemoryStream())
            {
                var result = await patcher.PatchAsync(
                    input,
                    output,
                    CreatePatchProfile(withSwitch: false),
                    new[] { new DtcEditRequest { Code = "P0300", Enabled = false } });
                Assert.False(result.Success);
                Assert.Contains(result.Errors, e => e.Contains("SwitchTableOffset"));
            }
        }

        [Fact]
        public async Task PatchFileAsync_WritesSeparateOutput_RefusesSamePath_AndSupportsInPlaceBackup()
        {
            var directory = Path.Combine(Path.GetTempPath(), "dtc-patch-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                var inputPath = Path.Combine(directory, "ecu.bin");
                var outputPath = Path.Combine(directory, "ecu-patched.bin");
                var dryPath = Path.Combine(directory, "ecu-dry.bin");
                File.WriteAllBytes(inputPath, BuildBinary());

                var patcher = new BinaryDtcPatcher();
                var edits = new[] { new DtcEditRequest { Code = "P0300", Enabled = false } };

                var dry = await patcher.PatchFileAsync(
                    inputPath,
                    dryPath,
                    CreatePatchProfile(),
                    edits,
                    new DtcPatchOptions { DryRun = true });
                Assert.True(dry.Success);
                Assert.False(File.Exists(dryPath));

                var separate = await patcher.PatchFileAsync(inputPath, outputPath, CreatePatchProfile(), edits);
                Assert.True(separate.Success);
                Assert.True(File.Exists(outputPath));
                Assert.Equal((byte)0x01, File.ReadAllBytes(inputPath)[80]);
                Assert.Equal((byte)0x00, File.ReadAllBytes(outputPath)[80]);

                var refused = await patcher.PatchFileAsync(inputPath, inputPath, CreatePatchProfile(), edits);
                Assert.False(refused.Success);
                Assert.Contains(refused.Errors, e => e.Contains("overwrite"));
                Assert.Equal((byte)0x01, File.ReadAllBytes(inputPath)[80]);

                var inPlace = await patcher.PatchFileAsync(
                    inputPath,
                    inputPath,
                    CreatePatchProfile(),
                    edits,
                    new DtcPatchOptions { AllowInPlaceOverwrite = true, CreateBackupOnOverwrite = true });
                Assert.True(inPlace.Success);
                Assert.True(File.Exists(inputPath + ".bak"));
                Assert.Equal((byte)0x01, File.ReadAllBytes(inputPath + ".bak")[80]);
                Assert.Equal((byte)0x00, File.ReadAllBytes(inputPath)[80]);
                Assert.Contains(inPlace.Warnings, warning => warning.Contains("Backup"));

                var missing = await patcher.PatchFileAsync(
                    Path.Combine(directory, "missing.bin"),
                    outputPath,
                    CreatePatchProfile(),
                    edits);
                Assert.False(missing.Success);
                Assert.Contains(missing.Errors, e => e.Contains("does not exist"));
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        private static byte[] BuildBinary(bool duplicateCode = false, Action<byte[]> mutate = null)
        {
            var data = CreateSyntheticBinary(128);
            WriteIsoCode(data, 64, 0x0300);
            WriteIsoCode(data, 66, duplicateCode ? (ushort)0x0300 : (ushort)0xC100);
            data[80] = 0x01;
            data[81] = 0x00;
            data[84] = 0x00;
            data[85] = 0x01;
            if (mutate != null)
            {
                mutate(data);
            }

            StampChecksum(data);
            return data;
        }

        private static void StampChecksum(byte[] data)
        {
            var computed = new ChecksumCalculator().Compute(data, CreateCrc32Region());
            Buffer.BlockCopy(computed, 0, data, 124, 4);
        }

        private static EcuVendorProfile CreatePatchProfile(bool withChecksum = true, bool withSwitch = true, bool withMask = true)
        {
            var layout = FixedDtcLayout(64, 2);
            if (withSwitch)
            {
                layout.SwitchTableOffset = 80;
                layout.SwitchEntryStrideBytes = 1;
            }

            if (withMask)
            {
                layout.MaskTableOffset = 84;
                layout.MaskEntryStrideBytes = 1;
            }

            var profile = CreateProfile(layout);
            if (withChecksum)
            {
                profile.ChecksumRegions.Add(CreateCrc32Region());
            }

            return profile;
        }
    }
}
