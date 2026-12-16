using System.Collections.Generic;
using System.Text;

namespace Game.Core.Data
{
    /// <summary>Collects data problems. Each message names the file and the entry at fault.</summary>
    public sealed class ValidationReport
    {
        private readonly List<string> _errors = new List<string>();
        private readonly List<string> _warnings = new List<string>();

        public IReadOnlyList<string> Errors => _errors;

        public IReadOnlyList<string> Warnings => _warnings;

        public bool HasErrors => _errors.Count > 0;

        public void AddError(string file, string message)
        {
            _errors.Add($"[{file}] {message}");
        }

        public void AddWarning(string file, string message)
        {
            _warnings.Add($"[{file}] {message}");
        }

        public override string ToString()
        {
            var builder = new StringBuilder();
            builder.Append($"{_errors.Count} error(s), {_warnings.Count} warning(s)");
            foreach (var error in _errors)
            {
                builder.Append("\n  ERROR ").Append(error);
            }

            foreach (var warning in _warnings)
            {
                builder.Append("\n  WARNING ").Append(warning);
            }

            return builder.ToString();
        }
    }
}
