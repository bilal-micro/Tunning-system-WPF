using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
    public class VendorProfileLoaderTests
    {
        [Fact]
        public async Task LoadFromStreamAsync_LoadsValidXml_WithNestedSectionAndChecksumRegions()
        {
            var xml = CreateValidProfileXml(
                extraChecksumRegions: CreateChecksumRegionsXml(CreateChecksumRegionElement()));
            var loader = new ExternalVendorProfileLoader();
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
            {
                var result = await loader.LoadFromStreamAsync(stream, "synthetic.xml");

                Assert.False(result.HasErrors);
                var profile = Assert.Single(result.Profiles);
                Assert.Equal(1, profile.SchemaVersion);
                Assert.Equal("synthetic-em1000", profile.ProfileId);
                Assert.Equal("Example Motors", profile.Vendor);
                Assert.Equal(128L, profile.ExpectedSizeBytes);
                var rule = Assert.Single(profile.SignatureRules);
                Assert.Equal(9, rule.Pattern.Length);
                Assert.Equal((byte)0x53, rule.Pattern[0]);
                Assert.Equal((byte)0xFF, rule.Mask[0]);
                Assert.Equal(64L, profile.DtcTable.CodeTableOffset);
                Assert.Equal(80L, profile.DtcTable.SwitchTableOffset);
                Assert.Equal((byte)0x01, profile.DtcTable.EnabledValue);
                var region = Assert.Single(profile.ChecksumRegions);
                Assert.Equal("crc32", region.RegionId);
                Assert.Equal(ChecksumAlgorithm.Crc32, region.Algorithm);
                Assert.Equal(0xFFFFFFFFUL, region.InitialValue);
                Assert.Equal(0x04C11DB7UL, region.Polynomial);
                Assert.True(region.ReflectInput);
                Assert.True(region.ExcludeChecksumField);
                Assert.Contains("synthetic.xml", result.LoadedSources);
            }

            using (var single = new MemoryStream(Encoding.UTF8.GetBytes(CreateValidProfileElement("root-profile"))))
            {
                var rootResult = await loader.LoadFromStreamAsync(single, "root.xml");
                Assert.False(rootResult.HasErrors);
                Assert.Equal("root-profile", Assert.Single(rootResult.Profiles).ProfileId);
            }
        }

        [Fact]
        public async Task LoadFromStreamAsync_MultipleProfiles_LoadsAll()
        {
            var xml = "<EcuProfiles schemaVersion=\"1\">" +
                CreateValidProfileElement("profile-a") +
                CreateValidProfileElement("profile-b") +
                "</EcuProfiles>";
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
            {
                var result = await new ExternalVendorProfileLoader().LoadFromStreamAsync(stream, "multi.xml");
                Assert.False(result.HasErrors);
                Assert.Equal(2, result.Profiles.Count);
            }
        }

        [Fact]
        public async Task FromLoadResult_FeedsExistingParserAndTool()
        {
            var xml = CreateValidProfileXml();
            ProfileLoadResult load;
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
            {
                load = await new ExternalVendorProfileLoader().LoadFromStreamAsync(stream, "synthetic.xml");
            }

            var provider = InMemoryVendorProfileProvider.FromLoadResult(load);
            var data = CreateSyntheticBinary(128);
            WriteIsoCode(data, 64, 0x0300);
            WriteIsoCode(data, 66, 0xC100);

            using (var stream = new MemoryStream(data))
            {
                var info = await new EcuBinaryParser(provider).ParseAsync(stream, "synthetic.bin");
                Assert.Equal("synthetic-em1000", info.MatchedProfileId);
                Assert.Equal("HW-SYNTH-1", info.HardwareId);
            }

            using (var stream = new MemoryStream(data))
            {
                var table = await new Tool(provider, null).ParseAsync(stream, new EcuFileInfo { FileName = "synthetic.bin" });
                Assert.Equal(2, table.Items.Count);
                Assert.Equal("P0300", table.Items[0].Code);
                Assert.Equal("U0100", table.Items[1].Code);
            }
        }

        [Fact]
        public async Task LoadFromStreamAsync_RejectsUnsupportedSchema_MissingId_AndDuplicates()
        {
            var loader = new ExternalVendorProfileLoader();

            await AssertRejected(loader, CreateValidProfileXml().Replace("schemaVersion=\"1\"", "schemaVersion=\"2\""), "SchemaVersion");
            await AssertRejected(loader, CreateValidProfileXml().Replace("profileId=\"synthetic-em1000\"", string.Empty), "ProfileId");

            var duplicates = "<EcuProfiles schemaVersion=\"1\">" +
                CreateValidProfileElement("same-id") +
                CreateValidProfileElement("SAME-ID") +
                "</EcuProfiles>";
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(duplicates)))
            {
                var result = await loader.LoadFromStreamAsync(stream, "duplicate.xml");
                Assert.Single(result.Profiles);
                Assert.Contains(result.Errors, error => error.Message.Contains("Duplicate"));
            }
        }

        [Fact]
        public async Task LoadFromStreamAsync_RejectsBadOffsets_MaskLength_AndEqualSwitchValues()
        {
            var loader = new ExternalVendorProfileLoader();

            var badOffset = CreateValidProfileXml().Replace(
                "<HardwareIdOffset offset=\"32\" length=\"12\" />",
                "<HardwareIdOffset offset=\"120\" length=\"12\" />");
            await AssertRejected(loader, badOffset, "ExpectedSizeBytes");

            var badMask = CreateValidProfileXml().Replace(
                "FF FF FF FF FF FF FF FF FF",
                "FF FF");
            await AssertRejected(loader, badMask, "Mask");

            var equalSwitch = CreateValidProfileXml().Replace(
                "enabledValue=\"0x01\"",
                "enabledValue=\"0x00\"");
            await AssertRejected(loader, equalSwitch, "EnabledValue");
        }

        [Fact]
        public async Task LoadFromStreamAsync_RejectsOverlappingChecksumOutputs_AndUnknownElements()
        {
            var loader = new ExternalVendorProfileLoader();

            var overlapping = CreateValidProfileXml(
                extraChecksumRegions: CreateChecksumRegionsXml(
                    CreateChecksumRegionElement("first", checksumOffset: 100),
                    CreateChecksumRegionElement("second", checksumOffset: 102)));
            await AssertRejected(loader, overlapping, "overlaps");

            var unknownElement = CreateValidProfileXml().Replace(
                "</EcuVendorProfile>",
                "<UnexpectedElement /></EcuVendorProfile>");
            await AssertRejected(loader, unknownElement, "unknown element");
        }

        [Fact]
        public async Task LoadFromStreamAsync_RejectsDtdAndEntities()
        {
            var xml = "<!DOCTYPE foo [<!ENTITY xxe SYSTEM \"file:///etc/passwd\">]>" + CreateValidProfileXml();
            var result = await LoadXmlAsync(xml, "xxe.xml", null, null);
            Assert.True(result.HasErrors);
            Assert.Empty(result.Profiles);
            Assert.Contains(result.Errors, error => error.Field == "Xml");
        }

        [Fact]
        public async Task LoadFromStreamAsync_EnforcesMaxSize_AndExpectedSha256()
        {
            var xml = CreateValidProfileXml();
            var bytes = Encoding.UTF8.GetBytes(xml);

            var smallLoader = new ExternalVendorProfileLoader(
                new XmlVendorProfileReader(),
                new EcuVendorProfileValidator(),
                32);
            using (var stream = new MemoryStream(bytes))
            {
                var tooLarge = await smallLoader.LoadFromStreamAsync(stream, "large.xml");
                Assert.True(tooLarge.HasErrors);
                Assert.Contains(tooLarge.Errors, error => error.Field == "FileSize");
                Assert.Empty(tooLarge.Profiles);
            }

            var expectedHash = Sha256Hex(bytes);
            using (var stream = new MemoryStream(bytes))
            {
                var matched = await new ExternalVendorProfileLoader().LoadFromStreamAsync(stream, "hash.xml", expectedHash);
                Assert.False(matched.HasErrors);
                Assert.Single(matched.Profiles);
            }

            using (var stream = new MemoryStream(bytes))
            {
                var mismatch = await new ExternalVendorProfileLoader().LoadFromStreamAsync(stream, "hash.xml", new string('0', 64));
                Assert.True(mismatch.HasErrors);
                Assert.Contains(mismatch.Errors, error => error.Field == "ExpectedSha256");
                Assert.Empty(mismatch.Profiles);
            }
        }

        [Fact]
        public async Task LoadFromDirectoryAsync_LoadsValidFiles_AndReportsBrokenFiles()
        {
            var directory = Path.Combine(Path.GetTempPath(), "vendor-profiles-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                File.WriteAllText(Path.Combine(directory, "valid.xml"), CreateValidProfileXml("dir-profile"));
                File.WriteAllText(Path.Combine(directory, "broken.xml"), "<EcuProfiles><EcuVendorProfile></EcuProfiles>");

                var result = await new ExternalVendorProfileLoader().LoadFromDirectoryAsync(directory);

                var profile = Assert.Single(result.Profiles);
                Assert.Equal("dir-profile", profile.ProfileId);
                Assert.True(result.HasErrors);
                Assert.Contains(result.LoadedSources, source => source.EndsWith("valid.xml", StringComparison.Ordinal));
                Assert.Contains(result.RejectedSources, source => source.EndsWith("broken.xml", StringComparison.Ordinal));

                var missing = await new ExternalVendorProfileLoader().LoadFromFileAsync(Path.Combine(directory, "missing.xml"));
                Assert.True(missing.HasErrors);
                Assert.Contains(missing.Errors, error => error.Field == "FilePath");
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Fact]
        public async Task LoadFromStreamAsync_PreCancelledToken_ThrowsOperationCanceled()
        {
            using (var cts = new CancellationTokenSource())
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(CreateValidProfileXml())))
            {
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => new ExternalVendorProfileLoader().LoadFromStreamAsync(stream, "cancel.xml", null, cts.Token));
            }
        }

        private static async Task<ProfileLoadResult> LoadXmlAsync(string xml, string source, string expectedSha256, ExternalVendorProfileLoader loader)
        {
            loader = loader ?? new ExternalVendorProfileLoader();
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(xml)))
            {
                return await loader.LoadFromStreamAsync(stream, source, expectedSha256);
            }
        }

        private static async Task AssertRejected(ExternalVendorProfileLoader loader, string xml, string expectedFieldFragment)
        {
            var result = await LoadXmlAsync(xml, "invalid.xml", null, loader);
            Assert.True(result.HasErrors);
            Assert.Empty(result.Profiles);
            Assert.False(string.IsNullOrEmpty(expectedFieldFragment));
            Assert.True(
                result.Errors.Any(error =>
                    error.Field.IndexOf(expectedFieldFragment, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    error.Message.IndexOf(expectedFieldFragment, StringComparison.OrdinalIgnoreCase) >= 0),
                "Expected an error mentioning '" + expectedFieldFragment + "' but got: " + string.Join(" | ", result.Errors.Select(e => e.ToString())));
        }

        private static string Sha256Hex(byte[] data)
        {
            using (var sha = SHA256.Create())
            {
                var hash = sha.ComputeHash(data);
                var builder = new StringBuilder(hash.Length * 2);
                for (var i = 0; i < hash.Length; i++)
                {
                    builder.Append(hash[i].ToString("x2"));
                }

                return builder.ToString();
            }
        }
    }
}
