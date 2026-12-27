using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Client.Domain.Models;
using Client.Domain.Services;

namespace Client.API.Services
{
    /// <summary>
    /// Offline stub implementation of the remote tuning API. No network calls are made
    /// until a real backend endpoint exists.
    /// </summary>
    public class API : IApiClient
    {
        private readonly HttpClient _httpClient;

        public API() : this(null, null)
        {
        }

        public API(Uri baseUri, HttpClient httpClient = null)
        {
            BaseUri = baseUri;
            _httpClient = httpClient ?? new HttpClient();
        }

        public Uri BaseUri { get; }

        public Task<Account> AuthenticateAsync(string username, string password, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(username))
            {
                throw new ArgumentException("Username is required.", nameof(username));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var trimmed = username.Trim();
            var account = new Account
            {
                Id = "stub:" + trimmed,
                Username = trimmed,
                Role = "Guest",
                SessionId = "offline-stub",
                SessionExpiresUtc = null
            };
            return Task.FromResult(account);
        }

        public Task<IReadOnlyList<Solution>> GetSolutionsAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            IReadOnlyList<Solution> empty = new List<Solution>().AsReadOnly();
            return Task.FromResult(empty);
        }

        public Task<string> SubmitFileAsync(EcuFileInfo fileInfo, CancellationToken cancellationToken = default)
        {
            if (fileInfo == null)
            {
                throw new ArgumentNullException(nameof(fileInfo));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var digest = fileInfo.Sha256 ?? string.Empty;
            var suffix = digest.Length > 12 ? digest.Substring(0, 12) : digest;
            if (suffix.Length == 0)
            {
                suffix = "unknown";
            }

            return Task.FromResult("stub-job-" + suffix);
        }

        public Task<Monitor> GetJobStatusAsync(string jobId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(jobId))
            {
                throw new ArgumentException("Job id is required.", nameof(jobId));
            }

            cancellationToken.ThrowIfCancellationRequested();

            var monitor = new Monitor
            {
                Operation = jobId.Trim(),
                Status = "Stubbed",
                ProgressPercent = 100,
                Message = "Offline API stub; no remote job exists.",
                Level = MonitorLevel.Info
            };
            return Task.FromResult(monitor);
        }
    }
}
