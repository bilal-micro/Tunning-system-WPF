using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models.ECU;
using Client.Domain.Services;

namespace Client.DTC.Services
{
    /// <summary>
    /// Matches an ECU binary stream against caller-supplied vendor profiles.
    /// Deterministic precedence: explicit profile id, size + all signatures, signatures only.
    /// </summary>
    public class VendorProfileMatcher
    {
        private const int MaxScanWindowBytes = 4 * 1024 * 1024;

        public async Task<EcuProfileMatch?> MatchAsync(
            Stream stream,
            IEcuVendorProfileProvider provider,
            string? profileId = null,
            CancellationToken cancellationToken = default)
        {
            if (stream == null)
            {
                throw new ArgumentNullException(nameof(stream));
            }

            if (provider == null)
            {
                throw new ArgumentNullException(nameof(provider));
            }

            if (!stream.CanRead)
            {
                throw new ArgumentException("Stream must be readable.", nameof(stream));
            }

            if (!stream.CanSeek)
            {
                throw new ArgumentException("Stream must be seekable for profile matching.", nameof(stream));
            }

            cancellationToken.ThrowIfCancellationRequested();

            if (!string.IsNullOrWhiteSpace(profileId))
            {
                var explicitProfile = provider.FindById(profileId);
                if (explicitProfile == null)
                {
                    throw new ArgumentException("Unknown ECU vendor profile id: " + profileId, nameof(profileId));
                }

                return new EcuProfileMatch(explicitProfile, EcuMatchConfidence.ExplicitOverride);
            }

            var profiles = provider.GetProfiles();
            if (profiles == null || profiles.Count == 0)
            {
                return null;
            }

            long originalPosition = stream.Position;
            EcuProfileMatch? best = null;
            var bestTier = -1;
            long bestSpecificity = -1;

            try
            {
                foreach (var profile in profiles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (profile == null || string.IsNullOrWhiteSpace(profile.ProfileId))
                    {
                        continue;
                    }

                    if (profile.SignatureRules == null || profile.SignatureRules.Count == 0)
                    {
                        continue;
                    }

                    var hasSizeRule = profile.ExpectedSizeBytes.HasValue;
                    if (hasSizeRule && stream.Length != profile.ExpectedSizeBytes!.Value)
                    {
                        continue;
                    }

                    var allMatched = true;
                    long specificity = 0;
                    foreach (var rule in profile.SignatureRules)
                    {
                        if (rule == null || !await MatchesRuleAsync(stream, rule, cancellationToken).ConfigureAwait(false))
                        {
                            allMatched = false;
                            break;
                        }

                        specificity += ScoreRule(rule);
                    }

                    if (!allMatched)
                    {
                        continue;
                    }

                    var tier = hasSizeRule ? 1 : 0;
                    var confidence = hasSizeRule
                        ? EcuMatchConfidence.SizeAndSignature
                        : EcuMatchConfidence.SignatureOnly;

                    var isBetter = best == null
                        || tier > bestTier
                        || (tier == bestTier && specificity > bestSpecificity)
                        || (tier == bestTier && specificity == bestSpecificity
                            && string.CompareOrdinal(profile.ProfileId, best.Profile!.ProfileId) < 0);

                    if (isBetter)
                    {
                        best = new EcuProfileMatch(profile, confidence);
                        bestTier = tier;
                        bestSpecificity = specificity;
                    }
                }
            }
            finally
            {
                stream.Position = originalPosition;
            }

            return best;
        }

        private static async Task<bool> MatchesRuleAsync(Stream stream, EcuSignatureRule rule, CancellationToken cancellationToken)
        {
            var pattern = rule.Pattern;
            if (pattern == null || pattern.Length == 0)
            {
                return false;
            }

            var mask = rule.Mask;
            if (mask != null && mask.Length > 0 && mask.Length < pattern.Length)
            {
                throw new ArgumentException("Signature mask must be empty or at least as long as its pattern.");
            }

            if (rule.ExactOffset.HasValue)
            {
                var offset = rule.ExactOffset.Value;
                if (offset < 0 || offset > stream.Length - pattern.Length)
                {
                    return false;
                }

                try
                {
                    var exact = await BinaryEndianHelper
                        .ReadExactAtAsync(stream, offset, pattern.Length, cancellationToken)
                        .ConfigureAwait(false);
                    return BinaryEndianHelper.MatchesAt(exact, 0, pattern, mask);
                }
                catch (InvalidDataException)
                {
                    return false;
                }
            }

            if (rule.ScanStart < 0 || rule.ScanLength <= 0)
            {
                return false;
            }

            var remaining = stream.Length - rule.ScanStart;
            if (remaining < pattern.Length)
            {
                return false;
            }

            var windowLength = (int)Math.Min(Math.Min(remaining, rule.ScanLength), MaxScanWindowBytes);
            if (windowLength < pattern.Length)
            {
                return false;
            }

            var window = await BinaryEndianHelper
                .ReadExactAtAsync(stream, rule.ScanStart, windowLength, cancellationToken)
                .ConfigureAwait(false);
            return BinaryEndianHelper.FindPattern(window, 0, windowLength, pattern, mask) >= 0;
        }

        private static long ScoreRule(EcuSignatureRule rule)
        {
            long score = rule.Pattern != null ? rule.Pattern.Length : 0;
            if (rule.ExactOffset.HasValue)
            {
                score += 100000;
            }

            return score;
        }
    }
}
