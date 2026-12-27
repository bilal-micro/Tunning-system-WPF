using System;
using System.Collections.Generic;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Validated in-memory vendor profile registry. Defaults to an empty set:
    /// no OEM profiles or addresses are shipped with the application.
    /// </summary>
    public class InMemoryVendorProfileProvider : IEcuVendorProfileProvider
    {
        private readonly List<EcuVendorProfile> _profiles;

        public InMemoryVendorProfileProvider() : this(null)
        {
        }

        public InMemoryVendorProfileProvider(IEnumerable<EcuVendorProfile>? profiles)
        {
            _profiles = new List<EcuVendorProfile>();
            if (profiles == null)
            {
                return;
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var profile in profiles)
            {
                if (profile == null)
                {
                    throw new ArgumentException("Profile collection cannot contain null entries.", nameof(profiles));
                }

                if (string.IsNullOrWhiteSpace(profile.ProfileId))
                {
                    throw new ArgumentException("Every vendor profile requires a non-empty ProfileId.", nameof(profiles));
                }

                var id = profile.ProfileId.Trim();
                if (!seen.Add(id))
                {
                    throw new ArgumentException("Duplicate vendor profile id: " + id, nameof(profiles));
                }

                _profiles.Add(profile);
            }
        }

        /// <summary>Creates a provider from validated profiles returned by an external loader.</summary>
        public static InMemoryVendorProfileProvider FromLoadResult(ProfileLoadResult result)
        {
            if (result == null)
            {
                throw new ArgumentNullException(nameof(result));
            }

            return new InMemoryVendorProfileProvider(result.Profiles);
        }

        public IReadOnlyList<EcuVendorProfile> GetProfiles()
        {
            return _profiles.AsReadOnly();
        }

        public EcuVendorProfile? FindById(string? profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                return null;
            }

            var trimmed = profileId!.Trim();
            foreach (var profile in _profiles)
            {
                if (string.Equals(profile.ProfileId.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return profile;
                }
            }

            return null;
        }
    }
}
