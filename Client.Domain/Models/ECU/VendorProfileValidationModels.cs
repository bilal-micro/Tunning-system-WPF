using System.Collections.Generic;

namespace Client.Domain.Models.ECU
{
    /// <summary>Structured validation failure for a vendor profile or load step.</summary>
    public class ProfileValidationError
    {
        public ProfileValidationError()
        {
        }

        public ProfileValidationError(string source, string field, string message)
        {
            Source = source ?? string.Empty;
            Field = field ?? string.Empty;
            Message = message ?? string.Empty;
        }

        public string Source { get; set; } = string.Empty;

        public string Field { get; set; } = string.Empty;

        public string Message { get; set; } = string.Empty;

        public override string ToString()
        {
            var location = string.Empty;
            if (!string.IsNullOrEmpty(Source))
            {
                location += Source;
            }

            if (!string.IsNullOrEmpty(Field))
            {
                location += (location.Length > 0 ? "." : string.Empty) + Field;
            }

            return location.Length > 0 ? location + ": " + Message : Message;
        }
    }

    /// <summary>Validation outcome for a single profile.</summary>
    public class ProfileValidationResult
    {
        public List<ProfileValidationError> Errors { get; set; } = new List<ProfileValidationError>();

        public bool IsValid
        {
            get { return Errors == null || Errors.Count == 0; }
        }
    }

    /// <summary>Aggregate result of loading one or more external vendor profile sources.</summary>
    public class ProfileLoadResult
    {
        public List<EcuVendorProfile> Profiles { get; set; } = new List<EcuVendorProfile>();

        public List<ProfileValidationError> Errors { get; set; } = new List<ProfileValidationError>();

        public List<string> LoadedSources { get; set; } = new List<string>();

        public List<string> RejectedSources { get; set; } = new List<string>();

        public bool HasErrors
        {
            get { return Errors != null && Errors.Count > 0; }
        }
    }
}
