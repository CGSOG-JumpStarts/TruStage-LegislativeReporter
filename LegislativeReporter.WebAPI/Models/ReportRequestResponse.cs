namespace LegislativeReporter.WebAPI.Models
{
    public record ResearchStartResponse
    {
        /// <summary>
        /// Unique identifier for tracking this research request
        /// </summary>
        public required string ResearchId { get; init; }

        /// <summary>
        /// Status message about the research initiation
        /// </summary>
        public required string Message { get; init; }

        /// <summary>
        /// Current status of the research
        /// </summary>
        public required string Status { get; init; }

        /// <summary>
        /// Timestamp when the research was started
        /// </summary>
        public DateTime StartedAt { get; init; } = DateTime.UtcNow;
    }

    public record BillSearchResponse
    {
        /// <summary>
        /// Bills found in the search
        /// </summary>
        public IReadOnlyList<BillInfo> Bills { get; init; } = Array.Empty<BillInfo>();

        /// <summary>
        /// Total number of bills found (may be more than returned)
        /// </summary>
        public int TotalCount { get; init; }

        /// <summary>
        /// Sources searched
        /// </summary>
        public IReadOnlyList<string> SourcesSearched { get; init; } = Array.Empty<string>();

        /// <summary>
        /// Search execution time
        /// </summary>
        public TimeSpan SearchDuration { get; init; }
    }

    public record BillInfo
    {
        /// <summary>
        /// Full bill identifier (e.g., "HB123")
        /// </summary>
        public required string BillId { get; init; }

        /// <summary>
        /// Bill title or summary
        /// </summary>
        public string? Title { get; init; }

        /// <summary>
        /// Bill description or digest
        /// </summary>
        public string? Description { get; init; }

        /// <summary>
        /// State or "Federal"
        /// </summary>
        public string? Jurisdiction { get; init; }

        /// <summary>
        /// Current status of the bill
        /// </summary>
        public string? Status { get; init; }

        /// <summary>
        /// Primary sponsor
        /// </summary>
        public string? Sponsor { get; init; }

        /// <summary>
        /// Session year
        /// </summary>
        public int? Session { get; init; }

        /// <summary>
        /// URL to the official bill page
        /// </summary>
        public string? OfficialUrl { get; init; }

        /// <summary>
        /// URL to the bill text
        /// </summary>
        public string? TextUrl { get; init; }

        /// <summary>
        /// Date introduced
        /// </summary>
        public DateOnly? IntroducedDate { get; init; }

        /// <summary>
        /// Last action date
        /// </summary>
        public DateOnly? LastActionDate { get; init; }
    }
}
