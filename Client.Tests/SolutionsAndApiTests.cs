using System;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Services;
using Xunit;
using ApiClient = Client.API.Services.API;
using DtcTool = Client.DTC.Services.Tool;
using SolutionTool = Client.Solutions.Services.Tool;

namespace Client.Tests
{
    public class SolutionsAndApiTests
    {
        [Fact]
        public void SolutionsCatalog_IsDeterministic_AndCaseInsensitive()
        {
            var service = new SolutionTool();
            var catalog = service.GetCatalog();

            Assert.NotEmpty(catalog);
            Assert.Equal(catalog.Count, service.GetCatalog().Count);
            Assert.NotNull(service.FindByCode("stage1"));
            Assert.Null(service.FindByCode("does-not-exist"));
        }

        [Fact]
        public void SolutionsPreview_ValidatesCode()
        {
            var service = new SolutionTool();

            var ready = service.PreviewApply("STAGE1");
            Assert.Equal("Ready", ready.Status);
            Assert.Equal(MonitorLevel.Info, ready.Level);

            var missing = service.PreviewApply("NOPE");
            Assert.Equal("Failed", missing.Status);
            Assert.Equal(MonitorLevel.Error, missing.Level);
        }

        [Fact]
        public void SolutionsApply_RequiresFileInfo()
        {
            var service = new SolutionTool();

            var missingFile = service.Apply("STAGE1", null);
            Assert.Equal("Failed", missingFile.Status);

            var ok = service.Apply("STAGE1", new EcuFileInfo { FileName = "unit.bin" });
            Assert.Equal("Stub", ok.Status);
            Assert.Equal(100d, ok.ProgressPercent);
        }

        [Fact]
        public void DtcAndSolutionsTools_AreDistinctTypes()
        {
            ITool dtc = new DtcTool();
            ITool solutions = new SolutionTool();

            Assert.NotEqual(dtc.GetType(), solutions.GetType());
            Assert.Equal("DTC Tool", dtc.Name);
            Assert.Equal("Solutions Tool", solutions.Name);
        }

        [Fact]
        public async Task Api_Authenticate_ReturnsStubAccount()
        {
            var api = new ApiClient();
            var account = await api.AuthenticateAsync(" tester ", "ignored");

            Assert.Equal("tester", account.Username);
            Assert.True(account.IsAuthenticated);
            Assert.Equal("Guest", account.Role);
        }

        [Fact]
        public async Task Api_Authenticate_EmptyUser_Throws()
        {
            var api = new ApiClient();
            await Assert.ThrowsAsync<ArgumentException>(() => api.AuthenticateAsync("  ", "x"));
        }

        [Fact]
        public async Task Api_SubmitFile_IsDeterministic()
        {
            var api = new ApiClient();
            var info = new EcuFileInfo { Sha256 = "0123456789abcdef0123456789abcdef" };

            var first = await api.SubmitFileAsync(info);
            var second = await api.SubmitFileAsync(info);

            Assert.Equal(first, second);
            Assert.Equal("stub-job-0123456789ab", first);
        }

        [Fact]
        public async Task Api_GetJobStatus_And_Cancellation()
        {
            var api = new ApiClient();
            var status = await api.GetJobStatusAsync("job-1");

            Assert.Equal("job-1", status.Operation);
            Assert.Equal("Stubbed", status.Status);

            using (var cts = new CancellationTokenSource())
            {
                cts.Cancel();
                await Assert.ThrowsAnyAsync<OperationCanceledException>(
                    () => api.GetSolutionsAsync(cts.Token));
            }
        }
    }
}
