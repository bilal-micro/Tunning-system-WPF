using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Models.DTC;
using Client.Domain.Models.ECU;

namespace Client.Domain.Services
{
    /// <summary>Supplies caller-defined ECU vendor profiles; no OEM addresses are bundled.</summary>
    public interface IEcuVendorProfileProvider
    {
        IReadOnlyList<EcuVendorProfile> GetProfiles();

        EcuVendorProfile? FindById(string? profileId);
    }

    /// <summary>Decodes raw DTC code bytes into a normalized code string.</summary>
    public interface IDtcBinaryDecoder
    {
        bool TryDecode(byte[] buffer, int offset, int length, DtcEncoding encoding, EcuEndianness endianness, out string code);
    }

    /// <summary>Reads a profile-defined binary DTC table from an ECU binary stream.</summary>
    public interface IDtcTableParser
    {
        Task<DTCTable> ParseAsync(Stream stream, EcuFileInfo fileInfo, EcuVendorProfile profile, CancellationToken cancellationToken = default);
    }
}
