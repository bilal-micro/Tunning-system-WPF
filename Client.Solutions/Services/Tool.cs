using System;
using System.Collections.Generic;
using Client.Domain.Models;
using Client.Domain.Services;

namespace Client.Solutions.Services
{
    /// <summary>
    /// Deterministic in-memory solution catalog. Solutions are descriptive metadata only;
    /// no binary patches are generated.
    /// </summary>
    public class Tool : ITool, ISolutionService
    {
        private static readonly IReadOnlyList<Solution> Catalog = new List<Solution>
        {
            new Solution
            {
                Id = "1",
                Code = "STAGE1",
                DisplayName = "Stage 1 Tune",
                Category = "Performance",
                Description = "Baseline performance calibration descriptor.",
                Enabled = true,
                Supported = true
            },
            new Solution
            {
                Id = "2",
                Code = "STAGE2",
                DisplayName = "Stage 2 Tune",
                Category = "Performance",
                Description = "Hardware-matched performance calibration descriptor.",
                Enabled = true,
                Supported = true
            },
            new Solution
            {
                Id = "3",
                Code = "REVLIMIT",
                DisplayName = "Rev Limiter",
                Category = "Protection",
                Description = "Engine speed limit descriptor.",
                Enabled = true,
                Supported = true
            },
            new Solution
            {
                Id = "4",
                Code = "SPEEDLIMIT",
                DisplayName = "Speed Limiter",
                Category = "Protection",
                Description = "Vehicle speed limit descriptor.",
                Enabled = true,
                Supported = true
            },
            new Solution
            {
                Id = "5",
                Code = "IDLE",
                DisplayName = "Idle Adjustment",
                Category = "Comfort",
                Description = "Idle speed descriptor.",
                Enabled = true,
                Supported = true
            }
        }.AsReadOnly();

        public string Name => "Solutions Tool";

        public IReadOnlyList<Solution> GetCatalog()
        {
            return Catalog;
        }

        public Solution FindByCode(string code)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                return null;
            }

            var trimmed = code.Trim();
            foreach (var solution in Catalog)
            {
                if (string.Equals(solution.Code, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return solution;
                }
            }

            return null;
        }

        public Monitor PreviewApply(string code)
        {
            var solution = FindByCode(code);
            if (solution == null)
            {
                return new Monitor
                {
                    Operation = code ?? string.Empty,
                    Status = "Failed",
                    ProgressPercent = 0,
                    Message = "Unknown solution code.",
                    Level = MonitorLevel.Error
                };
            }

            return new Monitor
            {
                Operation = solution.Code,
                Status = solution.Supported ? "Ready" : "Unsupported",
                ProgressPercent = 100,
                Message = solution.Supported
                    ? "Preview only; no ECU binary changes applied."
                    : "Solution is not supported by the current stub catalog.",
                Level = solution.Supported ? MonitorLevel.Info : MonitorLevel.Warning
            };
        }

        public Monitor Apply(string code, EcuFileInfo fileInfo)
        {
            if (fileInfo == null)
            {
                return new Monitor
                {
                    Operation = code ?? string.Empty,
                    Status = "Failed",
                    ProgressPercent = 0,
                    Message = "ECU file metadata is required.",
                    Level = MonitorLevel.Error
                };
            }

            var solution = FindByCode(code);
            if (solution == null)
            {
                return new Monitor
                {
                    Operation = code ?? string.Empty,
                    Status = "Failed",
                    ProgressPercent = 0,
                    Message = "Unknown solution code.",
                    Level = MonitorLevel.Error
                };
            }

            return new Monitor
            {
                Operation = solution.Code,
                Status = "Stub",
                ProgressPercent = 100,
                Message = "Stub apply complete; no ECU binary was modified.",
                Level = MonitorLevel.Info
            };
        }
    }
}
