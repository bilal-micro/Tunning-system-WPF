using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Models.DTC;

namespace Client.Domain.Services
{
    /// <summary>Reads ECU binary files into metadata, using caller-supplied vendor profiles when available.</summary>
    public interface IEcuFileParser
    {
        Task<EcuFileInfo> ParseAsync(string filePath, CancellationToken cancellationToken = default);

        Task<EcuFileInfo> ParseAsync(Stream stream, string fileName, CancellationToken cancellationToken = default);
    }

    /// <summary>Validates, parses, and toggles diagnostic trouble code entries.</summary>
    public interface IDtcService
    {
        bool TryNormalizeCode(string rawCode, out DTCName normalized);

        DTCTable BuildStubTable(EcuFileInfo fileInfo);

        DTCTable SetEnabled(DTCTable table, string code, bool enabled);

        Task<DTCTable> ParseAsync(EcuFileInfo fileInfo, CancellationToken cancellationToken = default);

        /// <summary>
        /// Parses a binary stream using a matched vendor profile. When no profile matches,
        /// implementations fall back to <see cref="BuildStubTable"/>.
        /// </summary>
        Task<DTCTable> ParseAsync(Stream stream, EcuFileInfo fileInfo, string? profileId = null, CancellationToken cancellationToken = default);
    }

    /// <summary>Provides tuning solution descriptors and apply previews.</summary>
    public interface ISolutionService
    {
        IReadOnlyList<Solution> GetCatalog();

        Solution FindByCode(string code);

        Monitor PreviewApply(string code);

        Monitor Apply(string code, EcuFileInfo fileInfo);
    }

    /// <summary>Client contract for the remote tuning backend (offline stubs supported).</summary>
    public interface IApiClient
    {
        Task<Account> AuthenticateAsync(string username, string password, CancellationToken cancellationToken = default);

        Task<IReadOnlyList<Solution>> GetSolutionsAsync(CancellationToken cancellationToken = default);

        Task<string> SubmitFileAsync(EcuFileInfo fileInfo, CancellationToken cancellationToken = default);

        Task<Monitor> GetJobStatusAsync(string jobId, CancellationToken cancellationToken = default);
    }
}
